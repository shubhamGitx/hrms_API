using HRMSAPI.MODEL.Workflow;

namespace HRMSAPI.DAL.Workflow;

public interface IWorkflowRepository
{
    Task<IReadOnlyList<WorkflowMasterDto>> GetWorkflowsAsync(string? moduleCode, string? status, CancellationToken cancellationToken);
    Task<WorkflowMasterDto?> GetWorkflowByIdAsync(int workflowId, CancellationToken cancellationToken);
    Task<WorkflowMasterDto> CreateWorkflowAsync(CreateWorkflowRequest request, long createdBy, CancellationToken cancellationToken);
    Task<WorkflowMasterDto> UpdateWorkflowAsync(UpdateWorkflowRequest request, long updatedBy, CancellationToken cancellationToken);
    Task<bool> PublishWorkflowAsync(int workflowId, long publishedBy, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkflowLevelDto>> GetWorkflowLevelsAsync(int workflowId, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkflowLevelDto>> SaveWorkflowLevelsAsync(int workflowId, IReadOnlyList<WorkflowLevelDto> levels, long userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkflowOfficerMappingDto>> GetOfficerMappingsAsync(int workflowId, CancellationToken cancellationToken);
    Task<WorkflowOfficerMappingDto> SaveOfficerMappingAsync(SaveOfficerMappingRequest request, long userId, CancellationToken cancellationToken);
    Task<WorkflowMasterDataResponse> GetWorkflowMastersAsync(CancellationToken cancellationToken);

    Task<OfficerMappingEmployeeListResponse> GetCompletedEmployeesForMappingAsync(int page, int pageSize, string? search, long? departmentId, long? designationId, string? mappingStatus, CancellationToken cancellationToken);
    Task<IReadOnlyList<OfficerSearchDto>> SearchOfficersAsync(string employeeType, string? query, int limit, long? excludeEmployeeId, CancellationToken cancellationToken);
    Task<EmployeeOfficerMappingDetailDto?> GetEmployeeOfficerMappingDetailAsync(long employeeId, CancellationToken cancellationToken);
    Task<EmployeeOfficerMappingDetailDto> SaveEmployeeOfficerMappingAsync(SaveEmployeeOfficerMappingRequest request, long userId, CancellationToken cancellationToken);
    Task<bool> IsEmployeeProfile100PercentAsync(long employeeId, CancellationToken cancellationToken);
    Task<bool> DoesOfficerExistAsync(string employeeType, long recordId, CancellationToken cancellationToken);
    Task<bool> IsSelfOfficerAsync(long employeeId, string approverType, long approverRecordId, CancellationToken cancellationToken);
}
