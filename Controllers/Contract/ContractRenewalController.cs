using System.Security.Claims;
using HRMSAPI.AppCode;
using HRMSAPI.BAL.Contract;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Login;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Contract;

[ApiController]
[Route("api/contract-renewal")]
[Authorize]
public sealed class ContractRenewalController(IContractService contractService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<long>>> InitiateRenewal(
        [FromBody] ContractRenewalInitiateDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<long>(false, "Access Denied: Only Department Admin (DADM01) is authorized to initiate contract renewals."));
        }

        var renewalId = await contractService.InitiateRenewalAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<long>(true, "Contract renewal initiated successfully and forwarded to Verifying Authority.", renewalId));
    }

    [HttpGet("{contractId:long}")]
    public async Task<ActionResult<ApiResponse<ContractRenewalItemDto>>> GetRenewalByContractId(
        long contractId, CancellationToken cancellationToken)
    {
        var renewal = await contractService.GetRenewalDetailsByContractIdAsync(contractId, cancellationToken);
        if (renewal == null)
            return NotFound(new ApiResponse<ContractRenewalItemDto>(false, "No active renewal record found for this contract."));

        return Ok(new ApiResponse<ContractRenewalItemDto>(true, "Renewal details retrieved.", renewal));
    }

    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractRenewalItemDto>>>> GetPendingRenewals(
        [FromQuery] long? departmentId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var list = await contractService.GetPendingRenewalsAsync(targetDept, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractRenewalItemDto>>(true, "Renewal list retrieved.", list));
    }

    [HttpPost("verify")]
    public async Task<ActionResult<ApiResponse<bool>>> VerifyRenewal(
        [FromBody] ContractRenewalActionDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var success = await contractService.VerifyRenewalAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Renewal verification processed.", success));
    }

    [HttpPost("approve")]
    public async Task<ActionResult<ApiResponse<long>>> ApproveRenewal(
        [FromBody] ContractRenewalActionDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<long>(false, "Access Denied: Only Department Admin (DADM01) is authorized to approve contract renewals."));
        }

        var renewedContractId = await contractService.ApproveRenewalAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<long>(true, "Contract renewal approved. New active contract created with ID: " + renewedContractId, renewedContractId));
    }
}
