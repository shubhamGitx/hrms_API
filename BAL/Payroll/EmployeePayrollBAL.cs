using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using hrmsAPI.DAL.Payroll;
using hrmsAPI.MODEL.Payroll;

namespace HRMSAPI.BAL.Payroll
{
    public class EmployeePayrollBAL
    {
        private readonly EmployeePayrollDAL _dal;

        public EmployeePayrollBAL(EmployeePayrollDAL dal)
        {
            _dal = dal;
        }

        public Task<List<EmployeePayslipModel>> GetPayslipsAsync(long employeeId, int? payYear, int? payMonth)
        {
            if (employeeId <= 0)
                throw new ArgumentException("Valid employee identity is required.");

            if (payYear.HasValue && (payYear.Value < 2020 || payYear.Value > 2100))
                throw new ArgumentException("Pay year must be between 2020 and 2100.");

            if (payMonth.HasValue && (payMonth.Value < 1 || payMonth.Value > 12))
                throw new ArgumentException("Pay month must be between 1 and 12.");

            return _dal.GetPayslipsAsync(employeeId, payYear, payMonth);
        }

        public Task<EmployeePayslipModel?> GetPayslipByIdAsync(long employeeId, long slipId)
        {
            if (employeeId <= 0)
                throw new ArgumentException("Valid employee identity is required.");

            if (slipId <= 0)
                throw new ArgumentException("Invalid payslip ID.");

            return _dal.GetPayslipByIdAsync(employeeId, slipId);
        }
    }
}
