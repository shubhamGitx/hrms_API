using System;
using System.Threading;
using System.Threading.Tasks;
using HRMSAPI.MODEL.Login;
using HRMSAPI.MODEL.TaskModule;

namespace HRMSAPI.BAL.TaskModule;

public interface ITaskLeaveService
{
    Task<ApiResponse<TaskLeavePagedResponse>> GetAssignedLeavesAsync(
        long? officialId,
        long? employeeId,
        long? roleId,
        string? roleCode,
        string? search,
        string? status,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<ApiResponse<TaskLeaveDetailDto>> GetTaskLeaveDetailAsync(
        long leaveId,
        long? officialId,
        long? employeeId,
        long? roleId,
        string? roleCode,
        CancellationToken cancellationToken);

    Task<ApiResponse<TaskLeaveActionResult>> ProcessWorkflowActionAsync(
        long? officialId,
        long? employeeId,
        long? roleId,
        string? roleCode,
        string userId,
        TaskLeaveActionRequest request,
        CancellationToken cancellationToken);
}
