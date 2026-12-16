using HRMSAPI.AppCode;
using HRMSAPI.BAL.Transfer;
using HRMSAPI.MODEL.Common;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Transfer;

[ApiController]
[Route("api/transfer-approval")]
[Authorize]
public sealed class TransferApprovalController(ITransferService transferService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>>> GetPendingApprovals(
        [FromQuery] TransferListFilterRequest filter, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        filter.Status = "VERIFIED";
        if (!user.IsSuperAdmin && user.DepartmentId.HasValue)
        {
            filter.DepartmentId = user.DepartmentId.Value;
        }

        var result = await transferService.GetTransferRequestsAsync(filter, cancellationToken);
        return Ok(ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>.Ok(result));
    }

    [HttpPost("approve")]
    public async Task<ActionResult<ApiResponse<object>>> Approve([FromBody] ProcessApprovalDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        dto.Action = "APPROVE";

        var (success, message, newStatus) = await transferService.ApproveTransferRequestAsync(dto, user.UserId, user.UserName, cancellationToken);
        if (!success) return BadRequest(ApiResponse<object>.Fail(message));

        return Ok(ApiResponse<object>.Ok(new { NewStatus = newStatus }, message));
    }

    [HttpPost("reject")]
    public async Task<ActionResult<ApiResponse<object>>> Reject([FromBody] ProcessApprovalDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        dto.Action = "REJECT";

        var (success, message, newStatus) = await transferService.ApproveTransferRequestAsync(dto, user.UserId, user.UserName, cancellationToken);
        if (!success) return BadRequest(ApiResponse<object>.Fail(message));

        return Ok(ApiResponse<object>.Ok(new { NewStatus = newStatus }, message));
    }
}
