using ClosedXML.Excel;
using HRMSAPI.DAL.Attendance;
using HRMSAPI.MODEL.Attendance;
using HRMSAPI.MODEL.Common;

namespace HRMSAPI.BAL.Attendance;

public sealed class SelfAttendanceService(ISelfAttendanceRepository repository) : ISelfAttendanceService
{
    public async Task<ApiResponse<AttendancePolicyDto>> GetPolicyAsync(long? officeId, CancellationToken cancellationToken = default)
    {
        var policy = await repository.GetEffectivePolicyAsync(officeId, cancellationToken);
        return ApiResponse.Ok(policy);
    }

    public async Task<ApiResponse<AttendancePolicyDto>> UpdatePolicyAsync(
        UpdateAttendancePolicyRequest request,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.AllowedStatuses))
        {
            return ApiResponse.Fail<AttendancePolicyDto>("At least one allowed attendance status must be configured.");
        }

        var updated = await repository.UpdatePolicyAsync(request, updatedBy, cancellationToken);
        return ApiResponse.Ok(updated, "Attendance policy updated successfully.");
    }

    public async Task<ApiResponse<EligibleDatesResponseDto>> GetEligibleDatesAsync(
        long employeeId,
        int? month,
        int? year,
        CancellationToken cancellationToken = default)
    {
        var result = await repository.GetEligibleDatesAsync(employeeId, month, year, cancellationToken);
        return ApiResponse.Ok(result);
    }

    public Task<ApiResponse<BulkSubmitAttendanceResultDto>> SubmitSingleAsync(
        long employeeId,
        string performedByUserId,
        SubmitAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        var bulkReq = new BulkSubmitAttendanceRequest
        {
            AttendanceDates = [request.AttendanceDate],
            AttendanceStatus = request.AttendanceStatus,
            EmployeeRemarks = request.EmployeeRemarks
        };
        return SubmitBulkAsync(employeeId, performedByUserId, bulkReq, cancellationToken);
    }

    public async Task<ApiResponse<BulkSubmitAttendanceResultDto>> SubmitBulkAsync(
        long employeeId,
        string performedByUserId,
        BulkSubmitAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.AttendanceDates is null || request.AttendanceDates.Count == 0)
        {
            return ApiResponse.Fail<BulkSubmitAttendanceResultDto>("At least one attendance date is required.");
        }

        var result = await repository.SubmitAttendanceAsync(
            employeeId,
            performedByUserId,
            request.AttendanceDates,
            request.AttendanceStatus,
            request.EmployeeRemarks,
            cancellationToken);

        return result.Success
            ? ApiResponse.Ok(result, result.Message)
            : ApiResponse.Fail(result.Message, result);
    }

    public async Task<ApiResponse<IReadOnlyList<AttendanceRecordDto>>> GetMyAttendanceAsync(
        long employeeId,
        int? month,
        int? year,
        DateTime? fromDate,
        DateTime? toDate,
        string? attendanceStatus,
        string? submissionStatus,
        CancellationToken cancellationToken = default)
    {
        var list = await repository.GetMyAttendanceAsync(
            employeeId, month, year, fromDate, toDate, attendanceStatus, submissionStatus, cancellationToken);
        return ApiResponse.Ok(list);
    }

    public async Task<ApiResponse<MyAttendanceSummaryDto>> GetMySummaryAsync(
        long employeeId,
        int? month,
        int? year,
        string? attendanceStatus,
        CancellationToken cancellationToken = default)
    {
        var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
        int targetMonth = month is >= 1 and <= 12 ? month.Value : istNow.Month;
        int targetYear = year is >= 2000 and <= 2100 ? year.Value : istNow.Year;

        var summary = await repository.GetMySummaryAsync(employeeId, targetMonth, targetYear, attendanceStatus, cancellationToken);
        return ApiResponse.Ok(summary);
    }

    public async Task<ApiResponse<OfficerDashboardDto>> GetOfficerDashboardAsync(
        long actorId,
        string actorType,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var data = await repository.GetOfficerDashboardAsync(actorId, actorType, isSuperAdmin, cancellationToken);
        return ApiResponse.Ok(data);
    }

    public async Task<ApiResponse<IReadOnlyList<AttendanceRecordDto>>> GetPendingApprovalsAsync(
        long actorId,
        string actorType,
        bool isSuperAdmin,
        long? employeeId,
        DateTime? attendanceDate,
        int? month,
        int? year,
        string? attendanceStatus,
        CancellationToken cancellationToken = default)
    {
        var list = await repository.GetPendingApprovalsAsync(
            actorId, actorType, isSuperAdmin, employeeId, attendanceDate, month, year, attendanceStatus, cancellationToken);
        return ApiResponse.Ok(list);
    }

    public async Task<ApiResponse<IReadOnlyList<AttendanceRecordDto>>> GetEmployeeAttendanceAsync(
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
        var list = await repository.GetEmployeeAttendanceForOfficerAsync(
            actorId, actorType, isSuperAdmin, employeeId, attendanceDate, month, year, attendanceStatus, submissionStatus, cancellationToken);
        return ApiResponse.Ok(list);
    }

    public async Task<ApiResponse<IReadOnlyList<MappedEmployeeFilterDto>>> GetMappedEmployeesAsync(
        long actorId,
        string actorType,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var list = await repository.GetMappedEmployeesForOfficerAsync(actorId, actorType, isSuperAdmin, cancellationToken);
        return ApiResponse.Ok(list);
    }

    public async Task<ApiResponse<BulkApprovalItemResultDto>> ApproveSingleAsync(
        long attendanceId,
        long actorId,
        string actorType,
        bool isSuperAdmin,
        string performedByUserId,
        string? remarks,
        CancellationToken cancellationToken = default)
    {
        var res = await repository.ProcessSingleDecisionAsync(
            attendanceId, actorId, actorType, isSuperAdmin, performedByUserId, true, remarks, cancellationToken);
        return res.Success ? ApiResponse.Ok(res, res.Message) : ApiResponse.Fail(res.Message, res);
    }

    public async Task<ApiResponse<BulkApprovalItemResultDto>> RejectSingleAsync(
        long attendanceId,
        long actorId,
        string actorType,
        bool isSuperAdmin,
        string performedByUserId,
        string? remarks,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(remarks))
        {
            return ApiResponse.Fail<BulkApprovalItemResultDto>("Rejection remarks are mandatory.");
        }

        var res = await repository.ProcessSingleDecisionAsync(
            attendanceId, actorId, actorType, isSuperAdmin, performedByUserId, false, remarks, cancellationToken);
        return res.Success ? ApiResponse.Ok(res, res.Message) : ApiResponse.Fail(res.Message, res);
    }

    public async Task<ApiResponse<BulkApprovalResultDto>> BulkApproveAsync(
        List<long> attendanceIds,
        long actorId,
        string actorType,
        bool isSuperAdmin,
        string performedByUserId,
        string? remarks,
        CancellationToken cancellationToken = default)
    {
        if (attendanceIds is null || attendanceIds.Count == 0)
        {
            return ApiResponse.Fail<BulkApprovalResultDto>("At least one attendance record must be selected.");
        }

        var res = await repository.ProcessBulkDecisionAsync(
            attendanceIds, actorId, actorType, isSuperAdmin, performedByUserId, true, remarks, cancellationToken);
        return res.Success ? ApiResponse.Ok(res, res.Message) : ApiResponse.Fail(res.Message, res);
    }

    public async Task<ApiResponse<BulkApprovalResultDto>> BulkRejectAsync(
        List<long> attendanceIds,
        long actorId,
        string actorType,
        bool isSuperAdmin,
        string performedByUserId,
        string? remarks,
        CancellationToken cancellationToken = default)
    {
        if (attendanceIds is null || attendanceIds.Count == 0)
        {
            return ApiResponse.Fail<BulkApprovalResultDto>("At least one attendance record must be selected.");
        }

        if (string.IsNullOrWhiteSpace(remarks))
        {
            return ApiResponse.Fail<BulkApprovalResultDto>("Rejection remarks are mandatory for bulk rejection.");
        }

        var res = await repository.ProcessBulkDecisionAsync(
            attendanceIds, actorId, actorType, isSuperAdmin, performedByUserId, false, remarks, cancellationToken);
        return res.Success ? ApiResponse.Ok(res, res.Message) : ApiResponse.Fail(res.Message, res);
    }

    public async Task<ApiResponse<IReadOnlyList<AttendanceActionLogDto>>> GetApprovalHistoryAsync(
        long attendanceId,
        long? employeeIdScope,
        long? actorId,
        string? actorType,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var logs = await repository.GetApprovalHistoryAsync(
            attendanceId, employeeIdScope, actorId, actorType, isSuperAdmin, cancellationToken);
        return ApiResponse.Ok(logs);
    }

    public async Task<ApiResponse<IReadOnlyList<MonthlyAttendanceReportRowDto>>> GetMonthlyReportAsync(
        int month,
        int year,
        long? officeId,
        long? employeeId,
        long actorId,
        string actorType,
        bool isAdminOrSuper,
        CancellationToken cancellationToken = default)
    {
        var rows = await repository.GetMonthlyReportAsync(
            month, year, officeId, employeeId, actorId, actorType, isAdminOrSuper, cancellationToken);
        return ApiResponse.Ok(rows);
    }

    public async Task<byte[]> ExportMonthlyReportExcelAsync(
        int month,
        int year,
        long? officeId,
        long? employeeId,
        long actorId,
        string actorType,
        bool isAdminOrSuper,
        CancellationToken cancellationToken = default)
    {
        var rows = await repository.GetMonthlyReportAsync(
            month, year, officeId, employeeId, actorId, actorType, isAdminOrSuper, cancellationToken);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add($"Attendance_{year}_{month:D2}");

        string[] headers =
        [
            "Employee Code", "Employee Name", "Designation", "Office",
            "Present", "Absent", "Half Day", "On Duty", "Leave",
            "Holidays", "Weekly Offs", "Pending", "Rejected", "Approved"
        ];

        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0f4c81");
            cell.Style.Font.FontColor = XLColor.White;
        }

        int r = 2;
        foreach (var item in rows)
        {
            ws.Cell(r, 1).Value = item.EmployeeCode;
            ws.Cell(r, 2).Value = item.EmployeeName;
            ws.Cell(r, 3).Value = item.DesignationName;
            ws.Cell(r, 4).Value = item.OfficeName;
            ws.Cell(r, 5).Value = item.TotalPresent;
            ws.Cell(r, 6).Value = item.TotalAbsent;
            ws.Cell(r, 7).Value = item.TotalHalfDay;
            ws.Cell(r, 8).Value = item.TotalOnDuty;
            ws.Cell(r, 9).Value = item.TotalLeave;
            ws.Cell(r, 10).Value = item.TotalHolidays;
            ws.Cell(r, 11).Value = item.TotalWeeklyOffs;
            ws.Cell(r, 12).Value = item.PendingAttendance;
            ws.Cell(r, 13).Value = item.RejectedAttendance;
            ws.Cell(r, 14).Value = item.ApprovedAttendance;
            r++;
        }

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<ApiResponse<IReadOnlyList<OfficeLookupDto>>> GetOfficesAsync(
        long? scopedOfficeId,
        CancellationToken cancellationToken = default)
    {
        var list = await repository.GetOfficesAsync(scopedOfficeId, cancellationToken);
        return ApiResponse.Ok(list);
    }
}
