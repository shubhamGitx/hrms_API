using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using hrmsAPI.MODEL.Payroll;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace hrmsAPI.DAL.Payroll
{
    public class MakerPayrollDAL
    {
        private readonly string _connectionString;

        public MakerPayrollDAL(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("HrmsDatabase")
                ?? throw new InvalidOperationException("Connection string 'HrmsDatabase' is not configured.");
        }

        public async Task<MakerOfficeContextModel> GetOfficeContextAsync(long officeId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    om.office_id AS "OfficeId",
                    om.office_name AS "OfficeName",
                    COALESCE(acfg.ddo_code, cfg.ddo_code, 'PATDDO001') AS "DdoCode",
                    COALESCE(acfg.attendance_cycle_type, cfg.attendance_cycle_type, 'CUTOFF_CYCLE') AS "AttendanceCycleType",
                    COALESCE(acfg.attendance_cutoff_day, cfg.attendance_cutoff_day, 20) AS "AttendanceCutoffDay",
                    COALESCE(acfg.payroll_run_day, cfg.payroll_run_day, 25) AS "PayrollRunDay"
                FROM master.office_master om
                LEFT JOIN attendance.office_attendance_config acfg
                    ON acfg.office_id = om.office_id AND acfg.is_active = TRUE
                LEFT JOIN payroll.m_office_payroll_config cfg
                    ON cfg.office_id = om.office_id AND cfg.is_active = TRUE
                WHERE om.office_id = @officeId AND om.lang_code = 1
                LIMIT 1;
                """;
            return await con.QueryFirstOrDefaultAsync<MakerOfficeContextModel>(sql, new { officeId })
                ?? new MakerOfficeContextModel
                {
                    OfficeId = officeId,
                    OfficeName = "Department Office",
                    DdoCode = "PATDDO001",
                    AttendanceCycleType = "CUTOFF_CYCLE",
                    AttendanceCutoffDay = 20,
                    PayrollRunDay = 25
                };
        }

        public async Task<List<MakerEligibleEmployeeModel>> GetPeriodStaffReadinessAsync(long officeId, int payYear, int payMonth)
        {
            var monthEnd = new DateTime(payYear, payMonth, DateTime.DaysInMonth(payYear, payMonth));
            var monthStart = new DateTime(payYear, payMonth, 1);
            int targetYm = payYear * 100 + payMonth;

            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    em.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName",
                    COALESCE(sh.salary_header_id, 0) AS "SalaryHeaderId",
                    COALESCE(sh.gross_earnings, 0) AS "ConfiguredGross",
                    COALESCE(sh.total_deductions, 0) AS "ConfiguredDeductions",
                    COALESCE(sh.net_payable, 0) AS "ConfiguredNet",
                    COALESCE(att.total_days, 0) AS "TotalDays",
                    COALESCE(att.lop_days, 0) AS "LopDays",
                    COALESCE(att.paid_days, 0) AS "PaidDays",
                    COALESCE(att.status, 'NOT_INITIALIZED') AS "AttendanceStatus",
                    (
                        sh.salary_header_id IS NOT NULL
                        AND att.status = 'LOCKED'
                        AND COALESCE(shold.hold_type, '') <> 'STOP_PROCESS'
                    ) AS "IsEligible",
                    (
                        (ecd.contract_end_date IS NOT NULL AND ecd.contract_end_date BETWEEN @monthStart AND @monthEnd)
                        OR COALESCE(shold.hold_type, '') = 'PAYMENT_HOLD'
                    ) AS "IsOnHold",
                    CASE
                        WHEN shold.hold_type = 'STOP_PROCESS'
                            THEN 'Salary Stopped by DDO (' || shold.order_no || ')'
                        WHEN sh.salary_header_id IS NULL AND latest_sh.status_code IS NOT NULL
                            THEN 'Excluded: ' || INITCAP(latest_sh.status_code) || ' Salary'
                        WHEN sh.salary_header_id IS NULL
                            THEN 'Excluded: Salary Not Configured'
                        WHEN att.attendance_id IS NULL
                            THEN 'Attendance Not Initialized by DDO'
                        WHEN att.status <> 'LOCKED'
                            THEN 'Attendance Still in Draft'
                        WHEN shold.hold_type = 'PAYMENT_HOLD'
                            THEN 'Payment Hold Active (' || shold.order_no || ')'
                        WHEN EXISTS (
                            SELECT 1
                            FROM payroll.t_payroll_employee_slips s
                            JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                            WHERE s.employee_id = em.employee_id
                              AND b.pay_year = @payYear
                              AND b.pay_month = @payMonth
                              AND s.is_on_hold = FALSE
                              AND s.payment_status IN ('PENDING', 'PAID')
                        )
                            THEN 'Already Included in Active/Paid Bill'
                        ELSE 'Ready for Payroll Bill'
                    END AS "EligibilityNote",
                    EXISTS (
                        SELECT 1
                        FROM payroll.t_monthly_adjustments adj
                        WHERE adj.employee_id = em.employee_id
                          AND adj.pay_year = @payYear
                          AND adj.pay_month = @payMonth
                          AND adj.batch_id IS NULL
                    ) AS "HasPendingAdjustment"
                FROM employee.employee_master em
                LEFT JOIN master.designation_master dm
                    ON dm.designation_id = em.designation_id AND dm.lang_code = 1
                LEFT JOIN LATERAL (
                    SELECT cd.contract_end_date
                    FROM employee.employee_contract_details cd
                    WHERE cd.employee_id = em.employee_id
                    ORDER BY cd.contract_start_date DESC, cd.contract_id DESC
                    LIMIT 1
                ) ecd ON TRUE
                LEFT JOIN LATERAL (
                    SELECT h.*, ss.code AS status_code
                    FROM payroll.t_employee_salary_headers h
                    JOIN payroll.m_salary_status ss ON ss.salary_status_id = h.salary_status_id
                    WHERE h.employee_id = em.employee_id
                    ORDER BY h.effective_from DESC, h.salary_header_id DESC
                    LIMIT 1
                ) latest_sh ON TRUE
                LEFT JOIN LATERAL (
                    SELECT h.*
                    FROM payroll.t_employee_salary_headers h
                    JOIN payroll.m_salary_status ss ON ss.salary_status_id = h.salary_status_id
                    WHERE h.employee_id = em.employee_id
                      AND UPPER(ss.code) = 'LOCKED'
                      AND h.effective_from <= @monthEnd
                      AND (h.effective_to IS NULL OR h.effective_to >= @monthStart)
                    ORDER BY h.effective_from DESC, h.salary_header_id DESC
                    LIMIT 1
                ) sh ON TRUE
                LEFT JOIN LATERAL (
                    SELECT hld.hold_type, hld.order_no, hld.reason_category
                    FROM payroll.t_employee_salary_holds hld
                    WHERE hld.employee_id = em.employee_id
                      AND hld.office_id = @officeId
                      AND hld.status = 'ACTIVE'
                      AND hld.effective_from_ym <= @targetYm
                      AND (hld.effective_to_ym IS NULL OR hld.effective_to_ym >= @targetYm)
                    ORDER BY CASE WHEN hld.hold_type = 'STOP_PROCESS' THEN 0 ELSE 1 END, hld.hold_id DESC
                    LIMIT 1
                ) shold ON TRUE
                LEFT JOIN payroll.t_monthly_attendance att
                    ON att.employee_id = em.employee_id
                   AND att.pay_year = @payYear
                   AND att.pay_month = @payMonth
                WHERE COALESCE(em.office_id, 1) = @officeId
                ORDER BY em.employee_id;
                """;

            return (await con.QueryAsync<MakerEligibleEmployeeModel>(sql, new
            {
                officeId,
                payYear,
                payMonth,
                targetYm,
                monthStart,
                monthEnd
            })).AsList();
        }

        public async Task<MakerDashboardModel> GetDashboardAsync(long officeId, int payYear, int payMonth)
        {
            var office = await GetOfficeContextAsync(officeId);
            var staff = await GetPeriodStaffReadinessAsync(officeId, payYear, payMonth);
            var adjustments = await GetAdjustmentsAsync(officeId, payYear, payMonth);
            var batches = await GetBatchesAsync(officeId, null, null, null);

            var periodDate = new DateTime(payYear, payMonth, 1);
            var periodLabel = periodDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);

            int attLocked = staff.Count(s => s.AttendanceStatus == "LOCKED");
            int activeLockedSalaries = staff.Count(s => s.SalaryHeaderId > 0);
            int eligibleCount = staff.Count(s => s.IsEligible && s.EligibilityNote == "Ready for Payroll Bill");
            int excludedDraftCount = staff.Count(s => s.SalaryHeaderId == 0);

            int arrears = adjustments.Count(a => a.BatchId == null && a.ComponentType == "EARNING");
            int recoveries = adjustments.Count(a => a.BatchId == null && a.ComponentType == "DEDUCTION");
            int pendingAdjustments = adjustments.Count(a => a.BatchId == null);

            using var con = new NpgsqlConnection(_connectionString);
            int bouncedOrHeld = await con.ExecuteScalarAsync<int>("""
                SELECT COUNT(*)::int
                FROM payroll.t_payroll_employee_slips s
                JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                WHERE b.office_id = @officeId
                  AND b.pay_year = @payYear
                  AND b.pay_month = @payMonth
                  AND (s.payment_status = 'FAILED' OR s.is_on_hold = TRUE);
                """, new { officeId, payYear, payMonth });

            var returnedBatch = batches.FirstOrDefault(b => b.Status == "RETURNED");

            return new MakerDashboardModel
            {
                PayYear = payYear,
                PayMonth = payMonth,
                PeriodLabel = periodLabel,
                Office = office,
                TotalOfficeStaff = staff.Count,
                AttendanceLockedCount = attLocked,
                IsAttendanceLocked = staff.Count > 0 && attLocked == staff.Count,
                EligibleCount = eligibleCount,
                ActiveLockedSalaryCount = activeLockedSalaries,
                ExcludedDraftCount = excludedDraftCount,
                AdjustmentCount = pendingAdjustments,
                ArrearAdjustmentCount = arrears,
                RecoveryAdjustmentCount = recoveries,
                DraftBillCount = batches.Count(b => b.Status == "DRAFT"),
                ReturnedBillCount = batches.Count(b => b.Status == "RETURNED"),
                BouncedOrHeldCount = bouncedOrHeld,
                ReturnedNoticeBatch = returnedBatch,
                Batches = batches,
                Employees = staff
            };
        }

        public async Task<List<MakerAttendanceRowModel>> GetAttendanceAsync(long officeId, int payYear, int payMonth)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    att.attendance_id AS "AttendanceId",
                    att.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName",
                    att.attendance_from AS "AttendanceFrom",
                    att.attendance_to AS "AttendanceTo",
                    att.total_days AS "TotalDays",
                    att.lop_days AS "LopDays",
                    att.prev_month_lop_days AS "PrevMonthLopDays",
                    att.paid_days AS "PaidDays",
                    att.status AS "Status",
                    att.locked_by AS "LockedBy",
                    att.locked_at AS "LockedAt"
                FROM payroll.t_monthly_attendance att
                JOIN employee.employee_master em ON em.employee_id = att.employee_id
                LEFT JOIN master.designation_master dm
                    ON dm.designation_id = em.designation_id AND dm.lang_code = 1
                WHERE att.office_id = @officeId
                  AND att.pay_year = @payYear
                  AND att.pay_month = @payMonth
                ORDER BY em.employee_id;
                """;
            return (await con.QueryAsync<MakerAttendanceRowModel>(sql, new { officeId, payYear, payMonth })).AsList();
        }

        public async Task<List<MakerAdjustmentComponentModel>> GetAdjustmentComponentsAsync()
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    pc.component_id AS "ComponentId",
                    pc.code AS "Code",
                    pc.name AS "Name",
                    UPPER(ct.code) AS "ComponentType"
                FROM payroll.m_pay_components pc
                JOIN payroll.m_component_types ct ON ct.component_type_id = pc.component_type_id
                WHERE pc.is_active = TRUE
                  AND pc.is_matrix_linked = FALSE
                  AND UPPER(ct.code) IN ('EARNING', 'DEDUCTION')
                ORDER BY pc.calc_priority, pc.code;
                """;
            return (await con.QueryAsync<MakerAdjustmentComponentModel>(sql)).AsList();
        }

        public async Task<List<MakerAdjustmentRowModel>> GetAdjustmentsAsync(long officeId, int payYear, int payMonth)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    adj.adjustment_id AS "AdjustmentId",
                    adj.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    adj.component_id AS "ComponentId",
                    pc.code AS "ComponentCode",
                    pc.name AS "ComponentName",
                    UPPER(ct.code) AS "ComponentType",
                    adj.amount AS "Amount",
                    adj.order_no AS "OrderNo",
                    adj.remarks AS "Remarks",
                    adj.batch_id AS "BatchId",
                    adj.created_by AS "CreatedBy",
                    adj.created_at AS "CreatedAt"
                FROM payroll.t_monthly_adjustments adj
                JOIN employee.employee_master em ON em.employee_id = adj.employee_id
                JOIN payroll.m_pay_components pc ON pc.component_id = adj.component_id
                JOIN payroll.m_component_types ct ON ct.component_type_id = pc.component_type_id
                WHERE adj.office_id = @officeId
                  AND adj.pay_year = @payYear
                  AND adj.pay_month = @payMonth
                ORDER BY adj.adjustment_id DESC;
                """;
            return (await con.QueryAsync<MakerAdjustmentRowModel>(sql, new { officeId, payYear, payMonth })).AsList();
        }

        public async Task<long> CreateAdjustmentAsync(long officeId, CreateMakerAdjustmentModel model, string createdBy)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                INSERT INTO payroll.t_monthly_adjustments (
                    office_id, employee_id, pay_year, pay_month,
                    component_id, amount, order_no, remarks, created_by
                )
                VALUES (
                    @officeId, @employeeId, @payYear, @payMonth,
                    @componentId, @amount, @orderNo, @remarks, @createdBy
                )
                RETURNING adjustment_id;
                """;
            return await con.ExecuteScalarAsync<long>(sql, new
            {
                officeId,
                employeeId = model.EmployeeId,
                payYear = model.PayYear,
                payMonth = model.PayMonth,
                componentId = model.ComponentId,
                amount = Math.Round(model.Amount, 2, MidpointRounding.AwayFromZero),
                orderNo = model.OrderNo.Trim(),
                remarks = string.IsNullOrWhiteSpace(model.Remarks) ? null : model.Remarks.Trim(),
                createdBy
            });
        }

        public async Task<int> DeleteAdjustmentAsync(long officeId, long adjustmentId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            return await con.ExecuteAsync("""
                DELETE FROM payroll.t_monthly_adjustments
                WHERE adjustment_id = @adjustmentId
                  AND office_id = @officeId
                  AND batch_id IS NULL;
                """, new { adjustmentId, officeId });
        }

        public async Task<List<MakerBatchSummaryModel>> GetBatchesAsync(long officeId, int? payYear, int? payMonth, string? status)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = """
                SELECT
                    b.batch_id AS "BatchId",
                    b.pay_year AS "PayYear",
                    b.pay_month AS "PayMonth",
                    b.financial_year AS "FinancialYear",
                    b.bill_type AS "BillType",
                    b.bill_seq AS "BillSeq",
                    COALESCE(b.bill_no, '') AS "BillNo",
                    b.staff_count AS "StaffCount",
                    b.total_gross AS "TotalGross",
                    b.total_deductions AS "TotalDeductions",
                    b.total_net_payable AS "TotalNetPayable",
                    b.status AS "Status",
                    b.return_remarks AS "ReturnRemarks",
                    b.created_by AS "CreatedBy",
                    b.created_at AS "CreatedAt",
                    b.submitted_at AS "SubmittedAt"
                FROM payroll.t_payroll_batches b
                WHERE b.office_id = @officeId
                  AND (@payYear IS NULL OR b.pay_year = @payYear)
                  AND (@payMonth IS NULL OR b.pay_month = @payMonth)
                  AND (@status IS NULL OR b.status = @status)
                ORDER BY b.pay_year DESC, b.pay_month DESC, b.batch_id DESC;
                """;
            return (await con.QueryAsync<MakerBatchSummaryModel>(sql, new { officeId, payYear, payMonth, status })).AsList();
        }

        public async Task<MakerBatchDetailModel?> GetBatchDetailAsync(long officeId, long batchId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string batchSql = """
                SELECT
                    b.batch_id AS "BatchId",
                    b.pay_year AS "PayYear",
                    b.pay_month AS "PayMonth",
                    b.financial_year AS "FinancialYear",
                    b.bill_type AS "BillType",
                    b.bill_seq AS "BillSeq",
                    COALESCE(b.bill_no, '') AS "BillNo",
                    b.staff_count AS "StaffCount",
                    b.total_gross AS "TotalGross",
                    b.total_deductions AS "TotalDeductions",
                    b.total_net_payable AS "TotalNetPayable",
                    b.status AS "Status",
                    b.return_remarks AS "ReturnRemarks",
                    b.created_by AS "CreatedBy",
                    b.created_at AS "CreatedAt",
                    b.submitted_at AS "SubmittedAt"
                FROM payroll.t_payroll_batches b
                WHERE b.batch_id = @batchId AND b.office_id = @officeId;
                """;
            var batch = await con.QueryFirstOrDefaultAsync<MakerBatchSummaryModel>(batchSql, new { batchId, officeId });
            if (batch == null) return null;

            const string slipsSql = """
                SELECT
                    s.slip_id AS "SlipId",
                    s.batch_id AS "BatchId",
                    s.employee_id AS "EmployeeId",
                    em.contract_no AS "EmployeeCode",
                    em.emp_name AS "EmployeeName",
                    COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName",
                    s.bank_account_no AS "BankAccountNo",
                    s.ifsc_code AS "IfscCode",
                    s.total_days AS "TotalDays",
                    s.lop_days AS "LopDays",
                    s.paid_days AS "PaidDays",
                    s.gross_earnings AS "GrossEarnings",
                    s.total_deductions AS "TotalDeductions",
                    s.net_payable AS "NetPayable",
                    s.is_on_hold AS "IsOnHold",
                    s.hold_reason AS "HoldReason",
                    s.payment_status AS "PaymentStatus",
                    s.utr_no AS "UtrNo",
                    s.payment_date AS "PaymentDate"
                FROM payroll.t_payroll_employee_slips s
                JOIN employee.employee_master em ON em.employee_id = s.employee_id
                LEFT JOIN master.designation_master dm
                    ON dm.designation_id = s.designation_id AND dm.lang_code = 1
                WHERE s.batch_id = @batchId
                ORDER BY em.employee_id;
                """;
            var slips = (await con.QueryAsync<MakerSlipModel>(slipsSql, new { batchId })).AsList();

            const string compSql = """
                SELECT
                    sc.slip_component_id AS "SlipComponentId",
                    sc.slip_id AS "SlipId",
                    sc.component_id AS "ComponentId",
                    sc.component_code AS "ComponentCode",
                    sc.component_name AS "ComponentName",
                    sc.component_type AS "ComponentType",
                    sc.calc_priority AS "CalcPriority",
                    sc.configured_amount AS "ConfiguredAmount",
                    sc.calculated_amount AS "CalculatedAmount",
                    sc.proration_note AS "ProrationNote"
                FROM payroll.t_payroll_slip_components sc
                JOIN payroll.t_payroll_employee_slips s ON s.slip_id = sc.slip_id
                WHERE s.batch_id = @batchId
                ORDER BY sc.calc_priority, sc.slip_component_id;
                """;
            var comps = (await con.QueryAsync<MakerSlipComponentModel>(compSql, new { batchId })).AsList();
            var compsBySlip = comps.GroupBy(c => c.SlipId).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var slip in slips)
            {
                if (compsBySlip.TryGetValue(slip.SlipId, out var list))
                    slip.Components = list;
            }

            const string logsSql = """
                SELECT
                    log_id AS "LogId",
                    batch_id AS "BatchId",
                    action_by AS "ActionBy",
                    role_name AS "RoleName",
                    action_type AS "ActionType",
                    remarks AS "Remarks",
                    action_at AS "ActionAt"
                FROM payroll.t_payroll_approval_logs
                WHERE batch_id = @batchId
                ORDER BY action_at DESC, log_id DESC;
                """;
            var logs = (await con.QueryAsync<MakerApprovalLogModel>(logsSql, new { batchId })).AsList();

            return new MakerBatchDetailModel
            {
                Batch = batch,
                Slips = slips,
                ApprovalLogs = logs
            };
        }

        public async Task<(long BatchId, string BillNo, int StaffCount)> GenerateDraftBillAsync(
            long officeId, int payYear, int payMonth, string billType, string createdBy)
        {
            var office = await GetOfficeContextAsync(officeId);
            var monthStart = new DateTime(payYear, payMonth, 1);
            var monthEnd = new DateTime(payYear, payMonth, DateTime.DaysInMonth(payYear, payMonth));
            var fyStart = payMonth >= 4 ? payYear : payYear - 1;
            var financialYear = $"{fyStart}-{(fyStart + 1) % 100:00}";
            var prefix = billType == "REGULAR" ? "REG" : billType == "SUPPLEMENTARY" ? "SUP" : "ARR";
            int targetYm = payYear * 100 + payMonth;

            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                int nextSeq = await con.ExecuteScalarAsync<int>("""
                    SELECT COALESCE(MAX(bill_seq), 0) + 1
                    FROM payroll.t_payroll_batches
                    WHERE office_id = @officeId
                      AND pay_year = @payYear
                      AND pay_month = @payMonth
                      AND bill_type = @billType;
                    """, new { officeId, payYear, payMonth, billType }, tx);

                var billNo = $"{office.DdoCode}/{payYear}-{payMonth:00}/{prefix}-{nextSeq:00}";

                // Load candidate employees with LOCKED attendance and LOCKED salary header
                var candidates = (await con.QueryAsync<CandidateEmployeeRow>("""
                    SELECT
                        em.employee_id AS "EmployeeId",
                        em.designation_id AS "DesignationId",
                        sh.salary_header_id AS "SalaryHeaderId",
                        bd.account_number AS "BankAccountNo",
                        bd.ifsc_code AS "IfscCode",
                        att.total_days AS "TotalDays",
                        (att.lop_days + att.prev_month_lop_days) AS "LopDays",
                        att.paid_days AS "PaidDays",
                        (ecd.contract_end_date IS NOT NULL AND ecd.contract_end_date BETWEEN @monthStart AND @monthEnd) AS "IsExpiringThisMonth",
                        COALESCE(shold.hold_type = 'PAYMENT_HOLD', FALSE) AS "HasPaymentHold",
                        CASE
                            WHEN shold.hold_type = 'PAYMENT_HOLD'
                                THEN 'DDO Payment Hold (' || shold.reason_category || ' — Order ' || shold.order_no || ')'
                            ELSE NULL
                        END AS "PaymentHoldReason"
                    FROM employee.employee_master em
                    JOIN payroll.t_monthly_attendance att
                        ON att.employee_id = em.employee_id
                       AND att.pay_year = @payYear
                       AND att.pay_month = @payMonth
                       AND att.status = 'LOCKED'
                    JOIN LATERAL (
                        SELECT h.salary_header_id
                        FROM payroll.t_employee_salary_headers h
                        JOIN payroll.m_salary_status ss ON ss.salary_status_id = h.salary_status_id
                        WHERE h.employee_id = em.employee_id
                          AND UPPER(ss.code) = 'LOCKED'
                          AND h.effective_from <= @monthEnd
                          AND (h.effective_to IS NULL OR h.effective_to >= @monthStart)
                        ORDER BY h.effective_from DESC, h.salary_header_id DESC
                        LIMIT 1
                    ) sh ON TRUE
                    LEFT JOIN LATERAL (
                        SELECT b.account_number, b.ifsc_code
                        FROM employee.employee_bank_details b
                        WHERE b.employee_id = em.employee_id
                        ORDER BY b.bank_id DESC
                        LIMIT 1
                    ) bd ON TRUE
                    LEFT JOIN LATERAL (
                        SELECT cd.contract_end_date
                        FROM employee.employee_contract_details cd
                        WHERE cd.employee_id = em.employee_id
                        ORDER BY cd.contract_start_date DESC, cd.contract_id DESC
                        LIMIT 1
                    ) ecd ON TRUE
                    LEFT JOIN LATERAL (
                        SELECT hld.hold_type, hld.reason_category, hld.order_no
                        FROM payroll.t_employee_salary_holds hld
                        WHERE hld.employee_id = em.employee_id
                          AND hld.office_id = @officeId
                          AND hld.status = 'ACTIVE'
                          AND hld.effective_from_ym <= @targetYm
                          AND (hld.effective_to_ym IS NULL OR hld.effective_to_ym >= @targetYm)
                        ORDER BY CASE WHEN hld.hold_type = 'STOP_PROCESS' THEN 0 ELSE 1 END, hld.hold_id DESC
                        LIMIT 1
                    ) shold ON TRUE
                    WHERE COALESCE(em.office_id, 1) = @officeId
                      AND COALESCE(shold.hold_type, '') <> 'STOP_PROCESS'
                    ORDER BY em.employee_id;
                    """, new { officeId, payYear, payMonth, targetYm, monthStart, monthEnd }, tx)).AsList();

                // Filter eligibility per bill type (double-payment guardrail)
                var eligibleCandidates = new List<CandidateEmployeeRow>();
                foreach (var c in candidates)
                {
                    if (billType == "REGULAR")
                    {
                        bool alreadyPaidOrPending = await con.ExecuteScalarAsync<bool>("""
                            SELECT EXISTS (
                                SELECT 1
                                FROM payroll.t_payroll_employee_slips s
                                JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                                WHERE s.employee_id = @employeeId
                                  AND b.pay_year = @payYear
                                  AND b.pay_month = @payMonth
                                  AND s.is_on_hold = FALSE
                                  AND s.payment_status IN ('PENDING', 'PAID')
                            );
                            """, new { employeeId = c.EmployeeId, payYear, payMonth }, tx);
                        if (!alreadyPaidOrPending)
                            eligibleCandidates.Add(c);
                    }
                    else if (billType == "SUPPLEMENTARY")
                    {
                        bool hasFailedOrHeld = await con.ExecuteScalarAsync<bool>("""
                            SELECT EXISTS (
                                SELECT 1
                                FROM payroll.t_payroll_employee_slips s
                                JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                                WHERE s.employee_id = @employeeId
                                  AND b.pay_year = @payYear
                                  AND b.pay_month = @payMonth
                                  AND (s.payment_status = 'FAILED' OR s.is_on_hold = TRUE)
                            );
                            """, new { employeeId = c.EmployeeId, payYear, payMonth }, tx);
                        bool neverBilled = !await con.ExecuteScalarAsync<bool>("""
                            SELECT EXISTS (
                                SELECT 1
                                FROM payroll.t_payroll_employee_slips s
                                JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
                                WHERE s.employee_id = @employeeId
                                  AND b.pay_year = @payYear
                                  AND b.pay_month = @payMonth
                            );
                            """, new { employeeId = c.EmployeeId, payYear, payMonth }, tx);
                        if (hasFailedOrHeld || neverBilled)
                            eligibleCandidates.Add(c);
                    }
                    else if (billType == "ARREAR")
                    {
                        bool hasPendingAdjustment = await con.ExecuteScalarAsync<bool>("""
                            SELECT EXISTS (
                                SELECT 1
                                FROM payroll.t_monthly_adjustments
                                WHERE employee_id = @employeeId
                                  AND pay_year = @payYear
                                  AND pay_month = @payMonth
                                  AND batch_id IS NULL
                            );
                            """, new { employeeId = c.EmployeeId, payYear, payMonth }, tx);
                        if (hasPendingAdjustment)
                            eligibleCandidates.Add(c);
                    }
                }

                if (eligibleCandidates.Count == 0)
                {
                    throw new InvalidOperationException(billType switch
                    {
                        "REGULAR" => "No eligible employees found (check locked attendance, locked salaries, or existing bills).",
                        "SUPPLEMENTARY" => "No held, failed, or unbilled employees require a Supplementary bill for this period.",
                        _ => "No unbilled monthly adjustments found for an Arrear bill."
                    });
                }

                long batchId = await con.ExecuteScalarAsync<long>("""
                    INSERT INTO payroll.t_payroll_batches (
                        office_id, pay_year, pay_month, financial_year, bill_type, bill_seq, bill_no,
                        status, created_by
                    )
                    VALUES (
                        @officeId, @payYear, @payMonth, @financialYear, @billType, @nextSeq, @billNo,
                        'DRAFT', @createdBy
                    )
                    RETURNING batch_id;
                    """, new { officeId, payYear, payMonth, financialYear, billType, nextSeq, billNo, createdBy }, tx);

                var (staffCount, totalGross, totalDeductions, totalNet) =
                    await PopulateBatchSlipsAsync(con, tx, batchId, officeId, payYear, payMonth, billType, eligibleCandidates);

                await con.ExecuteAsync("""
                    UPDATE payroll.t_payroll_batches
                    SET staff_count = @staffCount,
                        total_gross = @totalGross,
                        total_deductions = @totalDeductions,
                        total_net_payable = @totalNet
                    WHERE batch_id = @batchId;
                    """, new { batchId, staffCount, totalGross, totalDeductions, totalNet }, tx);

                await con.ExecuteAsync("""
                    INSERT INTO payroll.t_payroll_approval_logs (batch_id, action_by, role_name, action_type, remarks)
                    VALUES (@batchId, @createdBy, 'MAKER', 'CREATED', @remarks);
                    """, new
                {
                    batchId,
                    createdBy,
                    remarks = $"Generated {billType} draft bill ({staffCount} staff) with locked attendance."
                }, tx);

                await tx.CommitAsync();
                return (batchId, billNo, staffCount);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<(int StaffCount, decimal TotalGross, decimal TotalDeductions, decimal TotalNet)> PopulateBatchSlipsAsync(
            NpgsqlConnection con,
            NpgsqlTransaction tx,
            long batchId,
            long officeId,
            int payYear,
            int payMonth,
            string billType,
            List<CandidateEmployeeRow> employees)
        {
            decimal batchGross = 0;
            decimal batchDed = 0;
            decimal batchNet = 0;

            foreach (var emp in employees)
            {
                bool onHold = (billType == "REGULAR" && emp.IsExpiringThisMonth) || emp.HasPaymentHold;
                string? holdReason = emp.HasPaymentHold
                    ? emp.PaymentHoldReason
                    : (onHold ? "Expiring contract hold (payable via SUP)" : null);

                var salaryLines = (await con.QueryAsync<SalaryLineRow>("""
                    SELECT
                        sc.component_id AS "ComponentId",
                        pc.code AS "ComponentCode",
                        pc.name AS "ComponentName",
                        UPPER(ct.code) AS "ComponentType",
                        sc.priority AS "CalcPriority",
                        sc.monthly_amount AS "ConfiguredAmount",
                        pc.is_lop AS "IsLop"
                    FROM payroll.t_employee_salary_components sc
                    JOIN payroll.m_pay_components pc ON pc.component_id = sc.component_id
                    JOIN payroll.m_component_types ct ON ct.component_type_id = pc.component_type_id
                    WHERE sc.salary_header_id = @salaryHeaderId
                    ORDER BY sc.priority, sc.component_id;
                    """, new { salaryHeaderId = emp.SalaryHeaderId }, tx)).AsList();

                var adjustments = (await con.QueryAsync<AdjustmentLineRow>("""
                    SELECT
                        adj.adjustment_id AS "AdjustmentId",
                        adj.component_id AS "ComponentId",
                        pc.code AS "ComponentCode",
                        pc.name AS "ComponentName",
                        UPPER(ct.code) AS "ComponentType",
                        pc.calc_priority AS "CalcPriority",
                        adj.amount AS "Amount",
                        adj.order_no AS "OrderNo"
                    FROM payroll.t_monthly_adjustments adj
                    JOIN payroll.m_pay_components pc ON pc.component_id = adj.component_id
                    JOIN payroll.m_component_types ct ON ct.component_type_id = pc.component_type_id
                    WHERE adj.employee_id = @employeeId
                      AND adj.office_id = @officeId
                      AND adj.pay_year = @payYear
                      AND adj.pay_month = @payMonth
                      AND adj.batch_id IS NULL
                    ORDER BY adj.adjustment_id;
                    """, new { employeeId = emp.EmployeeId, officeId, payYear, payMonth }, tx)).AsList();

                decimal slipGross = 0;
                decimal slipDed = 0;
                var computedLines = new List<ComputedSlipComponent>();

                if (billType != "ARREAR")
                {
                    foreach (var line in salaryLines)
                    {
                        decimal calculated;
                        string note;
                        if (emp.PaidDays <= 0)
                        {
                            calculated = 0;
                            note = "Zero paid days (net pay floor ₹0)";
                        }
                        else if (line.IsLop && emp.TotalDays > 0 && emp.PaidDays < emp.TotalDays)
                        {
                            calculated = Math.Round(line.ConfiguredAmount * emp.PaidDays / emp.TotalDays, 0, MidpointRounding.AwayFromZero);
                            note = $"{line.ConfiguredAmount:0.##} × {emp.PaidDays:0.#} / {emp.TotalDays}";
                        }
                        else
                        {
                            calculated = Math.Round(line.ConfiguredAmount, 0, MidpointRounding.AwayFromZero);
                            note = line.IsLop ? $"Full {emp.PaidDays:0.#} / {emp.TotalDays} days" : "Flat monthly (No LOP)";
                        }

                        if (line.ComponentType == "EARNING") slipGross += calculated;
                        else if (line.ComponentType == "DEDUCTION") slipDed += calculated;

                        computedLines.Add(new ComputedSlipComponent(
                            line.ComponentId, line.ComponentCode, line.ComponentName,
                            line.ComponentType, line.CalcPriority, line.ConfiguredAmount, calculated, note));
                    }
                }

                foreach (var adj in adjustments)
                {
                    decimal amount = Math.Round(adj.Amount, 0, MidpointRounding.AwayFromZero);
                    if (adj.ComponentType == "EARNING") slipGross += amount;
                    else if (adj.ComponentType == "DEDUCTION") slipDed += amount;

                    computedLines.Add(new ComputedSlipComponent(
                        adj.ComponentId, adj.ComponentCode, adj.ComponentName,
                        adj.ComponentType, adj.CalcPriority, adj.Amount, amount, $"Adjustment ({adj.OrderNo})"));
                }

                decimal netPayable = Math.Max(0, slipGross - slipDed);

                long slipId = await con.ExecuteScalarAsync<long>("""
                    INSERT INTO payroll.t_payroll_employee_slips (
                        batch_id, employee_id, office_id, designation_id, salary_header_id,
                        bank_account_no, ifsc_code, total_days, lop_days, paid_days,
                        gross_earnings, total_deductions, net_payable, is_on_hold, hold_reason, payment_status
                    )
                    VALUES (
                        @batchId, @employeeId, @officeId, @designationId, @salaryHeaderId,
                        @bankAccountNo, @ifscCode, @totalDays, @lopDays, @paidDays,
                        @grossEarnings, @totalDeductions, @netPayable, @isOnHold, @holdReason, 'PENDING'
                    )
                    RETURNING slip_id;
                    """, new
                {
                    batchId,
                    employeeId = emp.EmployeeId,
                    officeId,
                    designationId = emp.DesignationId,
                    salaryHeaderId = emp.SalaryHeaderId,
                    bankAccountNo = emp.BankAccountNo,
                    ifscCode = emp.IfscCode,
                    totalDays = emp.TotalDays,
                    lopDays = emp.LopDays,
                    paidDays = emp.PaidDays,
                    grossEarnings = slipGross,
                    totalDeductions = slipDed,
                    netPayable,
                    isOnHold = onHold,
                    holdReason
                }, tx);

                foreach (var cl in computedLines)
                {
                    await con.ExecuteAsync("""
                        INSERT INTO payroll.t_payroll_slip_components (
                            slip_id, component_id, component_code, component_name, component_type,
                            calc_priority, configured_amount, calculated_amount, proration_note
                        )
                        VALUES (
                            @slipId, @componentId, @componentCode, @componentName, @componentType,
                            @calcPriority, @configuredAmount, @calculatedAmount, @prorationNote
                        );
                        """, new
                    {
                        slipId,
                        componentId = cl.ComponentId,
                        componentCode = cl.ComponentCode,
                        componentName = cl.ComponentName,
                        componentType = cl.ComponentType,
                        calcPriority = cl.CalcPriority,
                        configuredAmount = cl.ConfiguredAmount,
                        calculatedAmount = cl.CalculatedAmount,
                        prorationNote = cl.ProrationNote
                    }, tx);
                }

                if (adjustments.Count > 0)
                {
                    await con.ExecuteAsync("""
                        UPDATE payroll.t_monthly_adjustments
                        SET batch_id = @batchId
                        WHERE adjustment_id = ANY(@ids);
                        """, new { batchId, ids = adjustments.Select(a => a.AdjustmentId).ToArray() }, tx);
                }

                batchGross += slipGross;
                batchDed += slipDed;
                batchNet += netPayable;
            }

            return (employees.Count, batchGross, batchDed, batchNet);
        }

        public async Task<bool> RecalculateBatchAsync(long officeId, long batchId, string actionBy)
        {
            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                var batch = await con.QueryFirstOrDefaultAsync<MakerBatchSummaryModel>("""
                    SELECT batch_id AS "BatchId", pay_year AS "PayYear", pay_month AS "PayMonth",
                           bill_type AS "BillType", status AS "Status"
                    FROM payroll.t_payroll_batches
                    WHERE batch_id = @batchId AND office_id = @officeId FOR UPDATE;
                    """, new { batchId, officeId }, tx);

                if (batch == null || batch.Status is not ("DRAFT" or "RETURNED"))
                    return false;

                var existingEmpIds = (await con.QueryAsync<long>("""
                    SELECT employee_id FROM payroll.t_payroll_employee_slips WHERE batch_id = @batchId;
                    """, new { batchId }, tx)).ToHashSet();

                await con.ExecuteAsync("""
                    UPDATE payroll.t_monthly_adjustments SET batch_id = NULL WHERE batch_id = @batchId;
                    """, new { batchId }, tx);

                await con.ExecuteAsync("""
                    DELETE FROM payroll.t_payroll_employee_slips WHERE batch_id = @batchId;
                    """, new { batchId }, tx);

                var monthStart = new DateTime(batch.PayYear, batch.PayMonth, 1);
                var monthEnd = new DateTime(batch.PayYear, batch.PayMonth, DateTime.DaysInMonth(batch.PayYear, batch.PayMonth));

                var employees = (await con.QueryAsync<CandidateEmployeeRow>("""
                    SELECT
                        em.employee_id AS "EmployeeId",
                        em.designation_id AS "DesignationId",
                        sh.salary_header_id AS "SalaryHeaderId",
                        bd.account_number AS "BankAccountNo",
                        bd.ifsc_code AS "IfscCode",
                        att.total_days AS "TotalDays",
                        (att.lop_days + att.prev_month_lop_days) AS "LopDays",
                        att.paid_days AS "PaidDays",
                        (ecd.contract_end_date IS NOT NULL AND ecd.contract_end_date BETWEEN @monthStart AND @monthEnd) AS "IsExpiringThisMonth"
                    FROM employee.employee_master em
                    JOIN payroll.t_monthly_attendance att
                        ON att.employee_id = em.employee_id
                       AND att.pay_year = @payYear
                       AND att.pay_month = @payMonth
                       AND att.status = 'LOCKED'
                    JOIN LATERAL (
                        SELECT h.salary_header_id
                        FROM payroll.t_employee_salary_headers h
                        JOIN payroll.m_salary_status ss ON ss.salary_status_id = h.salary_status_id
                        WHERE h.employee_id = em.employee_id
                          AND UPPER(ss.code) = 'LOCKED'
                          AND h.effective_from <= @monthEnd
                          AND (h.effective_to IS NULL OR h.effective_to >= @monthStart)
                        ORDER BY h.effective_from DESC, h.salary_header_id DESC
                        LIMIT 1
                    ) sh ON TRUE
                    LEFT JOIN LATERAL (
                        SELECT b.account_number, b.ifsc_code
                        FROM employee.employee_bank_details b
                        WHERE b.employee_id = em.employee_id
                        ORDER BY b.bank_id DESC
                        LIMIT 1
                    ) bd ON TRUE
                    LEFT JOIN LATERAL (
                        SELECT cd.contract_end_date
                        FROM employee.employee_contract_details cd
                        WHERE cd.employee_id = em.employee_id
                        ORDER BY cd.contract_start_date DESC, cd.contract_id DESC
                        LIMIT 1
                    ) ecd ON TRUE
                    WHERE COALESCE(em.office_id, 1) = @officeId
                      AND em.employee_id = ANY(@empIds)
                    ORDER BY em.employee_id;
                    """, new
                {
                    officeId,
                    payYear = batch.PayYear,
                    payMonth = batch.PayMonth,
                    monthStart,
                    monthEnd,
                    empIds = existingEmpIds.ToArray()
                }, tx)).AsList();

                var (staffCount, totalGross, totalDeductions, totalNet) =
                    await PopulateBatchSlipsAsync(con, tx, batchId, officeId, batch.PayYear, batch.PayMonth, batch.BillType, employees);

                await con.ExecuteAsync("""
                    UPDATE payroll.t_payroll_batches
                    SET staff_count = @staffCount,
                        total_gross = @totalGross,
                        total_deductions = @totalDeductions,
                        total_net_payable = @totalNet
                    WHERE batch_id = @batchId;
                    """, new { batchId, staffCount, totalGross, totalDeductions, totalNet }, tx);

                await con.ExecuteAsync("""
                    INSERT INTO payroll.t_payroll_approval_logs (batch_id, action_by, role_name, action_type, remarks)
                    VALUES (@batchId, @actionBy, 'MAKER', 'RECALCULATED', 'Recalculated draft bill from latest locked salary and adjustments.');
                    """, new { batchId, actionBy }, tx);

                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> SubmitBatchToCheckerAsync(long officeId, long batchId, string actionBy, string? remarks)
        {
            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                int updated = await con.ExecuteAsync("""
                    UPDATE payroll.t_payroll_batches
                    SET status = 'SUBMITTED',
                        return_remarks = NULL,
                        submitted_at = CURRENT_TIMESTAMP
                    WHERE batch_id = @batchId
                      AND office_id = @officeId
                      AND status IN ('DRAFT', 'RETURNED');
                    """, new { batchId, officeId }, tx);

                if (updated == 0)
                {
                    await tx.RollbackAsync();
                    return false;
                }

                await con.ExecuteAsync("""
                    INSERT INTO payroll.t_payroll_approval_logs (batch_id, action_by, role_name, action_type, remarks)
                    VALUES (@batchId, @actionBy, 'MAKER', 'SUBMITTED', @remarks);
                    """, new
                {
                    batchId,
                    actionBy,
                    remarks = string.IsNullOrWhiteSpace(remarks) ? "Draft bill verified with locked attendance and submitted to Checker." : remarks.Trim()
                }, tx);

                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> DeleteDraftBatchAsync(long officeId, long batchId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                await con.ExecuteAsync("""
                    UPDATE payroll.t_monthly_adjustments SET batch_id = NULL WHERE batch_id = @batchId;
                    """, new { batchId }, tx);

                int deleted = await con.ExecuteAsync("""
                    DELETE FROM payroll.t_payroll_batches
                    WHERE batch_id = @batchId
                      AND office_id = @officeId
                      AND status = 'DRAFT';
                    """, new { batchId, officeId }, tx);

                if (deleted == 0)
                {
                    await tx.RollbackAsync();
                    return false;
                }

                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public sealed class CandidateEmployeeRow
        {
            public long EmployeeId { get; set; }
            public long? DesignationId { get; set; }
            public long SalaryHeaderId { get; set; }
            public string? BankAccountNo { get; set; }
            public string? IfscCode { get; set; }
            public int TotalDays { get; set; }
            public decimal LopDays { get; set; }
            public decimal PaidDays { get; set; }
            public bool IsExpiringThisMonth { get; set; }
            public bool HasPaymentHold { get; set; }
            public string? PaymentHoldReason { get; set; }
        }

        private sealed class SalaryLineRow
        {
            public long ComponentId { get; set; }
            public string ComponentCode { get; set; } = string.Empty;
            public string ComponentName { get; set; } = string.Empty;
            public string ComponentType { get; set; } = string.Empty;
            public int CalcPriority { get; set; }
            public decimal ConfiguredAmount { get; set; }
            public bool IsLop { get; set; }
        }

        private sealed class AdjustmentLineRow
        {
            public long AdjustmentId { get; set; }
            public long ComponentId { get; set; }
            public string ComponentCode { get; set; } = string.Empty;
            public string ComponentName { get; set; } = string.Empty;
            public string ComponentType { get; set; } = string.Empty;
            public int CalcPriority { get; set; }
            public decimal Amount { get; set; }
            public string OrderNo { get; set; } = string.Empty;
        }

        private sealed record ComputedSlipComponent(
            long ComponentId,
            string ComponentCode,
            string ComponentName,
            string ComponentType,
            int CalcPriority,
            decimal ConfiguredAmount,
            decimal CalculatedAmount,
            string ProrationNote);
    }
}
