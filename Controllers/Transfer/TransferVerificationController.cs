using HRMSAPI.AppCode;
using HRMSAPI.BAL.Transfer;
using HRMSAPI.MODEL.Common;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Transfer;

[ApiController]
[Route("api/transfer-verification")]
[Authorize]
public sealed class TransferVerificationController(ITransferService transferService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>>> GetPendingVerifications(
        [FromQuery] TransferListFilterRequest filter, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        filter.Status = "SUBMITTED";
        if (!user.IsSuperAdmin && user.DepartmentId.HasValue)
        {
            filter.DepartmentId = user.DepartmentId.Value;
        }

        var result = await transferService.GetTransferRequestsAsync(filter, cancellationToken);
        return Ok(ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>.Ok(result));
    }

    [HttpPost("verify")]
    public async Task<ActionResult<ApiResponse<object>>> Verify([FromBody] ProcessVerificationDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        dto.Action = "VERIFY";

        var (success, message, newStatus) = await transferService.VerifyTransferRequestAsync(dto, user.UserId, user.UserName, cancellationToken);
        if (!success) return BadRequest(ApiResponse<object>.Fail(message));

        return Ok(ApiResponse<object>.Ok(new { NewStatus = newStatus }, message));
    }

    [HttpPost("reject")]
    public async Task<ActionResult<ApiResponse<object>>> Reject([FromBody] ProcessVerificationDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        dto.Action = "REJECT";

        var (success, message, newStatus) = await transferService.VerifyTransferRequestAsync(dto, user.UserId, user.UserName, cancellationToken);
        if (!success) return BadRequest(ApiResponse<object>.Fail(message));

        return Ok(ApiResponse<object>.Ok(new { NewStatus = newStatus }, message));
    }

    [HttpPost("return")]
    public async Task<ActionResult<ApiResponse<object>>> ReturnForCorrection([FromBody] ProcessVerificationDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        dto.Action = "RETURN";

        var (success, message, newStatus) = await transferService.VerifyTransferRequestAsync(dto, user.UserId, user.UserName, cancellationToken);
        if (!success) return BadRequest(ApiResponse<object>.Fail(message));

        return Ok(ApiResponse<object>.Ok(new { NewStatus = newStatus }, message));
    }
}
