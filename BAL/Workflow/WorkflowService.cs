using HRMSAPI.DAL.Workflow;
using HRMSAPI.MODEL.Login;
using HRMSAPI.MODEL.Workflow;
using Microsoft.Extensions.Logging;

namespace HRMSAPI.BAL.Workflow;

public sealed class WorkflowService(IWorkflowRepository workflowRepository, ILogger<WorkflowService> logger) : IWorkflowService
{
    public async Task<ApiResponse<IReadOnlyList<WorkflowMasterDto>>> GetWorkflowsAsync(string? moduleCode, string? status, CancellationToken cancellationToken)
    {
        var list = await workflowRepository.GetWorkflowsAsync(moduleCode, status, cancellationToken);
        return new ApiResponse<IReadOnlyList<WorkflowMasterDto>>(true, "Workflows retrieved successfully.", list);
    }

    public async Task<ApiResponse<WorkflowMasterDto>> GetWorkflowByIdAsync(int workflowId, CancellationToken cancellationToken)
    {
        var wf = await workflowRepository.GetWorkflowByIdAsync(workflowId, cancellationToken);
        if (wf is null)
        {
            return new ApiResponse<WorkflowMasterDto>(false, "Workflow not found.");
        }
        return new ApiResponse<WorkflowMasterDto>(true, "Workflow retrieved successfully.", wf);
    }

    public async Task<ApiResponse<WorkflowMasterDto>> CreateWorkflowAsync(CreateWorkflowRequest request, long createdBy, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.WorkflowName))
        {
            return new ApiResponse<WorkflowMasterDto>(false, "Workflow name is mandatory.");
        }

        var created = await workflowRepository.CreateWorkflowAsync(request, createdBy, cancellationToken);
        return new ApiResponse<WorkflowMasterDto>(true, "Workflow master created successfully.", created);
    }

    public async Task<ApiResponse<WorkflowMasterDto>> UpdateWorkflowAsync(int workflowId, UpdateWorkflowRequest request, long updatedBy, CancellationToken cancellationToken)
    {
        request.WorkflowId = workflowId;
        var existing = await workflowRepository.GetWorkflowByIdAsync(workflowId, cancellationToken);
        if (existing is null)
        {
            return new ApiResponse<WorkflowMasterDto>(false, "Workflow not found.");
        }

        var updated = await workflowRepository.UpdateWorkflowAsync(request, updatedBy, cancellationToken);
        return new ApiResponse<WorkflowMasterDto>(true, "Workflow master updated successfully.", updated);
    }

    public async Task<ApiResponse<bool>> PublishWorkflowAsync(int workflowId, long publishedBy, CancellationToken cancellationToken)
    {
        var levels = await workflowRepository.GetWorkflowLevelsAsync(workflowId, cancellationToken);
        if (levels.Count == 0)
        {
            return new ApiResponse<bool>(false, "Cannot publish a workflow with 0 approval levels. Please configure at least one approval level first.");
        }

        var success = await workflowRepository.PublishWorkflowAsync(workflowId, publishedBy, cancellationToken);
        return success
            ? new ApiResponse<bool>(true, "Workflow published successfully and is now active.", true)
            : new ApiResponse<bool>(false, "Failed to publish workflow.", false);
    }

    public async Task<ApiResponse<IReadOnlyList<WorkflowLevelDto>>> GetWorkflowLevelsAsync(int workflowId, CancellationToken cancellationToken)
    {
        var levels = await workflowRepository.GetWorkflowLevelsAsync(workflowId, cancellationToken);
        return new ApiResponse<IReadOnlyList<WorkflowLevelDto>>(true, "Workflow levels retrieved successfully.", levels);
    }

    public async Task<ApiResponse<IReadOnlyList<WorkflowLevelDto>>> SaveWorkflowLevelsAsync(int workflowId, IReadOnlyList<WorkflowLevelDto> levels, long userId, CancellationToken cancellationToken)
    {
        if (levels.Count == 0)
        {
            return new ApiResponse<IReadOnlyList<WorkflowLevelDto>>(false, "At least one approval level is required.");
        }

        var saved = await workflowRepository.SaveWorkflowLevelsAsync(workflowId, levels, userId, cancellationToken);
        return new ApiResponse<IReadOnlyList<WorkflowLevelDto>>(true, "Workflow levels saved successfully.", saved);
    }

    public async Task<ApiResponse<IReadOnlyList<WorkflowOfficerMappingDto>>> GetOfficerMappingsAsync(int workflowId, CancellationToken cancellationToken)
    {
        var mappings = await workflowRepository.GetOfficerMappingsAsync(workflowId, cancellationToken);
        return new ApiResponse<IReadOnlyList<WorkflowOfficerMappingDto>>(true, "Officer mappings retrieved successfully.", mappings);
    }

    public async Task<ApiResponse<WorkflowOfficerMappingDto>> SaveOfficerMappingAsync(SaveOfficerMappingRequest request, long userId, CancellationToken cancellationToken)
    {
        if (request.WorkflowId <= 0 || request.WorkflowLevelId <= 0 || request.EmployeeId <= 0 || request.ApproverUserId <= 0)
        {
            return new ApiResponse<WorkflowOfficerMappingDto>(false, "Valid workflow, level, employee, and approver are required.");
        }

        var saved = await workflowRepository.SaveOfficerMappingAsync(request, userId, cancellationToken);
        return new ApiResponse<WorkflowOfficerMappingDto>(true, "Officer mapping saved successfully.", saved);
    }

    public async Task<ApiResponse<WorkflowMasterDataResponse>> GetWorkflowMastersAsync(CancellationToken cancellationToken)
    {
        var masters = await workflowRepository.GetWorkflowMastersAsync(cancellationToken);
        return new ApiResponse<WorkflowMasterDataResponse>(true, "Workflow masters retrieved successfully.", masters);
    }

    public async Task<ApiResponse<OfficerMappingEmployeeListResponse>> GetCompletedEmployeesForMappingAsync(
        int page, 
        int pageSize, 
        string? search, 
        long? departmentId, 
        long? designationId, 
        string? mappingStatus, 
        CancellationToken cancellationToken)
    {
        try
        {
            var data = await workflowRepository.GetCompletedEmployeesForMappingAsync(
                page, pageSize, search, departmentId, designationId, mappingStatus, cancellationToken);
            return new ApiResponse<OfficerMappingEmployeeListResponse>(true, "100% completed profile employees loaded successfully.", data);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching 100% completed profile employees for officer mapping.");
            return new ApiResponse<OfficerMappingEmployeeListResponse>(false, "An error occurred while loading employees. Please try again.");
        }
    }

    public async Task<ApiResponse<IReadOnlyList<OfficerSearchDto>>> SearchOfficersAsync(
        string employeeType, 
        string? query, 
        int limit, 
        long? excludeEmployeeId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(employeeType))
            {
                return new ApiResponse<IReadOnlyList<OfficerSearchDto>>(false, "Employee type is required (Contractual or Government Officer).");
            }

            var officers = await workflowRepository.SearchOfficersAsync(employeeType, query, limit, excludeEmployeeId, cancellationToken);
            return new ApiResponse<IReadOnlyList<OfficerSearchDto>>(true, "Officers retrieved successfully.", officers);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error searching officers for type {EmployeeType} with query {Query}.", employeeType, query);
            return new ApiResponse<IReadOnlyList<OfficerSearchDto>>(false, "An error occurred while searching officers. Please try again.");
        }
    }

    public async Task<ApiResponse<EmployeeOfficerMappingDetailDto>> GetEmployeeOfficerMappingDetailAsync(
        long employeeId, 
        CancellationToken cancellationToken)
    {
        try
        {
            if (employeeId <= 0)
            {
                return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "Invalid employee ID specified.");
            }

            var detail = await workflowRepository.GetEmployeeOfficerMappingDetailAsync(employeeId, cancellationToken);
            if (detail is null)
            {
                return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "Employee not found.");
            }

            return new ApiResponse<EmployeeOfficerMappingDetailDto>(true, "Employee officer mapping retrieved successfully.", detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching mapping details for employee {EmployeeId}.", employeeId);
            return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "An error occurred while retrieving mapping details.");
        }
    }

    public async Task<ApiResponse<EmployeeOfficerMappingDetailDto>> SaveEmployeeOfficerMappingAsync(
        SaveEmployeeOfficerMappingRequest request, 
        long userId, 
        CancellationToken cancellationToken)
    {
        try
        {
            if (request.EmployeeId <= 0)
            {
                return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "Employee ID is required.");
            }

            if (request.WorkflowId <= 0)
            {
                return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "Please select a valid workflow.");
            }

            // 1. Verify employee has 100% profile completion
            var is100 = await workflowRepository.IsEmployeeProfile100PercentAsync(request.EmployeeId, cancellationToken);
            if (!is100)
            {
                return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "Officer mapping can only be assigned to employees with 100% completed profiles.");
            }

            // 2. Verify workflow exists and is active
            var wf = await workflowRepository.GetWorkflowByIdAsync(request.WorkflowId, cancellationToken);
            if (wf is null || !wf.IsActive)
            {
                return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "The selected workflow does not exist or is inactive.");
            }

            // 3. Verify workflow levels
            var configuredLevels = await workflowRepository.GetWorkflowLevelsAsync(request.WorkflowId, cancellationToken);
            if (configuredLevels.Count == 0)
            {
                return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "The selected workflow has no configured approval levels.");
            }

            var assignmentMap = request.LevelAssignments
                .GroupBy(a => a.WorkflowLevelId)
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var lvl in configuredLevels)
            {
                if (!assignmentMap.TryGetValue(lvl.WorkflowLevelId, out var assignment) || assignment.ApproverRecordId <= 0)
                {
                    if (lvl.IsMandatory)
                    {
                        return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, $"Officer assignment is required for mandatory level '{lvl.LevelCode} - {lvl.LevelName}'.");
                    }
                }
            }

            // 3.5. Disallow self-assignment: an employee cannot be their own reporting officer or approver
            foreach (var assignment in request.LevelAssignments)
            {
                if (assignment.ApproverRecordId > 0)
                {
                    var isSelf = await workflowRepository.IsSelfOfficerAsync(request.EmployeeId, assignment.ApproverType, assignment.ApproverRecordId, cancellationToken);
                    if (isSelf)
                    {
                        return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "An employee cannot be mapped as their own reporting officer or approver.");
                    }
                }
            }

            // 4. Verify each assigned officer exists in source table
            foreach (var assignment in request.LevelAssignments)
            {
                if (assignment.ApproverRecordId > 0)
                {
                    var exists = await workflowRepository.DoesOfficerExistAsync(assignment.ApproverType, assignment.ApproverRecordId, cancellationToken);
                    if (!exists)
                    {
                        var sourceName = assignment.ApproverType.ToUpperInvariant().Contains("GOV") ? "Government Officer (official_master)" : "Contractual (employee_master)";
                        return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, $"Selected officer with ID {assignment.ApproverRecordId} was not found in {sourceName}.");
                    }
                }
            }

            // 5. Save mapping in repository transaction
            var saved = await workflowRepository.SaveEmployeeOfficerMappingAsync(request, userId, cancellationToken);
            return new ApiResponse<EmployeeOfficerMappingDetailDto>(true, "Employee officer mapping saved successfully.", saved);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error saving officer mapping for employee {EmployeeId} in workflow {WorkflowId}.", request.EmployeeId, request.WorkflowId);
            return new ApiResponse<EmployeeOfficerMappingDetailDto>(false, "An error occurred while saving the officer mapping. Please try again.");
        }
    }
}
