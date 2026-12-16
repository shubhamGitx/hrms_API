using System.Security.Claims;
using HRMSAPI.BAL.Workflow;
using HRMSAPI.MODEL.Login;
using HRMSAPI.MODEL.Workflow;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Workflow;

[ApiController]
[Route("api/workflow")]
[Authorize]
public sealed class WorkflowController(IWorkflowService workflowService) : ControllerBase
{
    private long CurrentOfficialId
    {
        get
        {
            var offClaim = User.FindFirstValue("officialId");
            if (!string.IsNullOrWhiteSpace(offClaim) && long.TryParse(offClaim, out var offId) && offId > 0)
            {
                return offId;
            }

            var subClaim = User.FindFirstValue("subjectId") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrWhiteSpace(subClaim) && long.TryParse(subClaim, out var subId) && subId > 0)
            {
                return subId;
            }

            return 1;
        }
    }

    private long CurrentEmployeeId
    {
        get
        {
            var empClaim = User.FindFirstValue("employeeId");
            if (!string.IsNullOrWhiteSpace(empClaim) && long.TryParse(empClaim, out var empId) && empId > 0)
            {
                return empId;
            }

            var subClaim = User.FindFirstValue("subjectId") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrWhiteSpace(subClaim) && long.TryParse(subClaim, out var subId) && subId > 0)
            {
                var role = User.FindFirstValue("userRole");
                if (string.Equals(role, "Employee", StringComparison.OrdinalIgnoreCase))
                {
                    return subId;
                }
            }

            return 0;
        }
    }

    private bool IsAdminUser
    {
        get
        {
            var roleCode = User.FindFirstValue("roleCode")?.Trim().ToUpperInvariant();
            return roleCode is "DADM" or "SUP" or "ADMIN";
        }
    }

    private ObjectResult ForbiddenAccess<T>() =>
        StatusCode(StatusCodes.Status403Forbidden,
            new ApiResponse<T>(false, "Access Denied: Only Department Administrators (DADM) and Super Admins (SUP) are authorized to access or configure approval workflows."));

    /// <summary>
    /// List all configured workflows with optional module and status filters.
    /// </summary>
    [HttpGet("list")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkflowMasterDto>>>> GetWorkflows(
        [FromQuery] string? moduleCode,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<IReadOnlyList<WorkflowMasterDto>>();
        var response = await workflowService.GetWorkflowsAsync(moduleCode, status, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Fetch single workflow master details by ID.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<WorkflowMasterDto>>> GetWorkflowById(
        int id,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<WorkflowMasterDto>();
        var response = await workflowService.GetWorkflowByIdAsync(id, cancellationToken);
        if (!response.Success)
        {
            return NotFound(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Create new workflow master.
    /// </summary>
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<WorkflowMasterDto>>> CreateWorkflow(
        [FromBody] CreateWorkflowRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<WorkflowMasterDto>();
        var response = await workflowService.CreateWorkflowAsync(request, CurrentOfficialId, cancellationToken);
        if (!response.Success)
        {
            return BadRequest(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Update workflow master details.
    /// </summary>
    [HttpPost("{id:int}")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<WorkflowMasterDto>>> UpdateWorkflow(
        int id,
        [FromBody] UpdateWorkflowRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<WorkflowMasterDto>();
        var response = await workflowService.UpdateWorkflowAsync(id, request, CurrentOfficialId, cancellationToken);
        if (!response.Success)
        {
            return BadRequest(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Publish a draft workflow to make it live.
    /// </summary>
    [HttpPost("{id:int}/publish")]
    public async Task<ActionResult<ApiResponse<bool>>> PublishWorkflow(
        int id,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<bool>();
        var response = await workflowService.PublishWorkflowAsync(id, CurrentOfficialId, cancellationToken);
        if (!response.Success)
        {
            return BadRequest(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Get configured approval levels for a workflow.
    /// </summary>
    [HttpGet("{id:int}/levels")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkflowLevelDto>>>> GetWorkflowLevels(
        int id,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<IReadOnlyList<WorkflowLevelDto>>();
        var response = await workflowService.GetWorkflowLevelsAsync(id, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Save / Replace approval levels for a workflow.
    /// </summary>
    [HttpPost("{id:int}/levels")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkflowLevelDto>>>> SaveWorkflowLevels(
        int id,
        [FromBody] IReadOnlyList<WorkflowLevelDto> levels,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<IReadOnlyList<WorkflowLevelDto>>();
        var response = await workflowService.SaveWorkflowLevelsAsync(id, levels, CurrentOfficialId, cancellationToken);
        if (!response.Success)
        {
            return BadRequest(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Get custom officer mappings for a workflow.
    /// </summary>
    [HttpGet("{id:int}/officer-mappings")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkflowOfficerMappingDto>>>> GetOfficerMappings(
        int id,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<IReadOnlyList<WorkflowOfficerMappingDto>>();
        var response = await workflowService.GetOfficerMappingsAsync(id, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Save custom officer mapping.
    /// </summary>
    [HttpPost("{id:int}/officer-mappings")]
    public async Task<ActionResult<ApiResponse<WorkflowOfficerMappingDto>>> SaveOfficerMapping(
        int id,
        [FromBody] SaveOfficerMappingRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<WorkflowOfficerMappingDto>();
        request.WorkflowId = id;
        var response = await workflowService.SaveOfficerMappingAsync(request, CurrentOfficialId, cancellationToken);
        if (!response.Success)
        {
            return BadRequest(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Get master dropdown data (Modules, Departments, Roles, Designations, Officials).
    /// </summary>
    [HttpGet("masters")]
    public async Task<ActionResult<ApiResponse<WorkflowMasterDataResponse>>> GetWorkflowMasters(
        CancellationToken cancellationToken)
    {
        if (!IsAdminUser) return ForbiddenAccess<WorkflowMasterDataResponse>();
        var response = await workflowService.GetWorkflowMastersAsync(cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Get employees whose profile completion is exactly 100% with mapping status, filters and pagination.
    /// </summary>
    [HttpGet("officer-mapping/employees")]
    public async Task<ActionResult<ApiResponse<OfficerMappingEmployeeListResponse>>> GetCompletedEmployees(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] long? departmentId = null,
        [FromQuery] long? designationId = null,
        [FromQuery] string? mappingStatus = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsAdminUser) return ForbiddenAccess<OfficerMappingEmployeeListResponse>();
        var response = await workflowService.GetCompletedEmployeesForMappingAsync(
            page, pageSize, search, departmentId, designationId, mappingStatus, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Search officers dynamically from employee_master (Contractual) or official_master (Government Officer).
    /// </summary>
    [HttpGet("officer-mapping/search-officers")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<OfficerSearchDto>>>> SearchOfficers(
        [FromQuery] string employeeType,
        [FromQuery] string? query = null,
        [FromQuery] int limit = 25,
        [FromQuery] long? excludeEmployeeId = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsAdminUser) return ForbiddenAccess<IReadOnlyList<OfficerSearchDto>>();
        var response = await workflowService.SearchOfficersAsync(employeeType, query, limit, excludeEmployeeId, cancellationToken);
        if (!response.Success)
        {
            return BadRequest(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Get existing workflow officer mapping for a selected employee.
    /// Authorized for Admins or the employee themselves.
    /// </summary>
    [HttpGet("officer-mapping/employee/{employeeId:long}")]
    public async Task<ActionResult<ApiResponse<EmployeeOfficerMappingDetailDto>>> GetEmployeeOfficerMapping(
        long employeeId,
        CancellationToken cancellationToken = default)
    {
        if (!IsAdminUser && (CurrentEmployeeId <= 0 || CurrentEmployeeId != employeeId))
        {
            return ForbiddenAccess<EmployeeOfficerMappingDetailDto>();
        }

        var response = await workflowService.GetEmployeeOfficerMappingDetailAsync(employeeId, cancellationToken);
        if (!response.Success)
        {
            return NotFound(response);
        }
        return Ok(response);
    }

    /// <summary>
    /// Get workflow officer mapping for the currently logged-in employee.
    /// </summary>
    [HttpGet("my-leave-workflow")]
    [HttpGet("officer-mapping/my-workflow")]
    public async Task<ActionResult<ApiResponse<EmployeeOfficerMappingDetailDto>>> GetMyLeaveWorkflow(
        CancellationToken cancellationToken = default)
    {
        var empId = CurrentEmployeeId;
        if (empId <= 0)
        {
            return BadRequest(new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "No employee record associated with current login."));
        }

        var response = await workflowService.GetEmployeeOfficerMappingDetailAsync(empId, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Save or update employee-to-workflow officer mapping.
    /// </summary>
    [HttpPost("officer-mapping/save")]
    public async Task<ActionResult<ApiResponse<EmployeeOfficerMappingDetailDto>>> SaveEmployeeOfficerMapping(
        [FromBody] SaveEmployeeOfficerMappingRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAdminUser) return ForbiddenAccess<EmployeeOfficerMappingDetailDto>();
        var response = await workflowService.SaveEmployeeOfficerMappingAsync(request, CurrentOfficialId, cancellationToken);
        if (!response.Success)
        {
            return BadRequest(response);
        }
        return Ok(response);
    }
}
