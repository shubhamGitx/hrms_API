using HRMSAPI.MODEL.Login;
using HRMSAPI.MODEL.Workflow;

namespace HRMSAPI.BAL.Workflow;

public interface IWorkflowService
{
    Task<ApiResponse<IReadOnlyList<WorkflowMasterDto>>> GetWorkflowsAsync(string? moduleCode, string? status, CancellationToken cancellationToken);
    Task<ApiResponse<WorkflowMasterDto>> GetWorkflowByIdAsync(int workflowId, CancellationToken cancellationToken);
    Task<ApiResponse<WorkflowMasterDto>> CreateWorkflowAsync(CreateWorkflowRequest request, long createdBy, CancellationToken cancellationToken);
    Task<ApiResponse<WorkflowMasterDto>> UpdateWorkflowAsync(int workflowId, UpdateWorkflowRequest request, long updatedBy, CancellationToken cancellationToken);
    Task<ApiResponse<bool>> PublishWorkflowAsync(int workflowId, long publishedBy, CancellationToken cancellationToken);
    Task<ApiResponse<IReadOnlyList<WorkflowLevelDto>>> GetWorkflowLevelsAsync(int workflowId, CancellationToken cancellationToken);
    Task<ApiResponse<IReadOnlyList<WorkflowLevelDto>>> SaveWorkflowLevelsAsync(int workflowId, IReadOnlyList<WorkflowLevelDto> levels, long userId, CancellationToken cancellationToken);
    Task<ApiResponse<IReadOnlyList<WorkflowOfficerMappingDto>>> GetOfficerMappingsAsync(int workflowId, CancellationToken cancellationToken);
    Task<ApiResponse<WorkflowOfficerMappingDto>> SaveOfficerMappingAsync(SaveOfficerMappingRequest request, long userId, CancellationToken cancellationToken);
    Task<ApiResponse<WorkflowMasterDataResponse>> GetWorkflowMastersAsync(CancellationToken cancellationToken);

    Task<ApiResponse<OfficerMappingEmployeeListResponse>> GetCompletedEmployeesForMappingAsync(int page, int pageSize, string? search, long? departmentId, long? designationId, string? mappingStatus, CancellationToken cancellationToken);
    Task<ApiResponse<IReadOnlyList<OfficerSearchDto>>> SearchOfficersAsync(string employeeType, string? query, int limit, long? excludeEmployeeId, CancellationToken cancellationToken);
    Task<ApiResponse<EmployeeOfficerMappingDetailDto>> GetEmployeeOfficerMappingDetailAsync(long employeeId, CancellationToken cancellationToken);
    Task<ApiResponse<EmployeeOfficerMappingDetailDto>> SaveEmployeeOfficerMappingAsync(SaveEmployeeOfficerMappingRequest request, long userId, CancellationToken cancellationToken);
}
