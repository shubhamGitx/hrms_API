using System.Security.Claims;
using System.Threading.Tasks;
using HRMSAPI.BAL.Attendance;
using hrmsAPI.MODEL.Attendance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace hrmsAPI.Controllers.Admin
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AttendanceConfigController : ControllerBase
    {
        private readonly AttendanceConfigBAL _bal;

        public AttendanceConfigController(AttendanceConfigBAL bal)
        {
            _bal = bal;
        }

        private string ResolveRoleCode() =>
            (User.FindFirstValue("roleCode") ?? "").Trim().ToUpperInvariant();

        private long? ResolveScopedOfficeId()
        {
            if (ResolveRoleCode() == "SUP") return null;
            return long.TryParse(User.FindFirstValue("officeId"), out var id) && id > 0 ? id : 1;
        }

        private string ResolveUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "DADM01";

        [HttpGet]
        public async Task<IActionResult> GetOverview()
        {
            var result = await _bal.GetOverviewAsync(ResolveScopedOfficeId());
            return Ok(new { success = true, data = result });
        }

        [HttpPut]
        public async Task<IActionResult> SaveConfig([FromBody] SaveOfficeAttendanceConfigRequest req)
        {
            var role = ResolveRoleCode();
            if (role is not ("DADM" or "SUP"))
                return StatusCode(403, new { success = false, message = "Only DADM / Super Admin may configure attendance cycle modes." });

            var scopedOffice = ResolveScopedOfficeId();
            if (scopedOffice.HasValue && req.OfficeId != scopedOffice.Value)
                return StatusCode(403, new { success = false, message = "You can only configure attendance cycle mode for your assigned office." });

            var result = await _bal.SaveConfigAsync(req, ResolveUserId());
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
