using HRMSAPI.AppCode;
using HRMSAPI.BAL.Transfer;
using HRMSAPI.MODEL.Common;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Transfer;

[ApiController]
[Route("api/transfer-orders")]
[Authorize]
public sealed class TransferOrderController(ITransferService transferService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>>> GetPendingOrders(
        [FromQuery] TransferListFilterRequest filter, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        filter.Status = "APPROVED";
        if (!user.IsSuperAdmin && user.DepartmentId.HasValue)
        {
            filter.DepartmentId = user.DepartmentId.Value;
        }

        var result = await transferService.GetTransferRequestsAsync(filter, cancellationToken);
        return Ok(ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>.Ok(result));
    }

    [HttpPost("generate")]
    public async Task<ActionResult<ApiResponse<object>>> GenerateOrder([FromBody] GenerateTransferOrderDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var (success, message, orderId, orderNo) = await transferService.GenerateTransferOrderAsync(dto, user.UserId, cancellationToken);
        if (!success) return BadRequest(ApiResponse<object>.Fail(message));

        return Ok(ApiResponse<object>.Ok(new { TransferOrderId = orderId, OrderNumber = orderNo }, message));
    }
}
