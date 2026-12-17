using System;
using System.Security.Claims;
using System.Threading.Tasks;
using HRMSAPI.BAL.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace hrmsAPI.Controllers.Employee
{
    [Route("api/employee/payroll")]
    [ApiController]
    [Authorize]
    public class EmployeePayrollController : ControllerBase
    {
        private readonly EmployeePayrollBAL _bal;

        public EmployeePayrollController(EmployeePayrollBAL bal)
        {
            _bal = bal;
        }

        private long? ResolveEmployeeId() =>
            long.TryParse(User.FindFirstValue("employeeId"), out var id) && id > 0 ? id : null;

        [HttpGet("payslips")]
        public async Task<IActionResult> GetMyPayslips(
            [FromQuery] int? payYear = null,
            [FromQuery] int? payMonth = null)
        {
            var employeeId = ResolveEmployeeId();
            if (!employeeId.HasValue)
                return Unauthorized(new { success = false, message = "Employee identity claim is missing from the login token." });

            try
            {
                var slips = await _bal.GetPayslipsAsync(employeeId.Value, payYear, payMonth);
                return Ok(new { success = true, message = "Payslips loaded successfully.", data = slips });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet("payslips/{slipId:long}")]
        public async Task<IActionResult> GetMyPayslipById(long slipId)
        {
            var employeeId = ResolveEmployeeId();
            if (!employeeId.HasValue)
                return Unauthorized(new { success = false, message = "Employee identity claim is missing from the login token." });

            try
            {
                var slip = await _bal.GetPayslipByIdAsync(employeeId.Value, slipId);
                if (slip == null)
                    return NotFound(new { success = false, message = "Payslip not found." });

                return Ok(new { success = true, message = "Payslip loaded successfully.", data = slip });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}
