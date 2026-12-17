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
    public class EmployeePayrollDAL
    {
        private readonly string _connectionString;

        public EmployeePayrollDAL(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("HrmsDatabase")
                ?? throw new InvalidOperationException("Connection string 'HrmsDatabase' is not configured.");
        }

        private const string PayslipBaseSelectSql = """
            SELECT
                s.slip_id AS "SlipId",
                s.batch_id AS "BatchId",
                COALESCE(b.bill_no, '') AS "BillNo",
                b.bill_type AS "BillType",
                b.pay_year AS "PayYear",
                b.pay_month AS "PayMonth",
                b.financial_year AS "FinancialYear",
                b.status AS "BatchStatus",
                COALESCE(om.office_name, 'Department Office') AS "OfficeName",
                COALESCE(acfg.ddo_code, cfg.ddo_code, 'PATDDO001') AS "DdoCode",
                s.employee_id AS "EmployeeId",
                COALESCE(NULLIF(em.contract_no, ''), NULLIF(em.emp_code, ''), 'EMP-' || em.employee_id::text) AS "EmployeeCode",
                em.emp_name AS "EmployeeName",
                COALESCE(dm.designation_name, 'Contractual Staff') AS "DesignationName",
                COALESCE(dept.department_name, 'Department') AS "DepartmentName",
                em.joining_date AS "JoiningDate",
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
                s.payment_date AS "PaymentDate",
                appr.action_at AS "ApprovedOrDisbursedAt"
            FROM payroll.t_payroll_employee_slips s
            JOIN payroll.t_payroll_batches b ON b.batch_id = s.batch_id
            JOIN employee.employee_master em ON em.employee_id = s.employee_id
            LEFT JOIN master.office_master om
                ON om.office_id = COALESCE(s.office_id, em.office_id, 1) AND om.lang_code = 1
            LEFT JOIN LATERAL (
                SELECT acfg.ddo_code
                FROM attendance.office_attendance_config acfg
                WHERE acfg.office_id = COALESCE(s.office_id, em.office_id, 1)
                  AND acfg.is_active = TRUE
                ORDER BY acfg.config_id DESC
                LIMIT 1
            ) acfg ON TRUE
            LEFT JOIN LATERAL (
                SELECT cfg.ddo_code
                FROM payroll.m_office_payroll_config cfg
                WHERE cfg.office_id = COALESCE(s.office_id, em.office_id, 1)
                  AND cfg.is_active = TRUE
                LIMIT 1
            ) cfg ON TRUE
            LEFT JOIN master.designation_master dm
                ON dm.designation_id = COALESCE(s.designation_id, em.designation_id) AND dm.lang_code = 1
            LEFT JOIN master.department_master dept
                ON dept.department_id = em.department_id AND dept.lang_code = 1
            LEFT JOIN LATERAL (
                SELECT l.action_at
                FROM payroll.t_payroll_approval_logs l
                WHERE l.batch_id = b.batch_id
                  AND l.role_name = 'DDO'
                  AND l.action_type IN ('APPROVED', 'DISBURSED')
                ORDER BY l.log_id DESC
                LIMIT 1
            ) appr ON TRUE
            WHERE s.employee_id = @employeeId
              AND b.status IN ('DDO_APPROVED', 'DISBURSED')
            """;

        public async Task<List<EmployeePayslipModel>> GetPayslipsAsync(
            long employeeId,
            int? payYear = null,
            int? payMonth = null)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = PayslipBaseSelectSql + """
                  AND (@payYear IS NULL OR b.pay_year = @payYear)
                  AND (@payMonth IS NULL OR b.pay_month = @payMonth)
                ORDER BY b.pay_year DESC, b.pay_month DESC, b.bill_seq DESC, s.slip_id DESC;
                """;

            var slips = (await con.QueryAsync<EmployeePayslipModel>(sql, new { employeeId, payYear, payMonth })).AsList();
            if (slips.Count == 0)
                return slips;

            foreach (var slip in slips)
            {
                slip.PeriodLabel = new DateTime(slip.PayYear, slip.PayMonth, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
            }

            await AttachComponentsAsync(con, slips);
            return slips;
        }

        public async Task<EmployeePayslipModel?> GetPayslipByIdAsync(long employeeId, long slipId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string sql = PayslipBaseSelectSql + """
                  AND s.slip_id = @slipId
                LIMIT 1;
                """;

            var slip = await con.QueryFirstOrDefaultAsync<EmployeePayslipModel>(sql, new { employeeId, slipId });
            if (slip == null)
                return null;

            slip.PeriodLabel = new DateTime(slip.PayYear, slip.PayMonth, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
            await AttachComponentsAsync(con, [slip]);
            return slip;
        }

        private static async Task AttachComponentsAsync(NpgsqlConnection con, List<EmployeePayslipModel> slips)
        {
            var slipIds = slips.Select(s => s.SlipId).Distinct().ToArray();
            if (slipIds.Length == 0)
                return;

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
                WHERE sc.slip_id = ANY(@slipIds)
                ORDER BY sc.calc_priority, sc.slip_component_id;
                """;

            var comps = (await con.QueryAsync<EmployeePayslipComponentModel>(compSql, new { slipIds })).AsList();
            var grouped = comps.GroupBy(c => c.SlipId).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var slip in slips)
            {
                if (grouped.TryGetValue(slip.SlipId, out var list))
                {
                    slip.Components = list;
                }
            }
        }
    }
}
