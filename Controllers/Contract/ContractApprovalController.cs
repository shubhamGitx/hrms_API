using System.Security.Claims;
using HRMSAPI.AppCode;
using HRMSAPI.BAL.Contract;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Login;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Contract;

[ApiController]
[Route("api/contract-approval")]
[Authorize]
public sealed class ContractApprovalController(IContractService contractService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractListItemDto>>>> GetPendingApprovals(
        [FromQuery] long? departmentId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var list = await contractService.GetPendingApprovalsAsync(targetDept, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractListItemDto>>(true, "Pending verified contracts for approval.", list));
    }

    [HttpPost("approve")]
    public async Task<ActionResult<ApiResponse<bool>>> ApproveContract(
        [FromBody] ContractApprovalRequestDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<bool>(false, "Access Denied: Only Department Admin (DADM01) is authorized to approve contracts."));
        }

        dto.Action = "APPROVE";
        var success = await contractService.ApproveContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract approved and activated successfully. Employee engagement enabled.", success));
    }

    [HttpPost("reject")]
    public async Task<ActionResult<ApiResponse<bool>>> RejectContract(
        [FromBody] ContractApprovalRequestDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<bool>(false, "Access Denied: Only Department Admin (DADM01) is authorized to reject contracts."));
        }

        dto.Action = "REJECT";
        var success = await contractService.ApproveContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract rejected by Approving Authority.", success));
    }

    [HttpPost("return")]
    public async Task<ActionResult<ApiResponse<bool>>> ReturnForClarification(
        [FromBody] ContractApprovalRequestDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<bool>(false, "Access Denied: Only Department Admin (DADM01) is authorized to return contracts for clarification."));
        }

        dto.Action = "RETURN_CLARIFICATION";
        var success = await contractService.ApproveContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract returned for clarification.", success));
    }
}
