using System.Security.Claims;
using HRMSAPI.AppCode;
using HRMSAPI.BAL.Contract;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Login;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Contract;

[ApiController]
[Route("api/contracts")]
[Authorize]
public sealed class ContractController(IContractService contractService) : ControllerBase
{
    [HttpGet("masters")]
    public async Task<ActionResult<ApiResponse<ContractMasterDataDto>>> GetMasters(CancellationToken cancellationToken)
    {
        var data = await contractService.GetMasterDataAsync(cancellationToken);
        return Ok(new ApiResponse<ContractMasterDataDto>(true, "Contract master data retrieved successfully.", data));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ContractListItemDto>>>> GetContracts(
        [FromQuery] ContractListFilterRequest filter, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        // Department-level sharing: force filter to user's department for OFF001 and DADM01
        if (user.RoleCode != "SUPER_ADMIN" && user.DepartmentId.HasValue)
        {
            filter.DepartmentId = user.DepartmentId.Value;
        }

        var result = await contractService.GetContractsAsync(filter, cancellationToken);
        return Ok(new ApiResponse<PagedResult<ContractListItemDto>>(true, "Contracts retrieved successfully.", result));
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<ContractDetailsDto>>> GetContractById(long id, CancellationToken cancellationToken)
    {
        var contract = await contractService.GetContractByIdAsync(id, cancellationToken);
        if (contract == null)
            return NotFound(new ApiResponse<ContractDetailsDto>(false, $"Contract with ID {id} not found."));

        var user = User.GetCurrentUserInfo();
        if (user.RoleCode != "SUPER_ADMIN" && user.DepartmentId.HasValue && contract.DepartmentId != user.DepartmentId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<ContractDetailsDto>(false, "Access Denied: You cannot view contracts from another department."));
        }

        return Ok(new ApiResponse<ContractDetailsDto>(true, "Contract details retrieved successfully.", contract));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<long>>> CreateContract([FromBody] ContractCreationDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        // Force contract to belong to user's department for OFF001 and DADM01
        if (user.RoleCode != "SUPER_ADMIN" && user.DepartmentId.HasValue)
        {
            dto.DepartmentId = user.DepartmentId.Value;
        }

        var contractId = await contractService.CreateContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<long>(true, "Contract created successfully.", contractId));
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<bool>>> ModifyContract(long id, [FromBody] ContractModificationDto dto, CancellationToken cancellationToken)
    {
        dto.ContractId = id;
        var user = User.GetCurrentUserInfo();
        var success = await contractService.ModifyContractAsync(dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract modified successfully.", success));
    }

    [HttpPost("{id:long}/submit")]
    public async Task<ActionResult<ApiResponse<bool>>> SubmitContract(long id, [FromBody] ContractSubmitDto dto, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var success = await contractService.SubmitContractAsync(id, dto, user.UserId, user.UserName, cancellationToken);
        return Ok(new ApiResponse<bool>(success, "Contract submitted for verification successfully.", success));
    }

    [HttpGet("{id:long}/history")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractHistoryItemDto>>>> GetHistory(long id, CancellationToken cancellationToken)
    {
        var history = await contractService.GetContractHistoryAsync(id, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractHistoryItemDto>>(true, "Contract history retrieved.", history));
    }

    [HttpPost("{id:long}/upload-document")]
    public async Task<ActionResult<ApiResponse<ContractDocumentDto>>> UploadDocument(
        long id, [FromForm] string? documentType, IFormFile? file, CancellationToken cancellationToken)
    {
        file ??= Request.Form.Files.FirstOrDefault();
        if (file == null || file.Length == 0)
        {
            return BadRequest(new ApiResponse<ContractDocumentDto>(false, "No document file was provided."));
        }

        var user = User.GetCurrentUserInfo();
        var doc = await contractService.UploadContractDocumentAsync(
            id, documentType ?? "CONTRACT_AGREEMENT", file, user.UserId, cancellationToken);

        return Ok(new ApiResponse<ContractDocumentDto>(true, "Contract agreement uploaded successfully.", doc));
    }

    [HttpGet("documents/{docId:long}/download")]
    public async Task<IActionResult> DownloadDocument(long docId, CancellationToken cancellationToken)
    {
        var (bytes, mime, fileName) = await contractService.DownloadDocumentAsync(docId, cancellationToken);
        return File(bytes, mime, fileName);
    }

    [HttpGet("dashboard-stats")]
    public async Task<ActionResult<ApiResponse<ContractDashboardStatsDto>>> GetDashboardStats(
        [FromQuery] long? departmentId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var stats = await contractService.GetDashboardStatsAsync(targetDept, cancellationToken);
        return Ok(new ApiResponse<ContractDashboardStatsDto>(true, "Dashboard metrics retrieved successfully.", stats));
    }

    [HttpGet("reports")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractReportItemDto>>>> GetReports(
        [FromQuery] long? departmentId, [FromQuery] int? statusId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = user.RoleCode == "SUPER_ADMIN" ? (departmentId ?? user.DepartmentId) : user.DepartmentId;
        var reports = await contractService.GetReportsAsync(targetDept, statusId, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractReportItemDto>>(true, "Contract reports retrieved.", reports));
    }

    [HttpGet("{id:long}/employees")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractTaggedEmployeeDto>>>> GetTaggedEmployees(
        long id, CancellationToken cancellationToken)
    {
        var contract = await contractService.GetContractByIdAsync(id, cancellationToken);
        if (contract == null)
            return NotFound(new ApiResponse<IReadOnlyList<ContractTaggedEmployeeDto>>(false, $"Contract with ID {id} not found."));

        var user = User.GetCurrentUserInfo();
        if (!user.IsSuperAdmin && user.DepartmentId.HasValue && contract.DepartmentId != user.DepartmentId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<IReadOnlyList<ContractTaggedEmployeeDto>>(false, "Access Denied: You cannot view contracts from another department."));
        }

        var employees = await contractService.GetTaggedEmployeesAsync(id, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<ContractTaggedEmployeeDto>>(true, "Tagged employees retrieved successfully.", employees));
    }

    [HttpGet("{id:long}/available-employees")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AvailableEmployeeForContractDto>>>> GetAvailableEmployees(
        long id, CancellationToken cancellationToken)
    {
        var contract = await contractService.GetContractByIdAsync(id, cancellationToken);
        if (contract == null)
            return NotFound(new ApiResponse<IReadOnlyList<AvailableEmployeeForContractDto>>(false, $"Contract with ID {id} not found."));

        var user = User.GetCurrentUserInfo();
        if (!user.IsSuperAdmin && user.DepartmentId.HasValue && contract.DepartmentId != user.DepartmentId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<IReadOnlyList<AvailableEmployeeForContractDto>>(false, "Access Denied: You cannot view contracts from another department."));
        }

        var deptId = user.DepartmentId ?? contract.DepartmentId;
        var available = await contractService.GetAvailableEmployeesForContractAsync(id, deptId, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<AvailableEmployeeForContractDto>>(true, "Available employees retrieved successfully.", available));
    }

    [HttpPost("{id:long}/tag-employees")]
    public async Task<ActionResult<ApiResponse<TagEmployeesResultDto>>> TagEmployees(
        long id, [FromBody] TagEmployeesRequestDto dto, CancellationToken cancellationToken)
    {
        var contract = await contractService.GetContractByIdAsync(id, cancellationToken);
        if (contract == null)
            return NotFound(new ApiResponse<TagEmployeesResultDto>(false, $"Contract with ID {id} not found."));

        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<TagEmployeesResultDto>(false, "Access Denied: Tagging employees to contracts is restricted to Department Administrator (DADM01)."));
        }

        if (!user.IsSuperAdmin && user.DepartmentId.HasValue && contract.DepartmentId != user.DepartmentId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<TagEmployeesResultDto>(false, "Access Denied: You cannot manage contracts from another department."));
        }

        try
        {
            var result = await contractService.TagEmployeesToContractAsync(id, dto, user.UserId, user.UserName, cancellationToken);
            return Ok(new ApiResponse<TagEmployeesResultDto>(true, $"Successfully tagged {result.TaggedCount} employee(s) to Contract {result.ContractNo}.", result));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ApiResponse<TagEmployeesResultDto>(false, ex.Message));
        }
    }

    [HttpDelete("{id:long}/untag-employee/{employeeId:long}")]
    public async Task<ActionResult<ApiResponse<bool>>> UntagEmployee(
        long id, long employeeId, [FromQuery] string? reason, CancellationToken cancellationToken)
    {
        var contract = await contractService.GetContractByIdAsync(id, cancellationToken);
        if (contract == null)
            return NotFound(new ApiResponse<bool>(false, $"Contract with ID {id} not found."));

        var user = User.GetCurrentUserInfo();
        if (!user.IsDepartmentAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<bool>(false, "Access Denied: Untagging employees is restricted to Department Administrator (DADM01)."));
        }

        if (!user.IsSuperAdmin && user.DepartmentId.HasValue && contract.DepartmentId != user.DepartmentId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiResponse<bool>(false, "Access Denied: You cannot manage contracts from another department."));
        }

        var success = await contractService.UntagEmployeeFromContractAsync(id, employeeId, reason, user.UserId, user.UserName, cancellationToken);
        return success
            ? Ok(new ApiResponse<bool>(true, "Employee untagged from contract successfully.", true))
            : NotFound(new ApiResponse<bool>(false, "Active employee mapping not found on this contract."));
    }
}
