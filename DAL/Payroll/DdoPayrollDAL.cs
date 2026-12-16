using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Dapper;
using hrmsAPI.MODEL.Payroll;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace hrmsAPI.DAL.Payroll
{
    public class DdoPayrollDAL
    {
        private readonly string _connectionString;
        private readonly MakerPayrollDAL _makerDal;
        private readonly CheckerPayrollDAL _checkerDal;

        // Short-lived in-memory OTP store for DDO bill sign-off (key: userId:batchId)
        private static readonly ConcurrentDictionary<string, (string Otp, DateTimeOffset ExpiresAt)> _otpStore = new();

        public DdoPayrollDAL(
            IConfiguration configuration,
            MakerPayrollDAL makerDal,
            CheckerPayrollDAL checkerDal)
        {
            _connectionString = configuration.GetConnectionString("HrmsDatabase")
                ?? throw new InvalidOperationException("Connection string 'HrmsDatabase' is not configured.");
            _makerDal = makerDal;
            _checkerDal = checkerDal;
        }

        public async Task<DdoDashboardModel> GetDashboardAsync(long officeId, int payYear, int payMonth)
        {
            var office = await _makerDal.GetOfficeContextAsync(officeId);
            var staff = await _makerDal.GetPeriodStaffReadinessAsync(officeId, payYear, payMonth);
            var attendance = await _makerDal.GetAttendanceAsync(officeId, payYear, payMonth);
            var allBatches = await _makerDal.GetBatchesAsync(officeId, null, null, null);
            var holds = await GetSalaryHoldsAsync(officeId, null);
            var logs = await _checkerDal.GetAuditLogsAsync(officeId, null, null, 25);

            var periodDate = new DateTime(payYear, payMonth, 1);
            int attLocked = attendance.Count(a => a.Status == "LOCKED");
            int attDraft = attendance.Count(a => a.Status == "DRAFT");

            var awaitingBatches = allBatches.Where(b => b.Status == "VERIFIED").ToList();
            var approvedOrDisbursed = allBatches
                .Where(b => b.PayYear == payYear && b.PayMonth == payMonth && (b.Status == "DDO_APPROVED" || b.Status == "DISBURSED"))
                .ToList();

            var activeHolds = holds.Where(h => h.Status == "ACTIVE").ToList();

            using var con = new NpgsqlConnection(_connectionString);
            int bouncedCount = await con.ExecuteScalarAsync<int>("""
                SELECT COUNT(*)::int
                FROM payroll.t_payroll_employee_slips s
                JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                WHERE b.office_id = @officeId
                  AND b.pay_year = @payYear
                  AND b.pay_month = @payMonth
                  AND s.payment_status = 'FAILED';
                """, new { officeId, payYear, payMonth });

            return new DdoDashboardModel
            {
                PayYear = payYear,
                PayMonth = payMonth,
                PeriodLabel = periodDate.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                Office = office,
                TotalOfficeStaff = staff.Count,
                AttendanceInitializedCount = attendance.Count,
                AttendanceLockedCount = attLocked,
                AttendanceDraftCount = attDraft,
                IsAttendanceLocked = staff.Count > 0 && attLocked == staff.Count,
                AwaitingApprovalCount = awaitingBatches.Count,
                AwaitingApprovalNet = awaitingBatches.Sum(b => b.TotalNetPayable),
                ApprovedOrDisbursedCount = approvedOrDisbursed.Count,
                TotalDisbursedNet = approvedOrDisbursed.Sum(b => b.TotalNetPayable),
                ActiveHoldsCount = activeHolds.Count,
                StopProcessCount = activeHolds.Count(h => h.HoldType == "STOP_PROCESS"),
                PaymentHoldCount = activeHolds.Count(h => h.HoldType == "PAYMENT_HOLD"),
                BouncedSlipsCount = bouncedCount,
                Batches = allBatches.Where(b => b.Status != "DRAFT").ToList(),
                Holds = holds,
                RecentLogs = logs
            };
        }

        public Task<List<MakerAttendanceRowModel>> GetAttendanceAsync(long officeId, int payYear, int payMonth) =>
            _makerDal.GetAttendanceAsync(officeId, payYear, payMonth);

        public async Task<int> InitializeAttendanceAsync(long officeId, int payYear, int payMonth)
        {
            var office = await _makerDal.GetOfficeContextAsync(officeId);
            DateTime attFrom;
            DateTime attTo;
            int totalDays;

            if (string.Equals(office.AttendanceCycleType, "CUTOFF_CYCLE", StringComparison.OrdinalIgnoreCase))
            {
                int cutoff = Math.Clamp(office.AttendanceCutoffDay, 15, 28);
                var prevMonthStart = new DateTime(payYear, payMonth, 1).AddMonths(-1);
                attFrom = new DateTime(prevMonthStart.Year, prevMonthStart.Month, Math.Min(cutoff + 1, DateTime.DaysInMonth(prevMonthStart.Year, prevMonthStart.Month)));
                attTo = new DateTime(payYear, payMonth, Math.Min(cutoff, DateTime.DaysInMonth(payYear, payMonth)));
                totalDays = 30;
            }
            else
            {
                attFrom = new DateTime(payYear, payMonth, 1);
                int daysInMonth = DateTime.DaysInMonth(payYear, payMonth);
                attTo = new DateTime(payYear, payMonth, daysInMonth);
                totalDays = daysInMonth;
            }

            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                INSERT INTO payroll.t_monthly_attendance (
                    office_id, employee_id, pay_year, pay_month,
                    attendance_from, attendance_to, total_days, lop_days, prev_month_lop_days, status
                )
                SELECT
                    COALESCE(em.office_id, @officeId),
                    em.employee_id,
                    @payYear,
                    @payMonth,
                    @attFrom,
                    @attTo,
                    @totalDays,
                    0.0,
                    0.0,
                    'DRAFT'
                FROM employee.employee_master em
                WHERE COALESCE(em.office_id, 1) = @officeId
                ON CONFLICT (employee_id, pay_year, pay_month) DO NOTHING;
                """;
            return await con.ExecuteAsync(sql, new
            {
                officeId,
                payYear,
                payMonth,
                attFrom,
                attTo,
                totalDays
            });
        }

        public async Task<bool> UpdateAttendanceLopAsync(
            long officeId, long attendanceId, decimal lopDays, decimal prevMonthLopDays)
        {
            using var con = new NpgsqlConnection(_connectionString);
            int rows = await con.ExecuteAsync("""
                UPDATE payroll.t_monthly_attendance
                SET lop_days = @lopDays,
                    prev_month_lop_days = @prevMonthLopDays
                WHERE attendance_id = @attendanceId
                  AND office_id = @officeId
                  AND status = 'DRAFT'
                  AND @lopDays <= total_days;
                """, new { officeId, attendanceId, lopDays, prevMonthLopDays });
            return rows > 0;
        }

        public async Task<int> LockAttendanceAsync(long officeId, int payYear, int payMonth, string lockedBy)
        {
            using var con = new NpgsqlConnection(_connectionString);
            return await con.ExecuteAsync("""
                UPDATE payroll.t_monthly_attendance
                SET status = 'LOCKED',
                    locked_by = @lockedBy,
                    locked_at = CURRENT_TIMESTAMP
                WHERE office_id = @officeId
                  AND pay_year = @payYear
                  AND pay_month = @payMonth
                  AND status = 'DRAFT';
                """, new { officeId, payYear, payMonth, lockedBy });
        }

        public async Task<List<DdoHoldEmployeeOptionModel>> GetHoldEmployeeOptionsAsync(long officeId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    em.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName"
                FROM employee.employee_master em
                LEFT JOIN master.designation_master dm
                    ON dm.designation_id = em.designation_id AND dm.lang_code = 1
                WHERE COALESCE(em.office_id, 1) = @officeId
                ORDER BY em.employee_id;
                """;
            return (await con.QueryAsync<DdoHoldEmployeeOptionModel>(sql, new { officeId })).AsList();
        }

        public async Task<List<DdoSalaryHoldRowModel>> GetSalaryHoldsAsync(long officeId, string? status)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    h.hold_id AS "HoldId",
                    h.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName",
                    h.hold_type AS "HoldType",
                    h.reason_category AS "ReasonCategory",
                    h.effective_from_ym AS "EffectiveFromYm",
                    h.effective_to_ym AS "EffectiveToYm",
                    h.order_no AS "OrderNo",
                    h.order_date AS "OrderDate",
                    h.remarks AS "Remarks",
                    h.status AS "Status",
                    h.created_by AS "CreatedBy",
                    h.created_at AS "CreatedAt",
                    h.released_by AS "ReleasedBy",
                    h.released_at AS "ReleasedAt",
                    h.release_order_no AS "ReleaseOrderNo",
                    h.release_remarks AS "ReleaseRemarks"
                FROM payroll.t_employee_salary_holds h
                JOIN employee.employee_master em ON em.employee_id = h.employee_id
                LEFT JOIN master.designation_master dm
                    ON dm.designation_id = em.designation_id AND dm.lang_code = 1
                WHERE h.office_id = @officeId
                  AND (@status IS NULL OR h.status = @status)
                ORDER BY CASE WHEN h.status = 'ACTIVE' THEN 0 ELSE 1 END, h.hold_id DESC;
                """;
            return (await con.QueryAsync<DdoSalaryHoldRowModel>(sql, new { officeId, status })).AsList();
        }

        public async Task<long> CreateSalaryHoldAsync(long officeId, CreateDdoSalaryHoldRequest req, string createdBy)
        {
            int fromYm = req.FromYear * 100 + req.FromMonth;
            int? toYm = (req.ToYear.HasValue && req.ToMonth.HasValue)
                ? req.ToYear.Value * 100 + req.ToMonth.Value
                : null;

            using var con = new NpgsqlConnection(_connectionString);
            return await con.ExecuteScalarAsync<long>("""
                INSERT INTO payroll.t_employee_salary_holds (
                    office_id, employee_id, hold_type, reason_category,
                    effective_from_ym, effective_to_ym, order_no, order_date,
                    remarks, status, created_by
                )
                VALUES (
                    @officeId, @employeeId, @holdType, @reasonCategory,
                    @fromYm, @toYm, @orderNo, @orderDate,
                    @remarks, 'ACTIVE', @createdBy
                )
                RETURNING hold_id;
                """, new
            {
                officeId,
                employeeId = req.EmployeeId,
                holdType = req.HoldType.Trim().ToUpperInvariant(),
                reasonCategory = req.ReasonCategory.Trim().ToUpperInvariant(),
                fromYm,
                toYm,
                orderNo = req.OrderNo.Trim(),
                orderDate = (req.OrderDate ?? DateTime.UtcNow.Date).Date,
                remarks = string.IsNullOrWhiteSpace(req.Remarks) ? null : req.Remarks.Trim(),
                createdBy
            });
        }

        public async Task<bool> ReleaseSalaryHoldAsync(
            long officeId, long holdId, ReleaseDdoSalaryHoldRequest req, string releasedBy)
        {
            using var con = new NpgsqlConnection(_connectionString);
            int rows = await con.ExecuteAsync("""
                UPDATE payroll.t_employee_salary_holds
                SET status = 'RELEASED',
                    released_by = @releasedBy,
                    released_at = CURRENT_TIMESTAMP,
                    release_order_no = @releaseOrderNo,
                    release_remarks = @releaseRemarks
                WHERE hold_id = @holdId
                  AND office_id = @officeId
                  AND status = 'ACTIVE';
                """, new
            {
                officeId,
                holdId,
                releasedBy,
                releaseOrderNo = req.ReleaseOrderNo.Trim(),
                releaseRemarks = string.IsNullOrWhiteSpace(req.ReleaseRemarks) ? null : req.ReleaseRemarks.Trim()
            });
            return rows > 0;
        }

        public async Task<List<MakerBatchSummaryModel>> GetBatchesAsync(long officeId, int? payYear, int? payMonth, string? status)
        {
            var batches = await _makerDal.GetBatchesAsync(officeId, payYear, payMonth, status);
            return string.IsNullOrWhiteSpace(status)
                ? batches.Where(b => b.Status != "DRAFT").ToList()
                : batches;
        }

        public async Task<DdoBatchDetailModel?> GetBatchDetailAsync(long officeId, long batchId, string ddoUserId)
        {
            var baseDetail = await _makerDal.GetBatchDetailAsync(officeId, batchId);
            if (baseDetail == null)
                return null;

            bool isVerified = string.Equals(baseDetail.Batch.Status, "VERIFIED", StringComparison.OrdinalIgnoreCase);
            bool differentFromMaker = !string.Equals(baseDetail.Batch.CreatedBy, ddoUserId, StringComparison.OrdinalIgnoreCase);
            var checkerActor = baseDetail.ApprovalLogs
                .FirstOrDefault(l => string.Equals(l.RoleName, "CHECKER", StringComparison.OrdinalIgnoreCase)
                                  && string.Equals(l.ActionType, "VERIFIED", StringComparison.OrdinalIgnoreCase))
                ?.ActionBy;
            bool differentFromChecker = string.IsNullOrWhiteSpace(checkerActor)
                || !string.Equals(checkerActor, ddoUserId, StringComparison.OrdinalIgnoreCase);

            string note = !isVerified
                ? $"Bill status is {baseDetail.Batch.Status}; DDO OTP sign-off applies only to VERIFIED bills."
                : !(differentFromMaker && differentFromChecker)
                    ? $"Separation-of-Duties blocked: DDO ({ddoUserId}) must be distinct from Maker ({baseDetail.Batch.CreatedBy}) and Checker ({checkerActor ?? "—"})."
                    : $"Separation-of-Duties passed (Maker: {baseDetail.Batch.CreatedBy}, Checker: {checkerActor ?? "Verified"}, DDO: {ddoUserId}).";

            return new DdoBatchDetailModel
            {
                Batch = baseDetail.Batch,
                Slips = baseDetail.Slips,
                ApprovalLogs = baseDetail.ApprovalLogs,
                CanApprove = isVerified && differentFromMaker && differentFromChecker,
                SeparationGuardrailNote = note
            };
        }

        public async Task<DdoApproveOtpResponse> RequestApprovalOtpAsync(long officeId, long batchId, string ddoUserId)
        {
            var detail = await GetBatchDetailAsync(officeId, batchId, ddoUserId);
            if (detail == null)
                return new DdoApproveOtpResponse { Success = false, Message = "Payroll batch not found." };
            if (!detail.CanApprove)
                return new DdoApproveOtpResponse { Success = false, Message = detail.SeparationGuardrailNote };

            string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
            _otpStore[$"{ddoUserId.ToUpperInvariant()}:{batchId}"] = (otp, DateTimeOffset.UtcNow.AddMinutes(5));

            return new DdoApproveOtpResponse
            {
                Success = true,
                Message = $"Approval OTP generated for bill {detail.Batch.BillNo}.",
                DevelopmentOtp = otp,
                ExpiresInSeconds = 300
            };
        }

        public async Task<(bool Ok, string Message)> ApproveBatchWithOtpAsync(
            long officeId, long batchId, string ddoUserId, string otp, string? remarks)
        {
            var key = $"{ddoUserId.ToUpperInvariant()}:{batchId}";
            if (!_otpStore.TryGetValue(key, out var entry) || entry.ExpiresAt < DateTimeOffset.UtcNow)
                return (false, "Approval OTP not found or expired. Please request a fresh OTP.");

            if (!string.Equals(entry.Otp, otp.Trim(), StringComparison.Ordinal))
                return (false, "Invalid OTP entered for DDO approval.");

            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            var batch = await con.QueryFirstOrDefaultAsync<(string Status, string CreatedBy)?>(
                """
                SELECT status AS "Status", created_by AS "CreatedBy"
                FROM payroll.t_payroll_batches
                WHERE batch_id = @batchId AND office_id = @officeId
                FOR UPDATE;
                """,
                new { batchId, officeId }, tx);

            if (batch == null)
            {
                await tx.RollbackAsync();
                return (false, "Payroll batch not found.");
            }
            if (!string.Equals(batch.Value.Status, "VERIFIED", StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return (false, $"Only VERIFIED bills can be approved by DDO (current status: {batch.Value.Status}).");
            }
            if (string.Equals(batch.Value.CreatedBy, ddoUserId, StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return (false, "Separation-of-Duties violation: Maker cannot approve their own bill.");
            }

            string? checkerActor = await con.ExecuteScalarAsync<string?>(
                """
                SELECT action_by
                FROM payroll.t_payroll_approval_logs
                WHERE batch_id = @batchId AND role_name = 'CHECKER' AND action_type = 'VERIFIED'
                ORDER BY log_id DESC
                LIMIT 1;
                """,
                new { batchId }, tx);

            if (!string.IsNullOrWhiteSpace(checkerActor) && string.Equals(checkerActor, ddoUserId, StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return (false, "Separation-of-Duties violation: Checker cannot give final DDO approval.");
            }

            await con.ExecuteAsync(
                """
                UPDATE payroll.t_payroll_batches
                SET status = 'DDO_APPROVED'
                WHERE batch_id = @batchId AND office_id = @officeId AND status = 'VERIFIED';
                """,
                new { batchId, officeId }, tx);

            var cleanRemarks = string.IsNullOrWhiteSpace(remarks)
                ? "Approved & locked via DDO OTP sign-off; CFMS/NEFT bank advice unlocked."
                : remarks.Trim();

            await con.ExecuteAsync(
                """
                INSERT INTO payroll.t_payroll_approval_logs (batch_id, action_by, role_name, action_type, remarks)
                VALUES (@batchId, @ddoUserId, 'DDO', 'APPROVED', @remarks);
                """,
                new { batchId, ddoUserId, remarks = cleanRemarks }, tx);

            await tx.CommitAsync();
            _otpStore.TryRemove(key, out _);
            return (true, "Bill approved & locked by DDO. Bank/CFMS advice is now ready for disbursement.");
        }

        public async Task<List<DdoBankAdviceRowModel>> GetBankAdviceAsync(long officeId, long batchId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    s.slip_id AS "SlipId",
                    s.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    s.bank_account_no AS "BankAccountNo",
                    s.ifsc_code AS "IfscCode",
                    s.net_payable AS "NetPayable",
                    s.payment_status AS "PaymentStatus",
                    s.utr_no AS "UtrNo",
                    s.payment_date AS "PaymentDate"
                FROM payroll.t_payroll_employee_slips s
                JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                JOIN employee.employee_master em ON em.employee_id = s.employee_id
                WHERE s.batch_id = @batchId
                  AND b.office_id = @officeId
                  AND b.status IN ('DDO_APPROVED', 'DISBURSED')
                  AND s.is_on_hold = FALSE
                ORDER BY em.employee_id;
                """;
            return (await con.QueryAsync<DdoBankAdviceRowModel>(sql, new { officeId, batchId })).AsList();
        }

        public async Task<(bool Ok, string Message)> ReconcileSlipPaymentAsync(
            long officeId, long slipId, DdoReconcileSlipRequest req, string ddoUserId)
        {
            string status = req.PaymentStatus.Trim().ToUpperInvariant();
            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            var info = await con.QueryFirstOrDefaultAsync<(long BatchId, string BatchStatus, bool IsOnHold)?>(
                """
                SELECT s.batch_id AS "BatchId", b.status AS "BatchStatus", s.is_on_hold AS "IsOnHold"
                FROM payroll.t_payroll_employee_slips s
                JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                WHERE s.slip_id = @slipId AND b.office_id = @officeId
                FOR UPDATE;
                """,
                new { slipId, officeId }, tx);

            if (info == null)
            {
                await tx.RollbackAsync();
                return (false, "Employee slip not found.");
            }
            if (info.Value.BatchStatus is not ("DDO_APPROVED" or "DISBURSED"))
            {
                await tx.RollbackAsync();
                return (false, "UTR reconciliation is allowed only after DDO approval.");
            }
            if (info.Value.IsOnHold)
            {
                await tx.RollbackAsync();
                return (false, "This slip is on hold; release hold and process via Supplementary bill.");
            }

            await con.ExecuteAsync(
                """
                UPDATE payroll.t_payroll_employee_slips
                SET payment_status = @status,
                    utr_no = CASE WHEN @status = 'PAID' THEN @utrNo ELSE NULL END,
                    payment_date = CASE WHEN @status = 'PAID' THEN @paymentDate ELSE NULL END,
                    hold_reason = CASE WHEN @status = 'FAILED' THEN COALESCE(@remarks, 'Bank transfer bounced (eligible for SUP)') ELSE hold_reason END
                WHERE slip_id = @slipId;
                """,
                new
                {
                    slipId,
                    status,
                    utrNo = string.IsNullOrWhiteSpace(req.UtrNo) ? null : req.UtrNo.Trim().ToUpperInvariant(),
                    paymentDate = (req.PaymentDate ?? DateTime.UtcNow.Date).Date,
                    remarks = string.IsNullOrWhiteSpace(req.Remarks) ? null : req.Remarks.Trim()
                }, tx);

            int pendingRemaining = await con.ExecuteScalarAsync<int>(
                """
                SELECT COUNT(*)::int
                FROM payroll.t_payroll_employee_slips
                WHERE batch_id = @batchId AND is_on_hold = FALSE AND payment_status = 'PENDING';
                """,
                new { batchId = info.Value.BatchId }, tx);

            if (pendingRemaining == 0 && info.Value.BatchStatus == "DDO_APPROVED")
            {
                await con.ExecuteAsync(
                    "UPDATE payroll.t_payroll_batches SET status = 'DISBURSED' WHERE batch_id = @batchId;",
                    new { batchId = info.Value.BatchId }, tx);

                await con.ExecuteAsync(
                    """
                    INSERT INTO payroll.t_payroll_approval_logs (batch_id, action_by, role_name, action_type, remarks)
                    VALUES (@batchId, @ddoUserId, 'DDO', 'DISBURSED', 'All non-held slips reconciled with bank UTR / bounce status.');
                    """,
                    new { batchId = info.Value.BatchId, ddoUserId }, tx);
            }

            await tx.CommitAsync();
            return (true, status == "PAID"
                ? $"Slip marked PAID (UTR {req.UtrNo})."
                : "Slip marked FAILED; employee automatically released for Supplementary (SUP) bill.");
        }

        public async Task<List<DdoStatutoryScheduleRowModel>> GetStatutorySchedulesAsync(
            long officeId, int payYear, int payMonth)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    em.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName",
                    SUM(s.gross_earnings) AS "GrossEarnings",
                    COALESCE(SUM(CASE WHEN sc.component_code = 'EPF_EMP' THEN sc.calculated_amount ELSE 0 END), 0) AS "EpfEmp",
                    COALESCE(SUM(CASE WHEN sc.component_code = 'ESIC_EMP' THEN sc.calculated_amount ELSE 0 END), 0) AS "EsicEmp",
                    COALESCE(SUM(CASE WHEN sc.component_code = 'PT' THEN sc.calculated_amount ELSE 0 END), 0) AS "BiharPt",
                    COALESCE(SUM(CASE WHEN sc.component_code = 'TDS' THEN sc.calculated_amount ELSE 0 END), 0) AS "TdsAmount",
                    COALESCE(SUM(CASE WHEN sc.component_type = 'DEDUCTION' AND sc.component_code NOT IN ('EPF_EMP', 'ESIC_EMP', 'PT', 'TDS') THEN sc.calculated_amount ELSE 0 END), 0) AS "OtherDeductions",
                    SUM(s.net_payable) AS "NetPayable"
                FROM payroll.t_payroll_batches b
                JOIN payroll.t_payroll_employee_slips s ON s.batch_id = b.batch_id
                JOIN employee.employee_master em ON em.employee_id = s.employee_id
                LEFT JOIN master.designation_master dm
                    ON dm.designation_id = s.designation_id AND dm.lang_code = 1
                LEFT JOIN payroll.t_payroll_slip_components sc ON sc.slip_id = s.slip_id
                WHERE b.office_id = @officeId
                  AND b.pay_year = @payYear
                  AND b.pay_month = @payMonth
                  AND b.status IN ('DDO_APPROVED', 'DISBURSED')
                  AND s.is_on_hold = FALSE
                GROUP BY em.employee_id, em.contract_no, em.emp_name, dm.designation_name
                ORDER BY em.employee_id;
                """;
            return (await con.QueryAsync<DdoStatutoryScheduleRowModel>(sql, new { officeId, payYear, payMonth })).AsList();
        }
    }
}
