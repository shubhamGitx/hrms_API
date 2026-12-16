using System.Security.Claims;
using HRMSAPI.AppCode;
using HRMSAPI.BAL.Contract;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Login;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Contract;

[ApiController]
[Route("api/contract-expiry")]
[Authorize]
public sealed class ContractExpiryController(IContractService contractService) : ControllerBase
{
    [HttpGet("upcoming")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractListItemDto>>>> GetUpcoming(
        [FromQuery] int daysAhead = 90, [FromQuery] long? departmentId = null, CancellationToken cancellationToken = default)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var list = await contractService.GetUpcomingExpiryAsync(daysAhead, targetDept, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractListItemDto>>(true, $"Contracts expiring within {daysAhead} days.", list));
    }

    [HttpGet("expired")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractListItemDto>>>> GetExpired(
        [FromQuery] long? departmentId = null, CancellationToken cancellationToken = default)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var list = await contractService.GetExpiredContractsAsync(targetDept, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractListItemDto>>(true, "Expired contracts list.", list));
    }

    [HttpGet("notifications")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractNotificationItemDto>>>> GetNotifications(
        [FromQuery] long? departmentId = null, CancellationToken cancellationToken = default)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var list = await contractService.GetNotificationsAsync(targetDept, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractNotificationItemDto>>(true, "Expiry notifications list.", list));
    }

    [HttpPost("trigger-monitoring")]
    public async Task<ActionResult<ApiResponse<ContractExpiryMonitoringResultDto>>> TriggerMonitoring(
        CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<ContractExpiryMonitoringResultDto>(false, "Access Denied: Only Department Admin (DADM01) is authorized to trigger automated contract expiry processing."));
        }

        var result = await contractService.ProcessContractExpiryAsync(cancellationToken);
        return Ok(new ApiResponse<ContractExpiryMonitoringResultDto>(true, "Contract expiry monitoring executed successfully.", result));
    }
}
