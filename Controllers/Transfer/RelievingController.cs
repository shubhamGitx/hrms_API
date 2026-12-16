using HRMSAPI.AppCode;
using HRMSAPI.BAL.Transfer;
using HRMSAPI.MODEL.Common;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Transfer;

[ApiController]
[Route("api/transfers/relieving")]
[Authorize]
public sealed class RelievingController(ITransferService transferService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>>> GetPendingRelieving(
        [FromQuery] TransferListFilterRequest filter, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        filter.Status = "ORDER_GENERATED";
        if (!user.IsSuperAdmin && user.DepartmentId.HasValue)
        {
            filter.DepartmentId = user.DepartmentId.Value;
        }

        var result = await transferService.GetTransferRequestsAsync(filter, cancellationToken);
        return Ok(ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>.Ok(result));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<object>>> SubmitRelieving([FromBody] SubmitRelievingDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var (success, message, relievingId) = await transferService.SubmitRelievingAsync(dto, user.UserId, cancellationToken);
        if (!success) return BadRequest(ApiResponse<object>.Fail(message));

        return Ok(ApiResponse<object>.Ok(new { RelievingId = relievingId }, message));
    }
}
