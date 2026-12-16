using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using HRMSAPI.BAL.TaskModule;
using HRMSAPI.MODEL.Login;
using HRMSAPI.MODEL.TaskModule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.TaskModule;

[ApiController]
[Route("api/task/leave")]
[Authorize]
public sealed class TaskLeaveController(ITaskLeaveService taskLeaveService) : ControllerBase
{
    private (long? OfficialId, long? EmployeeId, long? RoleId, string? RoleCode, string UserId) GetUserClaims()
    {
        long? officialId = null;
        var offClaim = User.FindFirstValue("officialId");
        if (!string.IsNullOrWhiteSpace(offClaim) && long.TryParse(offClaim, out var parsedOff) && parsedOff > 0)
        {
            officialId = parsedOff;
        }

        long? employeeId = null;
        var empClaim = User.FindFirstValue("employeeId");
        if (!string.IsNullOrWhiteSpace(empClaim) && long.TryParse(empClaim, out var parsedEmp) && parsedEmp > 0)
        {
            employeeId = parsedEmp;
        }

        long? roleId = null;
        var roleClaim = User.FindFirstValue("roleId");
        if (!string.IsNullOrWhiteSpace(roleClaim) && long.TryParse(roleClaim, out var parsedRole) && parsedRole > 0)
        {
            roleId = parsedRole;
        }

        var roleCode = User.FindFirstValue("roleCode");
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? "Unknown";

        return (officialId, employeeId, roleId, roleCode, userId);
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<TaskLeavePagedResponse>>> GetAssignedLeaves(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var (officialId, employeeId, roleId, roleCode, _) = GetUserClaims();

        var response = await taskLeaveService.GetAssignedLeavesAsync(
            officialId, employeeId, roleId, roleCode, search, status, fromDate, toDate, page, pageSize, cancellationToken);

        return Ok(response);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<TaskLeaveDetailDto>>> GetTaskLeaveDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var (officialId, employeeId, roleId, roleCode, _) = GetUserClaims();

        var response = await taskLeaveService.GetTaskLeaveDetailAsync(
            id, officialId, employeeId, roleId, roleCode, cancellationToken);

        if (!response.Success)
        {
            return NotFound(response);
        }

        return Ok(response);
    }

    [HttpPost("action")]
    public async Task<ActionResult<ApiResponse<TaskLeaveActionResult>>> ProcessWorkflowAction(
        [FromBody] TaskLeaveActionRequest request,
        CancellationToken cancellationToken)
    {
        var (officialId, employeeId, roleId, roleCode, userId) = GetUserClaims();

        var response = await taskLeaveService.ProcessWorkflowActionAsync(
            officialId, employeeId, roleId, roleCode, userId, request, cancellationToken);

        if (!response.Success)
        {
            return BadRequest(response);
        }

        return Ok(response);
    }
}
