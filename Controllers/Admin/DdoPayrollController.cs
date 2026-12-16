using System;
using System.Security.Claims;
using System.Threading.Tasks;
using HRMSAPI.BAL.Payroll;
using hrmsAPI.MODEL.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace hrmsAPI.Controllers.Admin
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class DdoPayrollController : ControllerBase
    {
        private readonly DdoPayrollBAL _bal;

        public DdoPayrollController(DdoPayrollBAL bal)
        {
            _bal = bal;
        }

        private long ResolveOfficeId() =>
            long.TryParse(User.FindFirstValue("officeId"), out var id) && id > 0 ? id : 1;

        private string ResolveUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "DDO01";

        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null)
        {
            try
            {
                var now = DateTime.Now;
                var result = await _bal.GetDashboardAsync(ResolveOfficeId(), payYear ?? now.Year, payMonth ?? now.Month);
                return Ok(new { success = true, message = "DDO dashboard loaded.", data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet("attendance")]
        public async Task<IActionResult> GetAttendance([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null)
        {
            try
            {
                var now = DateTime.Now;
                var result = await _bal.GetAttendanceAsync(ResolveOfficeId(), payYear ?? now.Year, payMonth ?? now.Month);
                return Ok(new { success = true, data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("attendance/initialize")]
        public async Task<IActionResult> InitializeAttendance([FromBody] InitializeDdoAttendanceRequest req)
        {
            try
            {
                var result = await _bal.InitializeAttendanceAsync(ResolveOfficeId(), req);
                return result.Success ? Ok(result) : BadRequest(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPut("attendance/{attendanceId:long}")]
        public async Task<IActionResult> UpdateAttendanceLop(long attendanceId, [FromBody] UpdateDdoAttendanceLopRequest req)
        {
            var result = await _bal.UpdateAttendanceLopAsync(ResolveOfficeId(), attendanceId, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("attendance/lock")]
        public async Task<IActionResult> LockAttendance([FromBody] InitializeDdoAttendanceRequest req)
        {
            try
            {
                var result = await _bal.LockAttendanceAsync(ResolveOfficeId(), req, ResolveUserId());
                return result.Success ? Ok(result) : BadRequest(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet("hold-employees")]
        public async Task<IActionResult> GetHoldEmployeeOptions()
        {
            var result = await _bal.GetHoldEmployeeOptionsAsync(ResolveOfficeId());
            return Ok(new { success = true, data = result });
        }

        [HttpGet("holds")]
        public async Task<IActionResult> GetSalaryHolds([FromQuery] string? status = null)
        {
            var result = await _bal.GetSalaryHoldsAsync(ResolveOfficeId(), status);
            return Ok(new { success = true, data = result });
        }

        [HttpPost("holds")]
        public async Task<IActionResult> CreateSalaryHold([FromBody] CreateDdoSalaryHoldRequest req)
        {
            try
            {
                var result = await _bal.CreateSalaryHoldAsync(ResolveOfficeId(), req, ResolveUserId());
                return result.Success ? Ok(result) : BadRequest(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("holds/{holdId:long}/release")]
        public async Task<IActionResult> ReleaseSalaryHold(long holdId, [FromBody] ReleaseDdoSalaryHoldRequest req)
        {
            var result = await _bal.ReleaseSalaryHoldAsync(ResolveOfficeId(), holdId, req, ResolveUserId());
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpGet("batches")]
        public async Task<IActionResult> GetBatches([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null, [FromQuery] string? status = null)
        {
            var result = await _bal.GetBatchesAsync(ResolveOfficeId(), payYear, payMonth, status);
            return Ok(new { success = true, data = result });
        }

        [HttpGet("batches/{batchId:long}")]
        public async Task<IActionResult> GetBatchDetail(long batchId)
        {
            try
            {
                var result = await _bal.GetBatchDetailAsync(ResolveOfficeId(), batchId, ResolveUserId());
                if (result == null)
                    return NotFound(new { success = false, message = "Payroll batch not found." });
                return Ok(new { success = true, data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("batches/{batchId:long}/request-otp")]
        public async Task<IActionResult> RequestApprovalOtp(long batchId)
        {
            var result = await _bal.RequestApprovalOtpAsync(ResolveOfficeId(), batchId, ResolveUserId());
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("batches/{batchId:long}/approve")]
        public async Task<IActionResult> ApproveBatchWithOtp(long batchId, [FromBody] DdoApproveBatchRequest req)
        {
            var result = await _bal.ApproveBatchWithOtpAsync(ResolveOfficeId(), batchId, ResolveUserId(), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpGet("batches/{batchId:long}/bank-advice")]
        public async Task<IActionResult> GetBankAdvice(long batchId)
        {
            try
            {
                var result = await _bal.GetBankAdviceAsync(ResolveOfficeId(), batchId);
                return Ok(new { success = true, data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("slips/{slipId:long}/reconcile")]
        public async Task<IActionResult> ReconcileSlipPayment(long slipId, [FromBody] DdoReconcileSlipRequest req)
        {
            var result = await _bal.ReconcileSlipPaymentAsync(ResolveOfficeId(), slipId, req, ResolveUserId());
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpGet("statutory-schedules")]
        public async Task<IActionResult> GetStatutorySchedules([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null)
        {
            try
            {
                var now = DateTime.Now;
                var result = await _bal.GetStatutorySchedulesAsync(ResolveOfficeId(), payYear ?? now.Year, payMonth ?? now.Month);
                return Ok(new { success = true, data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}
