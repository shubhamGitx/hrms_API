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
    public class MakerPayrollController : ControllerBase
    {
        private readonly MakerPayrollBAL _bal;

        public MakerPayrollController(MakerPayrollBAL bal)
        {
            _bal = bal;
        }

        private long ResolveOfficeId() =>
            long.TryParse(User.FindFirstValue("officeId"), out var id) && id > 0 ? id : 1;

        private string ResolveUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SMAKER01";

        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null)
        {
            try
            {
                var now = DateTime.Now;
                var result = await _bal.GetDashboardAsync(ResolveOfficeId(), payYear ?? now.Year, payMonth ?? now.Month);
                return Ok(new { success = true, message = "Maker dashboard loaded.", data = result });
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

        [HttpGet("adjustment-components")]
        public async Task<IActionResult> GetAdjustmentComponents()
        {
            var result = await _bal.GetAdjustmentComponentsAsync();
            return Ok(new { success = true, data = result });
        }

        [HttpGet("adjustments")]
        public async Task<IActionResult> GetAdjustments([FromQuery] int? payYear = null, [FromQuery] int? payMonth = null)
        {
            try
            {
                var now = DateTime.Now;
                var result = await _bal.GetAdjustmentsAsync(ResolveOfficeId(), payYear ?? now.Year, payMonth ?? now.Month);
                return Ok(new { success = true, data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("adjustments")]
        public async Task<IActionResult> CreateAdjustment([FromBody] CreateMakerAdjustmentModel model)
        {
            try
            {
                var result = await _bal.CreateAdjustmentAsync(ResolveOfficeId(), model, ResolveUserId());
                return result.Success ? Ok(result) : BadRequest(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpDelete("adjustments/{adjustmentId:long}")]
        public async Task<IActionResult> DeleteAdjustment(long adjustmentId)
        {
            var result = await _bal.DeleteAdjustmentAsync(ResolveOfficeId(), adjustmentId);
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
                var result = await _bal.GetBatchDetailAsync(ResolveOfficeId(), batchId);
                if (result == null)
                    return NotFound(new { success = false, message = "Payroll batch not found." });
                return Ok(new { success = true, data = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("batches/generate")]
        public async Task<IActionResult> GenerateDraftBill([FromBody] GenerateMakerBatchRequest request)
        {
            try
            {
                var result = await _bal.GenerateDraftBillAsync(ResolveOfficeId(), request, ResolveUserId());
                return result.Success ? Ok(result) : BadRequest(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("batches/{batchId:long}/recalculate")]
        public async Task<IActionResult> RecalculateBatch(long batchId)
        {
            var result = await _bal.RecalculateBatchAsync(ResolveOfficeId(), batchId, ResolveUserId());
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("batches/{batchId:long}/submit")]
        public async Task<IActionResult> SubmitBatch(long batchId, [FromBody] SubmitMakerBatchRequest? request)
        {
            var result = await _bal.SubmitBatchToCheckerAsync(ResolveOfficeId(), batchId, ResolveUserId(), request?.Remarks);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("batches/{batchId:long}")]
        public async Task<IActionResult> DeleteDraftBatch(long batchId)
        {
            var result = await _bal.DeleteDraftBatchAsync(ResolveOfficeId(), batchId);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
