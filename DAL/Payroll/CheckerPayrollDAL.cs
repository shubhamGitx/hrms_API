using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using hrmsAPI.MODEL.Payroll;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace hrmsAPI.DAL.Payroll
{
    public class CheckerPayrollDAL
    {
        private readonly string _connectionString;
        private readonly MakerPayrollDAL _makerDal;

        public CheckerPayrollDAL(IConfiguration configuration, MakerPayrollDAL makerDal)
        {
            _connectionString = configuration.GetConnectionString("HrmsDatabase")
                ?? throw new InvalidOperationException("Connection string 'HrmsDatabase' is not configured.");
            _makerDal = makerDal;
        }

        public async Task<CheckerDashboardModel> GetDashboardAsync(long officeId, int payYear, int payMonth)
        {
            var office = await _makerDal.GetOfficeContextAsync(officeId);
            var staff = await _makerDal.GetPeriodStaffReadinessAsync(officeId, payYear, payMonth);
            var allBatches = await _makerDal.GetBatchesAsync(officeId, null, null, null);
            var varianceRows = await GetVarianceRowsAsync(officeId, payYear, payMonth, null);
            var logs = await GetAuditLogsAsync(officeId, null, null, 25);

            var periodBatches = allBatches
                .Where(b => b.PayYear == payYear && b.PayMonth == payMonth && b.Status != "DRAFT")
                .ToList();

            var pendingBatches = allBatches.Where(b => b.Status == "SUBMITTED").ToList();
            var verifiedBatches = periodBatches.Where(b => b.Status == "VERIFIED").ToList();
            var pendingQueueSlips = varianceRows.Where(v => v.BatchStatus == "SUBMITTED").ToList();

            var periodDate = new DateTime(payYear, payMonth, 1);
            int attLocked = staff.Count(s => s.AttendanceStatus == "LOCKED");

            return new CheckerDashboardModel
            {
                PayYear = payYear,
                PayMonth = payMonth,
                PeriodLabel = periodDate.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                Office = office,
                PendingQueueCount = pendingBatches.Count,
                PendingNetPayable = pendingBatches.Sum(b => b.TotalNetPayable),
                VerifiedCount = verifiedBatches.Count,
                VerifiedNetPayable = verifiedBatches.Sum(b => b.TotalNetPayable),
                ReturnedCount = allBatches.Count(b => b.Status == "RETURNED"),
                DisbursedCount = periodBatches.Count(b => b.Status is "DDO_APPROVED" or "DISBURSED"),
                TotalSlipsInQueue = pendingBatches.Sum(b => b.StaffCount),
                VarianceFlaggedCount = pendingQueueSlips.Count(v => v.VarianceAmount != 0 || v.AdjustmentAmount != 0),
                LopExceptionCount = varianceRows.Count(v => v.LopDays > 0),
                HeldOrExpiringCount = varianceRows.Count(v => v.IsOnHold),
                IsAttendanceLocked = staff.Count > 0 && attLocked == staff.Count,
                AttendanceLockedCount = attLocked,
                TotalOfficeStaff = staff.Count,
                Batches = allBatches.Where(b => b.Status != "DRAFT").ToList(),
                VarianceRows = varianceRows,
                RecentLogs = logs
            };
        }

        public async Task<List<MakerBatchSummaryModel>> GetBatchesAsync(long officeId, int? payYear, int? payMonth, string? status)
        {
            var batches = await _makerDal.GetBatchesAsync(officeId, payYear, payMonth, status);
            // Checker views submitted/verified/returned/approved/disbursed bills (never Maker's unsubmitted DRAFTs)
            return string.IsNullOrWhiteSpace(status)
                ? batches.Where(b => b.Status != "DRAFT").ToList()
                : batches;
        }

        public async Task<CheckerBatchDetailModel?> GetBatchDetailAsync(long officeId, long batchId, string checkerUserId)
        {
            var baseDetail = await _makerDal.GetBatchDetailAsync(officeId, batchId);
            if (baseDetail == null)
                return null;

            var variance = await GetVarianceRowsAsync(officeId, baseDetail.Batch.PayYear, baseDetail.Batch.PayMonth, batchId);
            bool differentOperator = !string.Equals(baseDetail.Batch.CreatedBy, checkerUserId, StringComparison.OrdinalIgnoreCase);
            bool isSubmitted = string.Equals(baseDetail.Batch.Status, "SUBMITTED", StringComparison.OrdinalIgnoreCase);

            string guardrailNote = !isSubmitted
                ? $"Bill status is {baseDetail.Batch.Status}; Checker action applies only to SUBMITTED bills."
                : differentOperator
                    ? $"Separation-of-Duties passed (Maker: {baseDetail.Batch.CreatedBy} ≠ Checker: {checkerUserId})."
                    : $"Separation-of-Duties blocked: batch creator ({baseDetail.Batch.CreatedBy}) cannot verify their own bill.";

            return new CheckerBatchDetailModel
            {
                Batch = baseDetail.Batch,
                Slips = baseDetail.Slips,
                ApprovalLogs = baseDetail.ApprovalLogs,
                VarianceRows = variance,
                CanAct = isSubmitted && differentOperator,
                SeparationGuardrailNote = guardrailNote
            };
        }

        public async Task<List<CheckerVarianceRowModel>> GetVarianceRowsAsync(
            long officeId, int payYear, int payMonth, long? batchId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    curr.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName",
                    curr.batch_id AS "BatchId",
                    COALESCE(b.bill_no, '') AS "BillNo",
                    b.bill_type AS "BillType",
                    b.status AS "BatchStatus",
                    COALESCE(prev_slip.net_payable, 0) AS "PrevMonthNet",
                    curr.net_payable AS "CurrMonthNet",
                    (curr.net_payable - COALESCE(prev_slip.net_payable, 0)) AS "VarianceAmount",
                    curr.lop_days AS "LopDays",
                    curr.paid_days AS "PaidDays",
                    COALESCE(adj_sum.adj_net, 0) AS "AdjustmentAmount",
                    curr.is_on_hold AS "IsOnHold",
                    curr.hold_reason AS "HoldReason",
                    CASE
                        WHEN curr.is_on_hold THEN 'Held / Expiring'
                        WHEN (curr.net_payable - COALESCE(prev_slip.net_payable, 0)) = 0
                             AND curr.lop_days = 0
                             AND COALESCE(adj_sum.adj_net, 0) = 0
                            THEN 'Auto-Cleared (Zero Variance)'
                        ELSE 'Variance / Exception Flagged'
                    END AS "AuditStatus",
                    COALESCE(adj_sum.adj_notes, '') AS "AdjustmentNotes"
                FROM payroll.t_payroll_employee_slips curr
                JOIN payroll.t_payroll_batches b ON b.batch_id = curr.batch_id
                JOIN employee.employee_master em ON em.employee_id = curr.employee_id
                LEFT JOIN master.designation_master dm
                    ON dm.designation_id = curr.designation_id AND dm.lang_code = 1
                LEFT JOIN LATERAL (
                    SELECT prev.net_payable
                    FROM payroll.t_payroll_employee_slips prev
                    JOIN payroll.t_payroll_batches pb ON pb.batch_id = prev.batch_id
                    WHERE prev.employee_id = curr.employee_id
                      AND pb.office_id = b.office_id
                      AND pb.status IN ('DDO_APPROVED', 'DISBURSED')
                      AND (pb.pay_year * 100 + pb.pay_month) < (b.pay_year * 100 + b.pay_month)
                    ORDER BY pb.pay_year DESC, pb.pay_month DESC, pb.batch_id DESC
                    LIMIT 1
                ) prev_slip ON TRUE
                LEFT JOIN LATERAL (
                    SELECT
                        COALESCE(SUM(CASE WHEN UPPER(ct.code) = 'EARNING' THEN a.amount ELSE -a.amount END), 0) AS adj_net,
                        COALESCE(STRING_AGG(pc.code || ' (' || a.order_no || ')', ', '), '') AS adj_notes
                    FROM payroll.t_monthly_adjustments a
                    JOIN payroll.m_pay_components pc ON pc.component_id = a.component_id
                    JOIN payroll.m_component_types ct ON ct.component_type_id = pc.component_type_id
                    WHERE a.batch_id = curr.batch_id
                      AND a.employee_id = curr.employee_id
                ) adj_sum ON TRUE
                WHERE b.office_id = @officeId
                  AND (
                        (@batchId IS NOT NULL AND curr.batch_id = @batchId)
                     OR (@batchId IS NULL AND b.pay_year = @payYear AND b.pay_month = @payMonth AND b.status <> 'DRAFT')
                  )
                ORDER BY b.batch_id DESC, em.employee_id;
                """;

            var rows = (await con.QueryAsync<CheckerVarianceRowModel>(sql, new { officeId, payYear, payMonth, batchId })).AsList();
            foreach (var row in rows)
            {
                row.VarianceSummary = BuildVarianceSummary(row);
            }
            return rows;
        }

        private static string BuildVarianceSummary(CheckerVarianceRowModel row)
        {
            var parts = new List<string>();
            if (row.PrevMonthNet == 0)
                parts.Add("No prior approved baseline");
            if (row.LopDays > 0)
                parts.Add($"LOP {row.LopDays:0.#} day(s)");
            if (row.AdjustmentAmount != 0)
            {
                var sign = row.AdjustmentAmount > 0 ? "+" : "";
                parts.Add($"Adj {sign}₹{row.AdjustmentAmount:N0}" + (string.IsNullOrWhiteSpace(row.AdjustmentNotes) ? "" : $" [{row.AdjustmentNotes}]"));
            }
            if (row.IsOnHold)
                parts.Add(string.IsNullOrWhiteSpace(row.HoldReason) ? "Held for review" : row.HoldReason);
            if (parts.Count == 0)
                parts.Add(row.VarianceAmount == 0 ? "Matches prior approved baseline" : "Salary configuration / attendance delta");
            return string.Join(" · ", parts);
        }

        public async Task<List<CheckerAuditLedgerRowModel>> GetAuditLogsAsync(
            long officeId, int? payYear, int? payMonth, int limit = 100)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    l.log_id AS "LogId",
                    l.batch_id AS "BatchId",
                    COALESCE(b.bill_no, '') AS "BillNo",
                    b.bill_type AS "BillType",
                    b.pay_year AS "PayYear",
                    b.pay_month AS "PayMonth",
                    b.status AS "BatchStatus",
                    l.action_by AS "ActionBy",
                    l.role_name AS "RoleName",
                    l.action_type AS "ActionType",
                    l.remarks AS "Remarks",
                    l.action_at AS "ActionAt"
                FROM payroll.t_payroll_approval_logs l
                JOIN payroll.t_payroll_batches b ON b.batch_id = l.batch_id
                WHERE b.office_id = @officeId
                  AND (@payYear IS NULL OR b.pay_year = @payYear)
                  AND (@payMonth IS NULL OR b.pay_month = @payMonth)
                ORDER BY l.action_at DESC, l.log_id DESC
                LIMIT @limit;
                """;
            return (await con.QueryAsync<CheckerAuditLedgerRowModel>(sql, new { officeId, payYear, payMonth, limit })).AsList();
        }

        public async Task<(bool Ok, string Message)> VerifyBatchAsync(
            long officeId, long batchId, string actionBy, string? remarks)
        {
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
                new { batchId, officeId },
                tx);

            if (batch == null)
            {
                await tx.RollbackAsync();
                return (false, "Payroll batch not found.");
            }
            if (!string.Equals(batch.Value.Status, "SUBMITTED", StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return (false, $"Only SUBMITTED bills can be verified (current status: {batch.Value.Status}).");
            }
            if (string.Equals(batch.Value.CreatedBy, actionBy, StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return (false, "Separation-of-Duties violation: Maker who created the bill cannot verify it.");
            }

            await con.ExecuteAsync(
                """
                UPDATE payroll.t_payroll_batches
                SET status = 'VERIFIED',
                    return_remarks = NULL
                WHERE batch_id = @batchId
                  AND office_id = @officeId
                  AND status = 'SUBMITTED'
                  AND UPPER(created_by) <> UPPER(@actionBy);
                """,
                new { batchId, officeId, actionBy },
                tx);

            var cleanRemarks = string.IsNullOrWhiteSpace(remarks)
                ? "Verified figures, LOP proration, and MoM variance; forwarded to DDO."
                : remarks.Trim();

            await con.ExecuteAsync(
                """
                INSERT INTO payroll.t_payroll_approval_logs (batch_id, action_by, role_name, action_type, remarks)
                VALUES (@batchId, @actionBy, 'CHECKER', 'VERIFIED', @remarks);
                """,
                new { batchId, actionBy, remarks = cleanRemarks },
                tx);

            await tx.CommitAsync();
            return (true, "Bill verified and forwarded to DDO for final approval.");
        }

        public async Task<(bool Ok, string Message)> ReturnBatchAsync(
            long officeId, long batchId, string actionBy, string remarks)
        {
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
                new { batchId, officeId },
                tx);

            if (batch == null)
            {
                await tx.RollbackAsync();
                return (false, "Payroll batch not found.");
            }
            if (!string.Equals(batch.Value.Status, "SUBMITTED", StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return (false, $"Only SUBMITTED bills can be returned to Maker (current status: {batch.Value.Status}).");
            }
            if (string.Equals(batch.Value.CreatedBy, actionBy, StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return (false, "Separation-of-Duties violation: Maker who created the bill cannot act as Checker.");
            }

            var cleanRemarks = remarks.Trim();

            await con.ExecuteAsync(
                """
                UPDATE payroll.t_payroll_batches
                SET status = 'RETURNED',
                    return_remarks = @remarks
                WHERE batch_id = @batchId
                  AND office_id = @officeId
                  AND status = 'SUBMITTED'
                  AND UPPER(created_by) <> UPPER(@actionBy);
                """,
                new { batchId, officeId, actionBy, remarks = cleanRemarks },
                tx);

            await con.ExecuteAsync(
                """
                INSERT INTO payroll.t_payroll_approval_logs (batch_id, action_by, role_name, action_type, remarks)
                VALUES (@batchId, @actionBy, 'CHECKER', 'RETURNED', @remarks);
                """,
                new { batchId, actionBy, remarks = cleanRemarks },
                tx);

            await tx.CommitAsync();
            return (true, "Bill returned to Maker with audit remarks.");
        }
    }
}
