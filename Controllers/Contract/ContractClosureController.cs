using System.Security.Claims;
using HRMSAPI.AppCode;
using HRMSAPI.BAL.Contract;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Login;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Contract;

[ApiController]
[Route("api/contract-closure")]
[Authorize]
public sealed class ContractClosureController(IContractService contractService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<long>>> InitiateClosure(
        [FromBody] ContractClosureInitiateDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<long>(false, "Access Denied: Only Department Admin (DADM01) is authorized to initiate contract closure."));
        }

        var closureId = await contractService.InitiateClosureAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<long>(true, "Contract closure initiated and sent for scrutiny.", closureId));
    }

    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractClosureItemDto>>>> GetPendingClosures(
        [FromQuery] long? departmentId = null, CancellationToken cancellationToken = default)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var list = await contractService.GetPendingClosuresAsync(targetDept, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractClosureItemDto>>(true, "Contract closures list.", list));
    }

    [HttpPost("verify")]
    public async Task<ActionResult<ApiResponse<bool>>> VerifyClosure(
        [FromBody] ContractClosureActionDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var success = await contractService.VerifyClosureAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract closure verification processed.", success));
    }

    [HttpPost("approve")]
    public async Task<ActionResult<ApiResponse<bool>>> ApproveClosure(
        [FromBody] ContractClosureActionDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<bool>(false, "Access Denied: Only Department Admin (DADM01) is authorized to approve contract closure."));
        }

        var success = await contractService.ApproveClosureAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract closed successfully. Status changed to Closed (read-only).", success));
    }
}
