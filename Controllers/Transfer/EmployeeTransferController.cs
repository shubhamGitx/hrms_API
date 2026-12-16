using HRMSAPI.AppCode;
using HRMSAPI.BAL.Transfer;
using HRMSAPI.MODEL.Common;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Transfer;

[ApiController]
[Route("api/transfers")]
[Authorize]
public sealed class EmployeeTransferController(ITransferService transferService) : ControllerBase
{
    [HttpGet("masters")]
    public async Task<ActionResult<ApiResponse<TransferMasterDataDto>>> GetMasters([FromQuery] short lang = 1, CancellationToken cancellationToken = default)
    {
        var masters = await transferService.GetMasterDataAsync(lang, cancellationToken);
        return Ok(ApiResponse<TransferMasterDataDto>.Ok(masters, "Transfer masters retrieved successfully."));
    }

    [HttpGet("vacancies")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PostVacancyDto>>>> GetVacancies(
        [FromQuery] long? departmentId, [FromQuery] long? designationId, [FromQuery] long? districtId, [FromQuery] long? blockId, CancellationToken cancellationToken)
    {
        var vacancies = await transferService.GetVacanciesAsync(departmentId, designationId, districtId, blockId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<PostVacancyDto>>.Ok(vacancies, "Vacancies retrieved successfully."));
    }

    [HttpGet("current-posting/{employeeId:long?}")]
    public async Task<ActionResult<ApiResponse<EmployeeCurrentPostingDto>>> GetCurrentPosting(long? employeeId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetEmpId = employeeId ?? user.EffectiveUserId;

        var posting = await transferService.GetEmployeeCurrentPostingAsync(targetEmpId, cancellationToken);
        if (posting == null)
        {
            return NotFound(ApiResponse<EmployeeCurrentPostingDto>.Fail($"Employee #{targetEmpId} current posting record not found."));
        }
        return Ok(ApiResponse<EmployeeCurrentPostingDto>.Ok(posting));
    }

    [HttpPost("apply")]
    public async Task<ActionResult<ApiResponse<object>>> ApplyForTransfer([FromBody] SubmitTransferRequestDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var empId = dto.EmployeeId ?? user.EffectiveUserId;

        var (success, message, reqId, reqNo) = await transferService.SubmitTransferRequestAsync(empId, dto, user.EffectiveUserId, cancellationToken);
        if (!success)
        {
            return BadRequest(ApiResponse<object>.Fail(message));
        }

        return Ok(ApiResponse<object>.Ok(new { TransferRequestId = reqId, RequestNumber = reqNo }, message));
    }

    [HttpPost("admin-transfer")]
    public async Task<ActionResult<ApiResponse<object>>> InitiateAdministrativeTransfer([FromBody] AdministrativeTransferDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin && !user.IsSuperAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail("Only Department Administrators or Super Admins can initiate administrative transfers."));
        }

        var (success, message, reqId, reqNo) = await transferService.InitiateAdministrativeTransferAsync(dto, user.UserId, cancellationToken);
        if (!success)
        {
            return BadRequest(ApiResponse<object>.Fail(message));
        }

        return Ok(ApiResponse<object>.Ok(new { TransferRequestId = reqId, RequestNumber = reqNo }, message));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>>> GetTransfers(
        [FromQuery] TransferListFilterRequest filter, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        if (!user.IsSuperAdmin && user.DepartmentId.HasValue && !user.IsDepartmentOfficeUser)
        {
            filter.DepartmentId = user.DepartmentId.Value;
        }

        var result = await transferService.GetTransferRequestsAsync(filter, cancellationToken);
        return Ok(ApiResponse<PagedResult<EmployeeTransferRequestItemDto>>.Ok(result));
    }

    [HttpGet("my-requests")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TransferTimelineDto>>>> GetMyTransferRequests(CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var history = await transferService.GetEmployeeTransferHistoryAsync(user.EffectiveUserId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<TransferTimelineDto>>.Ok(history));
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<EmployeeTransferRequestItemDto>>> GetTransferById(long id, CancellationToken cancellationToken)
    {
        var request = await transferService.GetTransferRequestByIdAsync(id, cancellationToken);
        if (request == null)
        {
            return NotFound(ApiResponse<EmployeeTransferRequestItemDto>.Fail($"Transfer request #{id} not found."));
        }
        return Ok(ApiResponse<EmployeeTransferRequestItemDto>.Ok(request));
    }

    [HttpGet("employee/{empId:long}/history")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TransferTimelineDto>>>> GetEmployeeHistory(long empId, CancellationToken cancellationToken)
    {
        var history = await transferService.GetEmployeeTransferHistoryAsync(empId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<TransferTimelineDto>>.Ok(history));
    }
}
