using System.Security.Claims;
using HRMSAPI.AppCode;
using HRMSAPI.BAL.Contract;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Login;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Contract;

[ApiController]
[Route("api/contract-verification")]
[Authorize]
public sealed class ContractVerificationController(IContractService contractService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractListItemDto>>>> GetPendingVerifications(
        [FromQuery] long? departmentId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var list = await contractService.GetPendingVerificationsAsync(targetDept, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractListItemDto>>(true, "Pending contracts for verification.", list));
    }

    [HttpPost("verify")]
    public async Task<ActionResult<ApiResponse<bool>>> VerifyAndForward(
        [FromBody] ContractVerificationRequestDto dto, CancellationToken cancellationToken)
    {
        dto.Action = "VERIFY_FORWARD";
        var user = User.GetCurrentUserInfo();
        var success = await contractService.VerifyContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract successfully scrutinized/verified and forwarded for approval.", success));
    }

    [HttpPost("return")]
    public async Task<ActionResult<ApiResponse<bool>>> ReturnForCorrection(
        [FromBody] ContractVerificationRequestDto dto, CancellationToken cancellationToken)
    {
        dto.Action = "RETURN_CORRECTION";
        var user = User.GetCurrentUserInfo();
        var success = await contractService.VerifyContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract returned to Department Administrator for correction.", success));
    }

    [HttpPost("reject")]
    public async Task<ActionResult<ApiResponse<bool>>> RejectContract(
        [FromBody] ContractVerificationRequestDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<bool>(false, "Access Denied: Only Department Admin (DADM01) is authorized to reject contracts. Department Office Users (OFF001) may return for correction."));
        }

        dto.Action = "REJECT";
        var success = await contractService.VerifyContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract rejected by Verifying Authority.", success));
    }
}
