using Dapper;
using HRMSAPI.AppCode;
using HRMSAPI.MODEL.Attendance;
using Npgsql;

namespace HRMSAPI.DAL.Attendance;

public sealed class SelfAttendanceRepository(PostgreSqlDataAccess dataAccess) : ISelfAttendanceRepository
{
    private static readonly HashSet<string> ValidAllStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "PRESENT", "ABSENT", "HALF_DAY", "ON_DUTY", "LEAVE", "HOLIDAY", "WEEKLY_OFF"
    };

    private static DateTime GetTodayInTimezone(string timezoneId)
    {
        TimeZoneInfo tz;
        try
        {
            tz = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(timezoneId) ? "Asia/Kolkata" : timezoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                tz = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            }
            catch
            {
                tz = TimeZoneInfo.Utc;
            }
        }

        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).Date;
    }

    private sealed class EmployeeContextRow
    {
        public long EmployeeId { get; set; }
        public long? OfficeId { get; set; }
        public long? ReportingOfficialId { get; set; }
    }

    private sealed class ResolvedOfficer
    {
        public long OfficerId { get; set; }
        public string OfficerType { get; set; } = "GOVERNMENT";
        public string OfficerName { get; set; } = string.Empty;
    }

    private sealed class LeaveConflictRow
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public string LeaveStatus { get; set; } = string.Empty;
        public string LeaveTypeCode { get; set; } = string.Empty;
        public bool IsHalfDay { get; set; }
        public string? FromDayType { get; set; }
        public string? ToDayType { get; set; }
    }

    private static string NormalizeApproverType(string? rawType) =>
        string.Equals(rawType, "C", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(rawType, "CONTRACTUAL", StringComparison.OrdinalIgnoreCase)
            ? "CONTRACTUAL"
            : "GOVERNMENT";

    private async Task<AttendancePolicyDto> LoadPolicyAsync(
        NpgsqlConnection connection,
        long? officeId,
        NpgsqlTransaction? transaction = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                policy_id AS "PolicyId",
                office_id AS "OfficeId",
                max_backdated_days AS "MaxBackdatedDays",
                allow_future_dates AS "AllowFutureDates",
                allowed_statuses AS "AllowedStatuses",
                self_submission_enabled AS "SelfSubmissionEnabled",
                officer_approval_required AS "OfficerApprovalRequired",
                allow_on_holidays AS "AllowOnHolidays",
                allow_on_weekly_offs AS "AllowOnWeeklyOffs",
                block_on_pending_leave AS "BlockOnPendingLeave",
                timezone_id AS "TimezoneId",
                updated_by AS "UpdatedBy",
                updated_at AS "UpdatedAt"
            FROM attendance.attendance_policy
            WHERE is_active = TRUE
              AND (office_id = @OfficeId OR office_id IS NULL)
            ORDER BY CASE WHEN office_id IS NOT NULL THEN 0 ELSE 1 END, policy_id DESC
            LIMIT 1;
            """;

        var policy = await connection.QueryFirstOrDefaultAsync<AttendancePolicyDto>(
            new CommandDefinition(sql, new { OfficeId = officeId }, transaction, cancellationToken: cancellationToken));

        return policy ?? new AttendancePolicyDto();
    }

    private async Task<(EmployeeContextRow? Employee, ResolvedOfficer? Officer)> ResolveEmployeeAndOfficerAsync(
        NpgsqlConnection connection,
        long employeeId,
        DateTime today,
        NpgsqlTransaction? transaction = null,
        CancellationToken cancellationToken = default)
    {
        const string empSql = """
            SELECT employee_id AS "EmployeeId", office_id AS "OfficeId", reporting_official_id AS "ReportingOfficialId"
            FROM employee.employee_master
            WHERE employee_id = @EmployeeId
            LIMIT 1;
            """;

        var emp = await connection.QueryFirstOrDefaultAsync<EmployeeContextRow>(
            new CommandDefinition(empSql, new { EmployeeId = employeeId }, transaction, cancellationToken: cancellationToken));

        if (emp is null) return (null, null);

        // 1. Prefer active Level 1 workflow_officer_mapping (ATTENDANCE workflow first, then LEAVE/any active Level 1)
        const string wfOfficerSql = """
            SELECT
                wom.approver_user_id AS "OfficerId",
                wom.approver_type AS "RawType",
                CASE
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL')
                        THEN COALESCE((SELECT em2.emp_name FROM employee.employee_master em2 WHERE em2.employee_id = wom.approver_user_id), 'Reporting Officer')
                    ELSE COALESCE((SELECT om.official_name FROM official.official_master om WHERE om.official_id = wom.approver_user_id), 'Reporting Officer')
                END AS "OfficerName"
            FROM workflow.workflow_officer_mapping wom
            JOIN workflow.workflow_master wm ON wm.workflow_id = wom.workflow_id AND wm.is_active = 1
            JOIN workflow.workflow_level wl ON wl.workflow_level_id = wom.workflow_level_id AND wl.level_no = 1
            WHERE wom.employee_id = @EmployeeId
              AND wom.is_active = 1
              AND wom.effective_from <= @Today
              AND (wom.effective_to IS NULL OR wom.effective_to >= @Today)
            ORDER BY
                CASE WHEN UPPER(wm.module_code) = 'ATTENDANCE' THEN 0 ELSE 1 END,
                wom.officer_mapping_id DESC
            LIMIT 1;
            """;

        var mapped = await connection.QueryFirstOrDefaultAsync<(long OfficerId, string? RawType, string OfficerName)?>(
            new CommandDefinition(wfOfficerSql, new { EmployeeId = employeeId, Today = today }, transaction, cancellationToken: cancellationToken));

        if (mapped.HasValue && mapped.Value.OfficerId > 0)
        {
            return (emp, new ResolvedOfficer
            {
                OfficerId = mapped.Value.OfficerId,
                OfficerType = NormalizeApproverType(mapped.Value.RawType),
                OfficerName = mapped.Value.OfficerName
            });
        }

        // 2. Fallback to employee_master.reporting_official_id
        if (emp.ReportingOfficialId.HasValue && emp.ReportingOfficialId.Value > 0)
        {
            const string offNameSql = """
                SELECT COALESCE(official_name, 'Reporting Officer')
                FROM official.official_master
                WHERE official_id = @OfficialId
                LIMIT 1;
                """;
            var name = await connection.QueryFirstOrDefaultAsync<string?>(
                new CommandDefinition(offNameSql, new { OfficialId = emp.ReportingOfficialId.Value }, transaction, cancellationToken: cancellationToken));

            return (emp, new ResolvedOfficer
            {
                OfficerId = emp.ReportingOfficialId.Value,
                OfficerType = "GOVERNMENT",
                OfficerName = name ?? "Reporting Officer"
            });
        }

        return (emp, null);
    }

    public async Task<AttendancePolicyDto> GetEffectivePolicyAsync(long? officeId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        return await LoadPolicyAsync(connection, officeId, null, cancellationToken);
    }

    public async Task<AttendancePolicyDto> UpdatePolicyAsync(
        UpdateAttendancePolicyRequest request,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        const string updateSql = """
            UPDATE attendance.attendance_policy
            SET max_backdated_days = @MaxBackdatedDays,
                allow_future_dates = @AllowFutureDates,
                allowed_statuses = @AllowedStatuses,
                self_submission_enabled = @SelfSubmissionEnabled,
                officer_approval_required = @OfficerApprovalRequired,
                allow_on_holidays = @AllowOnHolidays,
                allow_on_weekly_offs = @AllowOnWeeklyOffs,
                block_on_pending_leave = @BlockOnPendingLeave,
                timezone_id = @TimezoneId,
                updated_by = @UpdatedBy,
                updated_at = CURRENT_TIMESTAMP
            WHERE office_id IS NULL AND is_active = TRUE
            RETURNING
                policy_id AS "PolicyId",
                office_id AS "OfficeId",
                max_backdated_days AS "MaxBackdatedDays",
                allow_future_dates AS "AllowFutureDates",
                allowed_statuses AS "AllowedStatuses",
                self_submission_enabled AS "SelfSubmissionEnabled",
                officer_approval_required AS "OfficerApprovalRequired",
                allow_on_holidays AS "AllowOnHolidays",
                allow_on_weekly_offs AS "AllowOnWeeklyOffs",
                block_on_pending_leave AS "BlockOnPendingLeave",
                timezone_id AS "TimezoneId",
                updated_by AS "UpdatedBy",
                updated_at AS "UpdatedAt";
            """;

        var updated = await connection.QueryFirstOrDefaultAsync<AttendancePolicyDto>(
            new CommandDefinition(updateSql, new
            {
                request.MaxBackdatedDays,
                request.AllowFutureDates,
                AllowedStatuses = request.AllowedStatuses.Trim().ToUpperInvariant(),
                request.SelfSubmissionEnabled,
                request.OfficerApprovalRequired,
                request.AllowOnHolidays,
                request.AllowOnWeeklyOffs,
                request.BlockOnPendingLeave,
                TimezoneId = request.TimezoneId.Trim(),
                UpdatedBy = updatedBy
            }, tx, cancellationToken: cancellationToken));

        if (updated is null)
        {
            const string insertSql = """
                INSERT INTO attendance.attendance_policy (
                    office_id, max_backdated_days, allow_future_dates, allowed_statuses,
                    self_submission_enabled, officer_approval_required, allow_on_holidays,
                    allow_on_weekly_offs, block_on_pending_leave, timezone_id, is_active, updated_by, updated_at
                )
                VALUES (
                    NULL, @MaxBackdatedDays, @AllowFutureDates, @AllowedStatuses,
                    @SelfSubmissionEnabled, @OfficerApprovalRequired, @AllowOnHolidays,
                    @AllowOnWeeklyOffs, @BlockOnPendingLeave, @TimezoneId, TRUE, @UpdatedBy, CURRENT_TIMESTAMP
                )
                RETURNING
                    policy_id AS "PolicyId",
                    office_id AS "OfficeId",
                    max_backdated_days AS "MaxBackdatedDays",
                    allow_future_dates AS "AllowFutureDates",
                    allowed_statuses AS "AllowedStatuses",
                    self_submission_enabled AS "SelfSubmissionEnabled",
                    officer_approval_required AS "OfficerApprovalRequired",
                    allow_on_holidays AS "AllowOnHolidays",
                    allow_on_weekly_offs AS "AllowOnWeeklyOffs",
                    block_on_pending_leave AS "BlockOnPendingLeave",
                    timezone_id AS "TimezoneId",
                    updated_by AS "UpdatedBy",
                    updated_at AS "UpdatedAt";
                """;

            updated = await connection.QuerySingleAsync<AttendancePolicyDto>(
                new CommandDefinition(insertSql, new
                {
                    request.MaxBackdatedDays,
                    request.AllowFutureDates,
                    AllowedStatuses = request.AllowedStatuses.Trim().ToUpperInvariant(),
                    request.SelfSubmissionEnabled,
                    request.OfficerApprovalRequired,
                    request.AllowOnHolidays,
                    request.AllowOnWeeklyOffs,
                    request.BlockOnPendingLeave,
                    TimezoneId = request.TimezoneId.Trim(),
                    UpdatedBy = updatedBy
                }, tx, cancellationToken: cancellationToken));
        }

        await tx.CommitAsync(cancellationToken);
        return updated;
    }

    public async Task<EligibleDatesResponseDto> GetEligibleDatesAsync(
        long employeeId,
        int? month,
        int? year,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // First read employee office to load effective policy
        var tempToday = GetTodayInTimezone("Asia/Kolkata");
        var (emp, officer) = await ResolveEmployeeAndOfficerAsync(connection, employeeId, tempToday, null, cancellationToken);
        var policy = await LoadPolicyAsync(connection, emp?.OfficeId, null, cancellationToken);
        var today = GetTodayInTimezone(policy.TimezoneId);
        var minAllowed = today.AddDays(-policy.MaxBackdatedDays);

        var targetYear = year ?? today.Year;
        var targetMonth = month ?? today.Month;
        var rangeStart = new DateTime(targetYear, targetMonth, 1);
        var rangeEnd = rangeStart.AddMonths(1).AddDays(-1);
        if (minAllowed < rangeStart) rangeStart = minAllowed;
        if (today > rangeEnd) rangeEnd = today;

        var holidays = (await connection.QueryAsync<(DateTime HolidayDate, string HolidayName)>(
            new CommandDefinition("""
                SELECT holiday_date AS "HolidayDate", holiday_name AS "HolidayName"
                FROM master.holiday_master
                WHERE is_active = TRUE AND holiday_date BETWEEN @StartDate AND @EndDate;
                """, new { StartDate = rangeStart, EndDate = rangeEnd }, cancellationToken: cancellationToken)))
            .ToDictionary(x => x.HolidayDate.Date, x => x.HolidayName);

        var leaves = (await connection.QueryAsync<LeaveConflictRow>(
            new CommandDefinition("""
                SELECT from_date AS "FromDate", to_date AS "ToDate",
                       UPPER(leave_status) AS "LeaveStatus", leave_type_code AS "LeaveTypeCode",
                       COALESCE(is_half_day, FALSE) AS "IsHalfDay",
                       from_day_type AS "FromDayType", to_day_type AS "ToDayType"
                FROM leave.employee_leave
                WHERE employee_id = @EmployeeId
                  AND from_date <= @EndDate AND to_date >= @StartDate
                  AND UPPER(leave_status) NOT IN ('REJECTED', 'CANCELLED', 'WITHDRAWN');
                """, new { EmployeeId = employeeId, StartDate = rangeStart, EndDate = rangeEnd }, cancellationToken: cancellationToken)))
            .ToList();

        var existingAtt = (await connection.QueryAsync<(DateTime AttendanceDate, string AttendanceStatus, string SubmissionStatus)>(
            new CommandDefinition("""
                SELECT attendance_date AS "AttendanceDate", attendance_status AS "AttendanceStatus", submission_status AS "SubmissionStatus"
                FROM attendance.employee_attendance
                WHERE employee_id = @EmployeeId AND attendance_date BETWEEN @StartDate AND @EndDate;
                """, new { EmployeeId = employeeId, StartDate = rangeStart, EndDate = rangeEnd }, cancellationToken: cancellationToken)))
            .ToDictionary(x => x.AttendanceDate.Date, x => (x.AttendanceStatus, x.SubmissionStatus));

        var allowedList = policy.AllowedStatuses
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToUpperInvariant())
            .ToList();

        var dates = new List<EligibleDateInfoDto>();
        for (var dt = minAllowed; dt <= today; dt = dt.AddDays(1))
        {
            var info = EvaluateDateEligibility(dt, today, minAllowed, policy, holidays, leaves, existingAtt);
            dates.Add(info);
        }

        return new EligibleDatesResponseDto
        {
            Today = today,
            MinAllowedDate = minAllowed,
            MaxBackdatedDays = policy.MaxBackdatedDays,
            SelfSubmissionEnabled = policy.SelfSubmissionEnabled,
            AllowedStatuses = allowedList,
            TimezoneId = policy.TimezoneId,
            HasReportingOfficer = officer is not null,
            ReportingOfficerName = officer?.OfficerName,
            Dates = dates
        };
    }

    private static EligibleDateInfoDto EvaluateDateEligibility(
        DateTime dt,
        DateTime today,
        DateTime minAllowed,
        AttendancePolicyDto policy,
        Dictionary<DateTime, string> holidays,
        List<LeaveConflictRow> leaves,
        Dictionary<DateTime, (string AttendanceStatus, string SubmissionStatus)> existingAtt)
    {
        var d = dt.Date;
        var info = new EligibleDateInfoDto { Date = d, IsEligible = true };

        if (!policy.SelfSubmissionEnabled)
        {
            info.IsEligible = false;
            info.IneligibleReason = "Employee self-attendance submission is currently disabled by policy.";
        }
        else if (!policy.AllowFutureDates && d > today)
        {
            info.IsEligible = false;
            info.IneligibleReason = $"Future date ({d:dd-MMM-yyyy}) is not allowed.";
        }
        else if (d < minAllowed)
        {
            info.IsEligible = false;
            info.IneligibleReason = $"Date ({d:dd-MMM-yyyy}) exceeds the maximum backdated limit of {policy.MaxBackdatedDays} day(s).";
        }

        if (holidays.TryGetValue(d, out var holidayName))
        {
            info.IsHoliday = true;
            info.HolidayName = holidayName;
            if (!policy.AllowOnHolidays && info.IsEligible)
            {
                info.IsEligible = false;
                info.IneligibleReason = $"Official holiday: {holidayName}.";
            }
        }

        if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            info.IsWeeklyOff = true;
            if (!policy.AllowOnWeeklyOffs && info.IsEligible)
            {
                info.IsEligible = false;
                info.IneligibleReason = $"Weekly off ({d.DayOfWeek}).";
            }
        }

        var leave = leaves.FirstOrDefault(l => d >= l.FromDate.Date && d <= l.ToDate.Date);
        if (leave is not null)
        {
            info.HasLeave = true;
            info.LeaveStatus = leave.LeaveStatus;
            info.LeaveTypeCode = leave.LeaveTypeCode;
            info.IsHalfDayLeave = IsHalfDayOnDate(leave, d);

            if (leave.LeaveStatus == "APPROVED" && !info.IsHalfDayLeave && info.IsEligible)
            {
                info.IsEligible = false;
                info.IneligibleReason = $"Approved full-day leave ({leave.LeaveTypeCode}) exists for this date.";
            }
            else if (leave.LeaveStatus == "PENDING" && policy.BlockOnPendingLeave && info.IsEligible)
            {
                info.IsEligible = false;
                info.IneligibleReason = $"Pending leave application ({leave.LeaveTypeCode}) exists for this date.";
            }
        }

        if (existingAtt.TryGetValue(d, out var att))
        {
            info.ExistingAttendanceStatus = att.AttendanceStatus;
            info.ExistingSubmissionStatus = att.SubmissionStatus;
            if (att.SubmissionStatus == "PENDING" && info.IsEligible)
            {
                info.IsEligible = false;
                info.IneligibleReason = "Attendance already submitted and pending approval.";
            }
            else if (att.SubmissionStatus == "APPROVED" && info.IsEligible)
            {
                info.IsEligible = false;
                info.IneligibleReason = "Attendance already approved and locked.";
            }
        }

        return info;
    }

    private static bool IsHalfDayOnDate(LeaveConflictRow leave, DateTime date)
    {
        if (leave.FromDate.Date == leave.ToDate.Date)
        {
            return leave.IsHalfDay || string.Equals(leave.FromDayType, "HALF", StringComparison.OrdinalIgnoreCase);
        }
        if (date == leave.FromDate.Date)
        {
            return string.Equals(leave.FromDayType, "HALF", StringComparison.OrdinalIgnoreCase);
        }
        if (date == leave.ToDate.Date)
        {
            return string.Equals(leave.ToDayType, "HALF", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    public async Task<BulkSubmitAttendanceResultDto> SubmitAttendanceAsync(
        long employeeId,
        string performedByUserId,
        List<DateTime> dates,
        string attendanceStatus,
        string? employeeRemarks,
        CancellationToken cancellationToken = default)
    {
        var normalizedStatus = (attendanceStatus ?? string.Empty).Trim().ToUpperInvariant();
        if (!ValidAllStatuses.Contains(normalizedStatus))
        {
            return new BulkSubmitAttendanceResultDto
            {
                Success = false,
                Message = $"Invalid attendance status '{attendanceStatus}'."
            };
        }

        var distinctDates = dates.Select(d => d.Date).Distinct().OrderBy(d => d).ToList();
        if (distinctDates.Count == 0)
        {
            return new BulkSubmitAttendanceResultDto
            {
                Success = false,
                Message = "At least one attendance date must be selected."
            };
        }

        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        var tempToday = GetTodayInTimezone("Asia/Kolkata");
        var (emp, officer) = await ResolveEmployeeAndOfficerAsync(connection, employeeId, tempToday, tx, cancellationToken);
        if (emp is null)
        {
            await tx.RollbackAsync(cancellationToken);
            return new BulkSubmitAttendanceResultDto
            {
                Success = false,
                Message = "Employee profile not found."
            };
        }

        if (officer is null)
        {
            await tx.RollbackAsync(cancellationToken);
            return new BulkSubmitAttendanceResultDto
            {
                Success = false,
                Message = "No Reporting Officer is mapped to your employee record. Please contact your administrator before submitting attendance."
            };
        }

        var policy = await LoadPolicyAsync(connection, emp.OfficeId, tx, cancellationToken);
        if (!policy.SelfSubmissionEnabled)
        {
            await tx.RollbackAsync(cancellationToken);
            return new BulkSubmitAttendanceResultDto
            {
                Success = false,
                Message = "Employee self-attendance submission is currently disabled by organization policy."
            };
        }

        var allowedStatuses = policy.AllowedStatuses
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToUpperInvariant())
            .ToHashSet();

        if (!allowedStatuses.Contains(normalizedStatus))
        {
            await tx.RollbackAsync(cancellationToken);
            return new BulkSubmitAttendanceResultDto
            {
                Success = false,
                Message = $"Status '{normalizedStatus}' cannot be self-submitted. Allowed statuses: {string.Join(", ", allowedStatuses)}."
            };
        }

        var today = GetTodayInTimezone(policy.TimezoneId);
        var minAllowed = today.AddDays(-policy.MaxBackdatedDays);
        var minDate = distinctDates.First();
        var maxDate = distinctDates.Last();

        var holidays = (await connection.QueryAsync<(DateTime HolidayDate, string HolidayName)>(
            new CommandDefinition("""
                SELECT holiday_date AS "HolidayDate", holiday_name AS "HolidayName"
                FROM master.holiday_master
                WHERE is_active = TRUE AND holiday_date BETWEEN @StartDate AND @EndDate;
                """, new { StartDate = minDate, EndDate = maxDate }, tx, cancellationToken: cancellationToken)))
            .ToDictionary(x => x.HolidayDate.Date, x => x.HolidayName);

        var leaves = (await connection.QueryAsync<LeaveConflictRow>(
            new CommandDefinition("""
                SELECT from_date AS "FromDate", to_date AS "ToDate",
                       UPPER(leave_status) AS "LeaveStatus", leave_type_code AS "LeaveTypeCode",
                       COALESCE(is_half_day, FALSE) AS "IsHalfDay",
                       from_day_type AS "FromDayType", to_day_type AS "ToDayType"
                FROM leave.employee_leave
                WHERE employee_id = @EmployeeId
                  AND from_date <= @EndDate AND to_date >= @StartDate
                  AND UPPER(leave_status) NOT IN ('REJECTED', 'CANCELLED', 'WITHDRAWN');
                """, new { EmployeeId = employeeId, StartDate = minDate, EndDate = maxDate }, tx, cancellationToken: cancellationToken)))
            .ToList();

        var existingRows = (await connection.QueryAsync<(long AttendanceId, DateTime AttendanceDate, string AttendanceStatus, string SubmissionStatus)>(
            new CommandDefinition("""
                SELECT attendance_id AS "AttendanceId", attendance_date AS "AttendanceDate",
                       attendance_status AS "AttendanceStatus", submission_status AS "SubmissionStatus"
                FROM attendance.employee_attendance
                WHERE employee_id = @EmployeeId AND attendance_date BETWEEN @StartDate AND @EndDate
                FOR UPDATE;
                """, new { EmployeeId = employeeId, StartDate = minDate, EndDate = maxDate }, tx, cancellationToken: cancellationToken)))
            .ToDictionary(x => x.AttendanceDate.Date, x => x);

        var initialSubmissionStatus = policy.OfficerApprovalRequired ? "PENDING" : "APPROVED";
        var submittedRecords = new List<AttendanceRecordDto>();
        var trimmedRemarks = string.IsNullOrWhiteSpace(employeeRemarks) ? null : employeeRemarks.Trim();

        foreach (var dt in distinctDates)
        {
            if (!policy.AllowFutureDates && dt > today)
            {
                await tx.RollbackAsync(cancellationToken);
                return new BulkSubmitAttendanceResultDto
                {
                    Success = false,
                    FailedDate = dt,
                    Message = $"Future date attendance is not allowed ({dt:dd-MMM-yyyy}). Today is {today:dd-MMM-yyyy}."
                };
            }

            if (dt < minAllowed)
            {
                await tx.RollbackAsync(cancellationToken);
                return new BulkSubmitAttendanceResultDto
                {
                    Success = false,
                    FailedDate = dt,
                    Message = $"Attendance date {dt:dd-MMM-yyyy} exceeds the configured backdate limit of {policy.MaxBackdatedDays} day(s)."
                };
            }

            if (!policy.AllowOnHolidays && holidays.TryGetValue(dt, out var holidayName))
            {
                await tx.RollbackAsync(cancellationToken);
                return new BulkSubmitAttendanceResultDto
                {
                    Success = false,
                    FailedDate = dt,
                    Message = $"Selected date {dt:dd-MMM-yyyy} is an official holiday ({holidayName})."
                };
            }

            if (!policy.AllowOnWeeklyOffs && dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                await tx.RollbackAsync(cancellationToken);
                return new BulkSubmitAttendanceResultDto
                {
                    Success = false,
                    FailedDate = dt,
                    Message = $"Selected date {dt:dd-MMM-yyyy} is a weekly off ({dt.DayOfWeek})."
                };
            }

            var leave = leaves.FirstOrDefault(l => dt >= l.FromDate.Date && dt <= l.ToDate.Date);
            if (leave is not null)
            {
                var isHalf = IsHalfDayOnDate(leave, dt);
                if (leave.LeaveStatus == "APPROVED")
                {
                    if (!isHalf)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return new BulkSubmitAttendanceResultDto
                        {
                            Success = false,
                            FailedDate = dt,
                            Message = $"Approved full-day leave ({leave.LeaveTypeCode}) exists on {dt:dd-MMM-yyyy}."
                        };
                    }
                    if (normalizedStatus != "HALF_DAY")
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return new BulkSubmitAttendanceResultDto
                        {
                            Success = false,
                            FailedDate = dt,
                            Message = $"Approved half-day leave ({leave.LeaveTypeCode}) exists on {dt:dd-MMM-yyyy}. Only HALF_DAY attendance may be marked."
                        };
                    }
                }
                else if (leave.LeaveStatus == "PENDING" && policy.BlockOnPendingLeave)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return new BulkSubmitAttendanceResultDto
                    {
                        Success = false,
                        FailedDate = dt,
                        Message = $"A pending leave request ({leave.LeaveTypeCode}) exists on {dt:dd-MMM-yyyy}."
                    };
                }
            }

            if (existingRows.TryGetValue(dt, out var existing))
            {
                if (existing.SubmissionStatus == "PENDING")
                {
                    await tx.RollbackAsync(cancellationToken);
                    return new BulkSubmitAttendanceResultDto
                    {
                        Success = false,
                        FailedDate = dt,
                        Message = $"Attendance for {dt:dd-MMM-yyyy} is already submitted and pending officer approval."
                    };
                }

                if (existing.SubmissionStatus == "APPROVED")
                {
                    await tx.RollbackAsync(cancellationToken);
                    return new BulkSubmitAttendanceResultDto
                    {
                        Success = false,
                        FailedDate = dt,
                        Message = $"Attendance for {dt:dd-MMM-yyyy} is already approved and locked."
                    };
                }

                // REJECTED -> Resubmit
                const string resubmitSql = """
                    UPDATE attendance.employee_attendance
                    SET attendance_status = @AttendanceStatus,
                        submission_status = @SubmissionStatus,
                        reporting_officer_id = @OfficerId,
                        reporting_officer_type = @OfficerType,
                        employee_remarks = @EmployeeRemarks,
                        officer_remarks = NULL,
                        approved_by = NULL,
                        approved_on = NULL,
                        submitted_on = CURRENT_TIMESTAMP,
                        updated_by = @UpdatedBy,
                        updated_on = CURRENT_TIMESTAMP,
                        resubmission_count = resubmission_count + 1
                    WHERE attendance_id = @AttendanceId
                    RETURNING
                        attendance_id AS "AttendanceId",
                        employee_id AS "EmployeeId",
                        attendance_date AS "AttendanceDate",
                        attendance_status AS "AttendanceStatus",
                        submission_status AS "SubmissionStatus",
                        reporting_officer_id AS "ReportingOfficerId",
                        reporting_officer_type AS "ReportingOfficerType",
                        employee_remarks AS "EmployeeRemarks",
                        officer_remarks AS "OfficerRemarks",
                        submitted_on AS "SubmittedOn",
                        resubmission_count AS "ResubmissionCount";
                    """;

                var updated = await connection.QuerySingleAsync<AttendanceRecordDto>(
                    new CommandDefinition(resubmitSql, new
                    {
                        AttendanceId = existing.AttendanceId,
                        AttendanceStatus = normalizedStatus,
                        SubmissionStatus = initialSubmissionStatus,
                        OfficerId = officer.OfficerId,
                        OfficerType = officer.OfficerType,
                        EmployeeRemarks = trimmedRemarks,
                        UpdatedBy = performedByUserId
                    }, tx, cancellationToken: cancellationToken));

                updated.ReportingOfficerName = officer.OfficerName;
                submittedRecords.Add(updated);

                await InsertActionLogAsync(connection, tx, updated.AttendanceId, employeeId, performedByUserId,
                    employeeId, "CONTRACTUAL", "RESUBMIT",
                    existing.AttendanceStatus, normalizedStatus,
                    existing.SubmissionStatus, initialSubmissionStatus,
                    trimmedRemarks ?? "Resubmitted rejected attendance", cancellationToken);
            }
            else
            {
                const string insertSql = """
                    INSERT INTO attendance.employee_attendance (
                        employee_id, attendance_date, attendance_status, submission_status,
                        reporting_officer_id, reporting_officer_type, employee_remarks,
                        submitted_on, created_by, created_on
                    )
                    VALUES (
                        @EmployeeId, @AttendanceDate, @AttendanceStatus, @SubmissionStatus,
                        @OfficerId, @OfficerType, @EmployeeRemarks,
                        CURRENT_TIMESTAMP, @CreatedBy, CURRENT_TIMESTAMP
                    )
                    RETURNING
                        attendance_id AS "AttendanceId",
                        employee_id AS "EmployeeId",
                        attendance_date AS "AttendanceDate",
                        attendance_status AS "AttendanceStatus",
                        submission_status AS "SubmissionStatus",
                        reporting_officer_id AS "ReportingOfficerId",
                        reporting_officer_type AS "ReportingOfficerType",
                        employee_remarks AS "EmployeeRemarks",
                        officer_remarks AS "OfficerRemarks",
                        submitted_on AS "SubmittedOn",
                        resubmission_count AS "ResubmissionCount";
                    """;

                var inserted = await connection.QuerySingleAsync<AttendanceRecordDto>(
                    new CommandDefinition(insertSql, new
                    {
                        EmployeeId = employeeId,
                        AttendanceDate = dt,
                        AttendanceStatus = normalizedStatus,
                        SubmissionStatus = initialSubmissionStatus,
                        OfficerId = officer.OfficerId,
                        OfficerType = officer.OfficerType,
                        EmployeeRemarks = trimmedRemarks,
                        CreatedBy = performedByUserId
                    }, tx, cancellationToken: cancellationToken));

                inserted.ReportingOfficerName = officer.OfficerName;
                submittedRecords.Add(inserted);

                await InsertActionLogAsync(connection, tx, inserted.AttendanceId, employeeId, performedByUserId,
                    employeeId, "CONTRACTUAL", "SUBMIT",
                    null, normalizedStatus,
                    null, initialSubmissionStatus,
                    trimmedRemarks, cancellationToken);
            }
        }

        await tx.CommitAsync(cancellationToken);

        return new BulkSubmitAttendanceResultDto
        {
            Success = true,
            Message = submittedRecords.Count == 1
                ? "Attendance submitted successfully."
                : $"{submittedRecords.Count} attendance records submitted successfully.",
            SubmittedCount = submittedRecords.Count,
            AttendanceRecords = submittedRecords
        };
    }

    private static Task InsertActionLogAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction tx,
        long attendanceId,
        long employeeId,
        string performedBy,
        long? actorId,
        string? actorType,
        string actionType,
        string? prevAttStatus,
        string? newAttStatus,
        string? prevSubStatus,
        string? newSubStatus,
        string? remarks,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO attendance.attendance_action_log (
                attendance_id, employee_id, action_performed_by, action_by_actor_id, action_by_actor_type,
                action_type, previous_attendance_status, new_attendance_status,
                previous_submission_status, new_submission_status, remarks, action_timestamp
            )
            VALUES (
                @AttendanceId, @EmployeeId, @PerformedBy, @ActorId, @ActorType,
                @ActionType, @PrevAttStatus, @NewAttStatus,
                @PrevSubStatus, @NewSubStatus, @Remarks, CURRENT_TIMESTAMP
            );
            """;

        return connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            AttendanceId = attendanceId,
            EmployeeId = employeeId,
            PerformedBy = performedBy,
            ActorId = actorId,
            ActorType = actorType,
            ActionType = actionType,
            PrevAttStatus = prevAttStatus,
            NewAttStatus = newAttStatus,
            PrevSubStatus = prevSubStatus,
            NewSubStatus = newSubStatus,
            Remarks = remarks
        }, tx, cancellationToken: cancellationToken));
    }

    private const string BaseAttendanceSelect = """
        SELECT
            ea.attendance_id AS "AttendanceId",
            ea.employee_id AS "EmployeeId",
            COALESCE(NULLIF(em.emp_code, ''), em.contract_no) AS "EmployeeCode",
            em.emp_name AS "EmployeeName",
            COALESCE(dm.designation_name, 'Staff') AS "DesignationName",
            COALESCE(om.office_name, 'Office') AS "OfficeName",
            ea.attendance_date AS "AttendanceDate",
            ea.attendance_status AS "AttendanceStatus",
            ea.submission_status AS "SubmissionStatus",
            ea.reporting_officer_id AS "ReportingOfficerId",
            ea.reporting_officer_type AS "ReportingOfficerType",
            CASE
                WHEN ea.reporting_officer_type = 'CONTRACTUAL'
                    THEN COALESCE((SELECT em2.emp_name FROM employee.employee_master em2 WHERE em2.employee_id = ea.reporting_officer_id), 'Reporting Officer')
                ELSE COALESCE((SELECT offm.official_name FROM official.official_master offm WHERE offm.official_id = ea.reporting_officer_id), 'Reporting Officer')
            END AS "ReportingOfficerName",
            ea.employee_remarks AS "EmployeeRemarks",
            ea.officer_remarks AS "OfficerRemarks",
            ea.submitted_on AS "SubmittedOn",
            ea.approved_by AS "ApprovedBy",
            ea.approved_on AS "ApprovedOn",
            ea.resubmission_count AS "ResubmissionCount"
        FROM attendance.employee_attendance ea
        JOIN employee.employee_master em ON em.employee_id = ea.employee_id
        LEFT JOIN master.designation_master dm ON dm.designation_id = em.designation_id AND dm.lang_code = 1
        LEFT JOIN master.office_master om ON om.office_id = em.office_id AND om.lang_code = 1
        
        """;

    public async Task<IReadOnlyList<AttendanceRecordDto>> GetMyAttendanceAsync(
        long employeeId,
        int? month,
        int? year,
        DateTime? fromDate,
        DateTime? toDate,
        string? attendanceStatus,
        string? submissionStatus,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var sql = BaseAttendanceSelect + """
            WHERE ea.employee_id = @EmployeeId
              AND (CAST(@Month AS INT) IS NULL OR EXTRACT(MONTH FROM ea.attendance_date) = CAST(@Month AS INT))
              AND (CAST(@Year AS INT) IS NULL OR EXTRACT(YEAR FROM ea.attendance_date) = CAST(@Year AS INT))
              AND (CAST(@FromDate AS DATE) IS NULL OR ea.attendance_date >= CAST(@FromDate AS DATE))
              AND (CAST(@ToDate AS DATE) IS NULL OR ea.attendance_date <= CAST(@ToDate AS DATE))
              AND (CAST(@AttendanceStatus AS VARCHAR) IS NULL OR ea.attendance_status = CAST(@AttendanceStatus AS VARCHAR))
              AND (CAST(@SubmissionStatus AS VARCHAR) IS NULL OR ea.submission_status = CAST(@SubmissionStatus AS VARCHAR))
            ORDER BY ea.attendance_date DESC, ea.attendance_id DESC;
            """;

        var list = await connection.QueryAsync<AttendanceRecordDto>(new CommandDefinition(sql, new
        {
            EmployeeId = employeeId,
            Month = month,
            Year = year,
            FromDate = fromDate?.Date,
            ToDate = toDate?.Date,
            AttendanceStatus = string.IsNullOrWhiteSpace(attendanceStatus) || attendanceStatus == "ALL" ? null : attendanceStatus.Trim().ToUpperInvariant(),
            SubmissionStatus = string.IsNullOrWhiteSpace(submissionStatus) || submissionStatus == "ALL" ? null : submissionStatus.Trim().ToUpperInvariant()
        }, cancellationToken: cancellationToken));

        return list.ToList().AsReadOnly();
    }

    public async Task<MyAttendanceSummaryDto> GetMySummaryAsync(
        long employeeId,
        int month,
        int year,
        string? attendanceStatus,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var monthStart = new DateTime(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var statusFilter = string.IsNullOrWhiteSpace(attendanceStatus) || attendanceStatus == "ALL"
            ? null
            : attendanceStatus.Trim().ToUpperInvariant();

        var records = (await connection.QueryAsync<AttendanceRecordDto>(new CommandDefinition(
            BaseAttendanceSelect + """
                WHERE ea.employee_id = @EmployeeId
                  AND ea.attendance_date BETWEEN @MonthStart AND @MonthEnd
                  AND (@StatusFilter IS NULL OR ea.attendance_status = @StatusFilter)
                ORDER BY ea.attendance_date DESC;
                """,
            new { EmployeeId = employeeId, MonthStart = monthStart, MonthEnd = monthEnd, StatusFilter = statusFilter },
            cancellationToken: cancellationToken))).ToList();

        var holidayCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*)::int FROM master.holiday_master
            WHERE is_active = TRUE AND holiday_date BETWEEN @MonthStart AND @MonthEnd;
            """, new { MonthStart = monthStart, MonthEnd = monthEnd }, cancellationToken: cancellationToken));

        int weeklyOffs = 0;
        for (var dt = monthStart; dt <= monthEnd; dt = dt.AddDays(1))
        {
            if (dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) weeklyOffs++;
        }

        var approvedLeaveDays = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COALESCE(SUM(total_days), 0)::int
            FROM leave.employee_leave
            WHERE employee_id = @EmployeeId
              AND UPPER(leave_status) = 'APPROVED'
              AND from_date <= @MonthEnd AND to_date >= @MonthStart;
            """, new { EmployeeId = employeeId, MonthStart = monthStart, MonthEnd = monthEnd }, cancellationToken: cancellationToken));

        return new MyAttendanceSummaryDto
        {
            Month = month,
            Year = year,
            TotalPresent = records.Count(r => r.AttendanceStatus == "PRESENT"),
            TotalAbsent = records.Count(r => r.AttendanceStatus == "ABSENT"),
            TotalHalfDay = records.Count(r => r.AttendanceStatus == "HALF_DAY"),
            TotalOnDuty = records.Count(r => r.AttendanceStatus == "ON_DUTY"),
            TotalLeave = Math.Max(records.Count(r => r.AttendanceStatus == "LEAVE"), approvedLeaveDays),
            TotalHolidays = holidayCount,
            TotalWeeklyOffs = weeklyOffs,
            TotalApproved = records.Count(r => r.SubmissionStatus == "APPROVED"),
            TotalPending = records.Count(r => r.SubmissionStatus == "PENDING"),
            TotalRejected = records.Count(r => r.SubmissionStatus == "REJECTED"),
            TotalSubmitted = records.Count,
            RecentRecords = records.Take(10).ToList()
        };
    }

    public async Task<OfficerDashboardDto> GetOfficerDashboardAsync(
        long actorId,
        string actorType,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string countsSql = """
            SELECT
                COUNT(*) FILTER (WHERE submission_status = 'PENDING')::int AS "TotalPending",
                COUNT(*) FILTER (WHERE submission_status = 'APPROVED')::int AS "TotalApproved",
                COUNT(*) FILTER (WHERE submission_status = 'REJECTED')::int AS "TotalRejected"
            FROM attendance.employee_attendance
            WHERE (@IsSuperAdmin = TRUE OR (reporting_officer_id = @ActorId AND reporting_officer_type = @ActorType));
            """;

        var counts = await connection.QuerySingleAsync<(int TotalPending, int TotalApproved, int TotalRejected)>(
            new CommandDefinition(countsSql, new { ActorId = actorId, ActorType = actorType, IsSuperAdmin = isSuperAdmin }, cancellationToken: cancellationToken));

        var mappedCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(DISTINCT emp_id)::int FROM (
                SELECT wom.employee_id AS emp_id
                FROM workflow.workflow_officer_mapping wom
                JOIN workflow.workflow_level wl ON wl.workflow_level_id = wom.workflow_level_id AND wl.level_no = 1
                WHERE wom.is_active = 1
                  AND (@IsSuperAdmin = TRUE OR (
                      wom.approver_user_id = @ActorId
                      AND (CASE WHEN UPPER(COALESCE(wom.approver_type,'G')) IN ('C','CONTRACTUAL') THEN 'CONTRACTUAL' ELSE 'GOVERNMENT' END) = @ActorType
                  ))
                UNION
                SELECT em.employee_id AS emp_id
                FROM employee.employee_master em
                WHERE em.reporting_official_id IS NOT NULL
                  AND (@IsSuperAdmin = TRUE OR (@ActorType = 'GOVERNMENT' AND em.reporting_official_id = @ActorId))
            ) t;
            """, new { ActorId = actorId, ActorType = actorType, IsSuperAdmin = isSuperAdmin }, cancellationToken: cancellationToken));

        var recent = (await connection.QueryAsync<AttendanceRecordDto>(new CommandDefinition(
            BaseAttendanceSelect + """
                WHERE (@IsSuperAdmin = TRUE OR (ea.reporting_officer_id = @ActorId AND ea.reporting_officer_type = @ActorType))
                ORDER BY ea.submitted_on DESC, ea.attendance_id DESC
                LIMIT 10;
                """,
            new { ActorId = actorId, ActorType = actorType, IsSuperAdmin = isSuperAdmin },
            cancellationToken: cancellationToken))).ToList();

        return new OfficerDashboardDto
        {
            TotalPending = counts.TotalPending,
            TotalApproved = counts.TotalApproved,
            TotalRejected = counts.TotalRejected,
            TotalEmployeesUnderOfficer = mappedCount,
            RecentSubmissions = recent
        };
    }

    public Task<IReadOnlyList<AttendanceRecordDto>> GetPendingApprovalsAsync(
        long actorId,
        string actorType,
        bool isSuperAdmin,
        long? employeeId,
        DateTime? attendanceDate,
        int? month,
        int? year,
        string? attendanceStatus,
        CancellationToken cancellationToken = default) =>
        GetEmployeeAttendanceForOfficerAsync(actorId, actorType, isSuperAdmin, employeeId, attendanceDate, month, year, attendanceStatus, "PENDING", cancellationToken);

    public async Task<IReadOnlyList<AttendanceRecordDto>> GetEmployeeAttendanceForOfficerAsync(
        long actorId,
        string actorType,
        bool isSuperAdmin,
        long? employeeId,
        DateTime? attendanceDate,
        int? month,
        int? year,
        string? attendanceStatus,
        string? submissionStatus,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var sql = BaseAttendanceSelect + """
            WHERE (@IsSuperAdmin = TRUE OR (ea.reporting_officer_id = @ActorId AND ea.reporting_officer_type = @ActorType))
              AND (CAST(@EmployeeId AS BIGINT) IS NULL OR ea.employee_id = CAST(@EmployeeId AS BIGINT))
              AND (CAST(@AttendanceDate AS DATE) IS NULL OR ea.attendance_date = CAST(@AttendanceDate AS DATE))
              AND (CAST(@Month AS INT) IS NULL OR EXTRACT(MONTH FROM ea.attendance_date) = CAST(@Month AS INT))
              AND (CAST(@Year AS INT) IS NULL OR EXTRACT(YEAR FROM ea.attendance_date) = CAST(@Year AS INT))
              AND (CAST(@AttendanceStatus AS VARCHAR) IS NULL OR ea.attendance_status = CAST(@AttendanceStatus AS VARCHAR))
              AND (CAST(@SubmissionStatus AS VARCHAR) IS NULL OR ea.submission_status = CAST(@SubmissionStatus AS VARCHAR))
            ORDER BY
                CASE WHEN ea.submission_status = 'PENDING' THEN 0 ELSE 1 END,
                ea.attendance_date DESC,
                ea.submitted_on DESC;
            """;

        var list = await connection.QueryAsync<AttendanceRecordDto>(new CommandDefinition(sql, new
        {
            ActorId = actorId,
            ActorType = actorType,
            IsSuperAdmin = isSuperAdmin,
            EmployeeId = employeeId,
            AttendanceDate = attendanceDate?.Date,
            Month = month,
            Year = year,
            AttendanceStatus = string.IsNullOrWhiteSpace(attendanceStatus) || attendanceStatus == "ALL" ? null : attendanceStatus.Trim().ToUpperInvariant(),
            SubmissionStatus = string.IsNullOrWhiteSpace(submissionStatus) || submissionStatus == "ALL" ? null : submissionStatus.Trim().ToUpperInvariant()
        }, cancellationToken: cancellationToken));

        return list.ToList().AsReadOnly();
    }

    public async Task<IReadOnlyList<MappedEmployeeFilterDto>> GetMappedEmployeesForOfficerAsync(
        long actorId,
        string actorType,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT DISTINCT
                em.employee_id AS "EmployeeId",
                COALESCE(NULLIF(em.emp_code, ''), em.contract_no) AS "EmployeeCode",
                em.emp_name AS "EmployeeName"
            FROM employee.employee_master em
            WHERE @IsSuperAdmin = TRUE
               OR EXISTS (
                   SELECT 1 FROM workflow.workflow_officer_mapping wom
                   JOIN workflow.workflow_level wl ON wl.workflow_level_id = wom.workflow_level_id AND wl.level_no = 1
                   WHERE wom.employee_id = em.employee_id
                     AND wom.is_active = 1
                     AND wom.approver_user_id = @ActorId
                     AND (CASE WHEN UPPER(COALESCE(wom.approver_type,'G')) IN ('C','CONTRACTUAL') THEN 'CONTRACTUAL' ELSE 'GOVERNMENT' END) = @ActorType
               )
               OR (@ActorType = 'GOVERNMENT' AND em.reporting_official_id = @ActorId)
               OR EXISTS (
                   SELECT 1 FROM attendance.employee_attendance ea
                   WHERE ea.employee_id = em.employee_id
                     AND ea.reporting_officer_id = @ActorId
                     AND ea.reporting_officer_type = @ActorType
               )
            ORDER BY em.emp_name ASC;
            """;

        var list = await connection.QueryAsync<MappedEmployeeFilterDto>(
            new CommandDefinition(sql, new { ActorId = actorId, ActorType = actorType, IsSuperAdmin = isSuperAdmin }, cancellationToken: cancellationToken));

        return list.ToList().AsReadOnly();
    }

    public async Task<BulkApprovalItemResultDto> ProcessSingleDecisionAsync(
        long attendanceId,
        long actorId,
        string actorType,
        bool isSuperAdmin,
        string performedByUserId,
        bool approve,
        string? remarks,
        CancellationToken cancellationToken = default)
    {
        var bulk = await ProcessBulkDecisionAsync(
            [attendanceId], actorId, actorType, isSuperAdmin, performedByUserId, approve, remarks, cancellationToken);
        return bulk.Results.FirstOrDefault() ?? new BulkApprovalItemResultDto
        {
            AttendanceId = attendanceId,
            Success = false,
            Message = "Attendance record not found."
        };
    }

    public async Task<BulkApprovalResultDto> ProcessBulkDecisionAsync(
        List<long> attendanceIds,
        long actorId,
        string actorType,
        bool isSuperAdmin,
        string performedByUserId,
        bool approve,
        string? remarks,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = attendanceIds.Distinct().ToList();
        var trimmedRemarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();

        if (!approve && string.IsNullOrWhiteSpace(trimmedRemarks))
        {
            return new BulkApprovalResultDto
            {
                Success = false,
                Message = "Rejection remarks are mandatory."
            };
        }

        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        var results = new List<BulkApprovalItemResultDto>();
        int processed = 0;
        int skipped = 0;
        var targetStatus = approve ? "APPROVED" : "REJECTED";
        var actionType = approve ? "APPROVE" : "REJECT";

        foreach (var id in distinctIds)
        {
            var row = await connection.QueryFirstOrDefaultAsync<(
                long AttendanceId,
                long EmployeeId,
                string AttendanceStatus,
                string SubmissionStatus,
                long ReportingOfficerId,
                string ReportingOfficerType)?>(
                new CommandDefinition("""
                    SELECT attendance_id AS "AttendanceId",
                           employee_id AS "EmployeeId",
                           attendance_status AS "AttendanceStatus",
                           submission_status AS "SubmissionStatus",
                           reporting_officer_id AS "ReportingOfficerId",
                           reporting_officer_type AS "ReportingOfficerType"
                    FROM attendance.employee_attendance
                    WHERE attendance_id = @AttendanceId
                    FOR UPDATE;
                    """, new { AttendanceId = id }, tx, cancellationToken: cancellationToken));

            if (!row.HasValue)
            {
                skipped++;
                results.Add(new BulkApprovalItemResultDto
                {
                    AttendanceId = id,
                    Success = false,
                    Message = "Attendance record not found."
                });
                continue;
            }

            if (!isSuperAdmin && (row.Value.ReportingOfficerId != actorId || !string.Equals(row.Value.ReportingOfficerType, actorType, StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                results.Add(new BulkApprovalItemResultDto
                {
                    AttendanceId = id,
                    Success = false,
                    Message = "Unauthorized: You are not the mapped Reporting Officer for this employee."
                });
                continue;
            }

            if (!string.Equals(row.Value.SubmissionStatus, "PENDING", StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                results.Add(new BulkApprovalItemResultDto
                {
                    AttendanceId = id,
                    Success = false,
                    Message = $"Record is already {row.Value.SubmissionStatus} and cannot be processed again."
                });
                continue;
            }

            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE attendance.employee_attendance
                SET submission_status = @TargetStatus,
                    officer_remarks = @Remarks,
                    approved_by = @PerformedBy,
                    approved_on = CURRENT_TIMESTAMP,
                    updated_by = @PerformedBy,
                    updated_on = CURRENT_TIMESTAMP
                WHERE attendance_id = @AttendanceId;
                """, new
            {
                AttendanceId = id,
                TargetStatus = targetStatus,
                Remarks = trimmedRemarks,
                PerformedBy = performedByUserId
            }, tx, cancellationToken: cancellationToken));

            await InsertActionLogAsync(
                connection, tx, id, row.Value.EmployeeId, performedByUserId,
                actorId, actorType, actionType,
                row.Value.AttendanceStatus, row.Value.AttendanceStatus,
                row.Value.SubmissionStatus, targetStatus,
                trimmedRemarks, cancellationToken);

            processed++;
            results.Add(new BulkApprovalItemResultDto
            {
                AttendanceId = id,
                Success = true,
                Message = approve ? "Approved successfully." : "Rejected successfully.",
                NewSubmissionStatus = targetStatus
            });
        }

        await tx.CommitAsync(cancellationToken);

        return new BulkApprovalResultDto
        {
            Success = processed > 0,
            Message = processed > 0
                ? $"{processed} record(s) {(approve ? "approved" : "rejected")}{(skipped > 0 ? $", {skipped} skipped" : "")}."
                : (results.FirstOrDefault()?.Message ?? "No eligible records were processed."),
            ProcessedCount = processed,
            SkippedCount = skipped,
            Results = results
        };
    }

    public async Task<IReadOnlyList<AttendanceActionLogDto>> GetApprovalHistoryAsync(
        long attendanceId,
        long? employeeIdScope,
        long? actorId,
        string? actorType,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT
                l.action_id AS "ActionId",
                l.attendance_id AS "AttendanceId",
                l.employee_id AS "EmployeeId",
                l.action_performed_by AS "ActionPerformedBy",
                l.action_type AS "ActionType",
                l.previous_attendance_status AS "PreviousAttendanceStatus",
                l.new_attendance_status AS "NewAttendanceStatus",
                l.previous_submission_status AS "PreviousSubmissionStatus",
                l.new_submission_status AS "NewSubmissionStatus",
                l.remarks AS "Remarks",
                l.action_timestamp AS "ActionTimestamp"
            FROM attendance.attendance_action_log l
            JOIN attendance.employee_attendance ea ON ea.attendance_id = l.attendance_id
            WHERE l.attendance_id = @AttendanceId
              AND (
                  @IsSuperAdmin = TRUE
                  OR (@EmployeeIdScope IS NOT NULL AND ea.employee_id = @EmployeeIdScope)
                  OR (@ActorId IS NOT NULL AND ea.reporting_officer_id = @ActorId AND ea.reporting_officer_type = @ActorType)
              )
            ORDER BY l.action_timestamp DESC, l.action_id DESC;
            """;

        var list = await connection.QueryAsync<AttendanceActionLogDto>(new CommandDefinition(sql, new
        {
            AttendanceId = attendanceId,
            EmployeeIdScope = employeeIdScope,
            ActorId = actorId,
            ActorType = actorType,
            IsSuperAdmin = isSuperAdmin
        }, cancellationToken: cancellationToken));

        return list.ToList().AsReadOnly();
    }

    public async Task<IReadOnlyList<MonthlyAttendanceReportRowDto>> GetMonthlyReportAsync(
        int month,
        int year,
        long? officeId,
        long? employeeId,
        long actorId,
        string actorType,
        bool isAdminOrSuper,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var monthStart = new DateTime(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var holidayCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*)::int FROM master.holiday_master
            WHERE is_active = TRUE AND holiday_date BETWEEN @MonthStart AND @MonthEnd;
            """, new { MonthStart = monthStart, MonthEnd = monthEnd }, cancellationToken: cancellationToken));

        int weeklyOffs = 0;
        for (var dt = monthStart; dt <= monthEnd; dt = dt.AddDays(1))
        {
            if (dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) weeklyOffs++;
        }

        const string sql = """
            SELECT
                em.employee_id AS "EmployeeId",
                COALESCE(NULLIF(em.emp_code, ''), em.contract_no) AS "EmployeeCode",
                em.emp_name AS "EmployeeName",
                COALESCE(dm.designation_name, 'Staff') AS "DesignationName",
                COALESCE(em.office_id, 0) AS "OfficeId",
                COALESCE(om.office_name, 'Office') AS "OfficeName",
                COUNT(ea.attendance_id) FILTER (WHERE ea.attendance_status = 'PRESENT')::int AS "TotalPresent",
                COUNT(ea.attendance_id) FILTER (WHERE ea.attendance_status = 'ABSENT')::int AS "TotalAbsent",
                COUNT(ea.attendance_id) FILTER (WHERE ea.attendance_status = 'HALF_DAY')::int AS "TotalHalfDay",
                COUNT(ea.attendance_id) FILTER (WHERE ea.attendance_status = 'ON_DUTY')::int AS "TotalOnDuty",
                COALESCE((
                    SELECT SUM(el.total_days)::int
                    FROM leave.employee_leave el
                    WHERE el.employee_id = em.employee_id
                      AND UPPER(el.leave_status) = 'APPROVED'
                      AND el.from_date <= @MonthEnd AND el.to_date >= @MonthStart
                ), 0) AS "TotalLeave",
                @HolidayCount AS "TotalHolidays",
                @WeeklyOffs AS "TotalWeeklyOffs",
                COUNT(ea.attendance_id) FILTER (WHERE ea.submission_status = 'PENDING')::int AS "PendingAttendance",
                COUNT(ea.attendance_id) FILTER (WHERE ea.submission_status = 'REJECTED')::int AS "RejectedAttendance",
                COUNT(ea.attendance_id) FILTER (WHERE ea.submission_status = 'APPROVED')::int AS "ApprovedAttendance"
            FROM employee.employee_master em
            LEFT JOIN master.designation_master dm ON dm.designation_id = em.designation_id AND dm.lang_code = 1
            LEFT JOIN master.office_master om ON om.office_id = em.office_id AND om.lang_code = 1
            LEFT JOIN attendance.employee_attendance ea
                ON ea.employee_id = em.employee_id
               AND ea.attendance_date BETWEEN @MonthStart AND @MonthEnd
            WHERE (CAST(@OfficeId AS BIGINT) IS NULL OR em.office_id = CAST(@OfficeId AS BIGINT))
              AND (CAST(@EmployeeId AS BIGINT) IS NULL OR em.employee_id = CAST(@EmployeeId AS BIGINT))
              AND (
                  @IsAdminOrSuper = TRUE
                  OR EXISTS (
                      SELECT 1 FROM workflow.workflow_officer_mapping wom
                      JOIN workflow.workflow_level wl ON wl.workflow_level_id = wom.workflow_level_id AND wl.level_no = 1
                      WHERE wom.employee_id = em.employee_id
                        AND wom.is_active = 1
                        AND wom.approver_user_id = @ActorId
                        AND (CASE WHEN UPPER(COALESCE(wom.approver_type,'G')) IN ('C','CONTRACTUAL') THEN 'CONTRACTUAL' ELSE 'GOVERNMENT' END) = @ActorType
                  )
                  OR (@ActorType = 'GOVERNMENT' AND em.reporting_official_id = @ActorId)
              )
            GROUP BY em.employee_id, em.emp_code, em.contract_no, em.emp_name, dm.designation_name, em.office_id, om.office_name
            ORDER BY em.emp_name ASC;
            """;

        var rows = await connection.QueryAsync<MonthlyAttendanceReportRowDto>(new CommandDefinition(sql, new
        {
            MonthStart = monthStart,
            MonthEnd = monthEnd,
            HolidayCount = holidayCount,
            WeeklyOffs = weeklyOffs,
            OfficeId = officeId,
            EmployeeId = employeeId,
            IsAdminOrSuper = isAdminOrSuper,
            ActorId = actorId,
            ActorType = actorType
        }, cancellationToken: cancellationToken));

        return rows.ToList().AsReadOnly();
    }

    public async Task<IReadOnlyList<OfficeLookupDto>> GetOfficesAsync(long? scopedOfficeId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT office_id AS "OfficeId", office_name AS "OfficeName"
            FROM master.office_master
            WHERE lang_code = 1
              AND (CAST(@ScopedOfficeId AS BIGINT) IS NULL OR office_id = CAST(@ScopedOfficeId AS BIGINT))
            ORDER BY office_name ASC;
            """;

        var list = await connection.QueryAsync<OfficeLookupDto>(
            new CommandDefinition(sql, new { ScopedOfficeId = scopedOfficeId }, cancellationToken: cancellationToken));

        return list.ToList().AsReadOnly();
    }
}
