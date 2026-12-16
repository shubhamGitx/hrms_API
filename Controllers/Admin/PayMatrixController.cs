using System;
using System.Threading.Tasks;
using HRMSAPI.BAL.Payroll;
using hrmsAPI.MODEL.Payroll;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace hrmsAPI.Controllers.Admin
{
    [Route("api/[controller]")]
    [ApiController]
    public class PayMatrixController : ControllerBase
    {
        private readonly PayMatrixBAL _bal;

        public PayMatrixController(PayMatrixBAL bal)
        {
            _bal = bal;
        }

        [HttpGet]
        public async Task<IActionResult> GetPayMatrixList(
            [FromQuery] string? search = null,
            [FromQuery] string? levelCode = null,
            [FromQuery] bool? isActive = null,
            [FromQuery] string? effectiveScope = "ALL",
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 50)
        {
            try
            {
                var filter = new PayMatrixFilterModel
                {
                    Search = search,
                    LevelCode = levelCode,
                    IsActive = isActive,
                    EffectiveScope = effectiveScope,
                    PageNumber = pageNumber,
                    PageSize = pageSize
                };

                var result = await _bal.GetPayMatrixList(filter);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error fetching pay matrix records." });
            }
        }

        [HttpGet("summary")]
        public async Task<IActionResult> GetPayMatrixSummary()
        {
            try
            {
                var result = await _bal.GetPayMatrixSummary();
                return Ok(result);
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error fetching pay matrix summary." });
            }
        }

        [HttpGet("levels")]
        public async Task<IActionResult> GetPayLevels()
        {
            try
            {
                var result = await _bal.GetPayLevelLookup();
                return Ok(result);
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error fetching pay levels." });
            }
        }

        [HttpGet("next-cell")]
        public async Task<IActionResult> GetNextCellNo([FromQuery] string levelCode)
        {
            try
            {
                var result = await _bal.GetNextCellNo(levelCode);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
            catch (PostgresException ex) when (ex.SqlState == "23503" || ex.SqlState == "22023")
            {
                return BadRequest(new { success = false, message = ex.MessageText });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error determining next cell number." });
            }
        }

        [HttpGet("{id:long}")]
        public async Task<IActionResult> GetPayMatrixById(long id)
        {
            try
            {
                var result = await _bal.GetPayMatrixById(id);
                if (result == null)
                    return NotFound(new { success = false, message = "Pay matrix entry not found." });

                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error fetching pay matrix entry." });
            }
        }

        [HttpPost]
        public async Task<IActionResult> RevisePayMatrix([FromBody] PostPayMatrixModel model)
        {
            try
            {
                var result = await _bal.RevisePayMatrix(model);
                if (!result.Success)
                    return BadRequest(result);

                return Ok(result);
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Conflict(new
                {
                    success = false,
                    message = "A pay matrix entry for this level, cell, and effective date already exists."
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "22023" || ex.SqlState == "23514" || ex.SqlState == "23503")
            {
                return BadRequest(new { success = false, message = ex.MessageText });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error saving pay matrix entry." });
            }
        }

        [HttpPut("{id:long}")]
        public async Task<IActionResult> UpdatePayMatrix(long id, [FromBody] UpdatePayMatrixModel model)
        {
            try
            {
                var result = await _bal.UpdatePayMatrix(id, model);
                if (!result.Success)
                {
                    if (result.Message == "Pay matrix entry not found.")
                        return NotFound(result);
                    return BadRequest(result);
                }

                return Ok(result);
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Conflict(new
                {
                    success = false,
                    message = "A pay matrix entry for this level, cell, and effective date already exists."
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "22023" || ex.SqlState == "23514" || ex.SqlState == "23503")
            {
                return BadRequest(new { success = false, message = ex.MessageText });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error updating pay matrix entry." });
            }
        }

        [HttpPatch("{id:long}/deactivate")]
        public async Task<IActionResult> DeactivatePayMatrix(long id)
        {
            try
            {
                var result = await _bal.ChangePayMatrixStatus(id, false);
                if (!result.Success)
                {
                    if (result.Message == "Pay matrix entry not found.")
                        return NotFound(result);
                    return BadRequest(result);
                }

                return Ok(result);
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error deactivating pay matrix entry." });
            }
        }

        [HttpPatch("{id:long}/activate")]
        public async Task<IActionResult> ActivatePayMatrix(long id)
        {
            try
            {
                var result = await _bal.ChangePayMatrixStatus(id, true);
                if (!result.Success)
                {
                    if (result.Message == "Pay matrix entry not found.")
                        return NotFound(result);
                    return BadRequest(result);
                }

                return Ok(result);
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "Error activating pay matrix entry." });
            }
        }
    }
}
