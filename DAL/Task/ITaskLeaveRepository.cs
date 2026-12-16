using System;
using System.Threading;
using System.Threading.Tasks;
using HRMSAPI.MODEL.TaskModule;

namespace HRMSAPI.DAL.TaskModule;

public interface ITaskLeaveRepository
{
    Task<TaskLeavePagedResponse> GetAssignedLeavesAsync(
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

    Task<TaskLeaveDetailDto?> GetTaskLeaveDetailAsync(
        long leaveId,
        long? officialId,
        long? employeeId,
        long? roleId,
        string? roleCode,
        CancellationToken cancellationToken);

    Task<TaskLeaveActionResult> ProcessWorkflowActionAsync(
        long leaveId,
        long actorId,
        string actorType,
        string actorName,
        string? actorDesignation,
        string action,
        string? remarks,
        bool isSuperAdmin,
        CancellationToken cancellationToken);
}
