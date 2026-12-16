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
    public class CheckerPayrollController : ControllerBase
    {
        private readonly CheckerPayrollBAL _bal;

        public CheckerPayrollController(CheckerPayrollBAL bal)
        {
            _bal = bal;
        }

        private long ResolveOfficeId() =>
            long.TryParse(User.FindFirstValue("officeId"), out var id) && id > 0 ? id : 1;

        private string ResolveUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SCHECKER01";

        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null)
        {
            try
            {
                var now = DateTime.Now;
                var result = await _bal.GetDashboardAsync(ResolveOfficeId(), payYear ?? now.Year, payMonth ?? now.Month);
                return Ok(new { success = true, message = "Checker dashboard loaded.", data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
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

        [HttpGet("variance")]
        public async Task<IActionResult> GetVariance([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null, [FromQuery] long? batchId = null)
        {
            try
            {
                var now = DateTime.Now;
                var result = await _bal.GetVarianceRowsAsync(ResolveOfficeId(), payYear ?? now.Year, payMonth ?? now.Month, batchId);
                return Ok(new { success = true, data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet("audit-logs")]
        public async Task<IActionResult> GetAuditLogs([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null)
        {
            var result = await _bal.GetAuditLogsAsync(ResolveOfficeId(), payYear, payMonth);
            return Ok(new { success = true, data = result });
        }

        [HttpPost("batches/{batchId:long}/verify")]
        public async Task<IActionResult> VerifyBatch(long batchId, [FromBody] CheckerActionRequest? request = null)
        {
            var result = await _bal.VerifyBatchAsync(ResolveOfficeId(), batchId, ResolveUserId(), request?.Remarks);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("batches/{batchId:long}/return")]
        public async Task<IActionResult> ReturnBatch(long batchId, [FromBody] CheckerActionRequest? request = null)
        {
            var result = await _bal.ReturnBatchAsync(ResolveOfficeId(), batchId, ResolveUserId(), request?.Remarks);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
