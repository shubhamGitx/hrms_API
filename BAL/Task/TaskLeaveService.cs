using System;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using HRMSAPI.AppCode;
using HRMSAPI.DAL.TaskModule;
using HRMSAPI.MODEL.Login;
using HRMSAPI.MODEL.TaskModule;

namespace HRMSAPI.BAL.TaskModule;

public sealed class TaskLeaveService(
    ITaskLeaveRepository taskLeaveRepository,
    PostgreSqlDataAccess dataAccess) : ITaskLeaveService
{
    public async Task<ApiResponse<TaskLeavePagedResponse>> GetAssignedLeavesAsync(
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
        CancellationToken cancellationToken)
    {
        var result = await taskLeaveRepository.GetAssignedLeavesAsync(
            officialId, employeeId, roleId, roleCode, search, status, fromDate, toDate, page, pageSize, cancellationToken);

        return new ApiResponse<TaskLeavePagedResponse>(true, "Assigned leave tasks retrieved successfully.", result);
    }

    public async Task<ApiResponse<TaskLeaveDetailDto>> GetTaskLeaveDetailAsync(
        long leaveId,
        long? officialId,
        long? employeeId,
        long? roleId,
        string? roleCode,
        CancellationToken cancellationToken)
    {
        if (leaveId <= 0)
        {
            return new ApiResponse<TaskLeaveDetailDto>(false, "Invalid leave ID.");
        }

        var detail = await taskLeaveRepository.GetTaskLeaveDetailAsync(
            leaveId, officialId, employeeId, roleId, roleCode, cancellationToken);

        if (detail is null)
        {
            return new ApiResponse<TaskLeaveDetailDto>(false, "Leave application not found.");
        }

        return new ApiResponse<TaskLeaveDetailDto>(true, "Leave application details retrieved successfully.", detail);
    }

    public async Task<ApiResponse<TaskLeaveActionResult>> ProcessWorkflowActionAsync(
        long? officialId,
        long? employeeId,
        long? roleId,
        string? roleCode,
        string userId,
        TaskLeaveActionRequest request,
        CancellationToken cancellationToken)
    {
        if (request.LeaveId <= 0)
        {
            return new ApiResponse<TaskLeaveActionResult>(false, "Valid leave identification is required.");
        }

        var isSuperAdmin = string.Equals(roleCode, "SUP", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(roleCode, "SUPERADMIN", StringComparison.OrdinalIgnoreCase);

        long actorId = 0;
        string actorType = "GOVERNMENT";
        string actorName = userId;
        string? actorDesignation = null;

        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        if (officialId.HasValue && officialId.Value > 0)
        {
            actorId = officialId.Value;
            actorType = "GOVERNMENT";

            const string offSql = "SELECT official_name, designation FROM official.official_master WHERE official_id = @Id;";
            var off = await connection.QuerySingleOrDefaultAsync<(string official_name, string? designation)?>(
                new CommandDefinition(offSql, new { Id = actorId }, cancellationToken: cancellationToken));

            if (off.HasValue)
            {
                actorName = off.Value.official_name;
                actorDesignation = off.Value.designation;
            }
        }
        else if (employeeId.HasValue && employeeId.Value > 0)
        {
            actorId = employeeId.Value;
            actorType = "CONTRACTUAL";

            const string empSql = @"
                SELECT em.emp_name,
                       dm.designation_name
                FROM employee.employee_master em
                LEFT JOIN master.designation_master dm ON dm.designation_id = em.designation_id AND dm.lang_code = 1
                WHERE em.employee_id = @Id;
            ";

            var emp = await connection.QuerySingleOrDefaultAsync<(string emp_name, string? designation_name)?>(
                new CommandDefinition(empSql, new { Id = actorId }, cancellationToken: cancellationToken));

            if (emp.HasValue)
            {
                actorName = emp.Value.emp_name;
                actorDesignation = emp.Value.designation_name;
            }
        }
        else if (isSuperAdmin)
        {
            actorId = 1;
            actorType = "GOVERNMENT";
            actorName = string.IsNullOrWhiteSpace(userId) ? "Super Admin" : userId;
            actorDesignation = "State System Controller";
        }
        else
        {
            return new ApiResponse<TaskLeaveActionResult>(false, "Unable to determine acting user identity from authentication token.");
        }

        var result = await taskLeaveRepository.ProcessWorkflowActionAsync(
            request.LeaveId,
            actorId,
            actorType,
            actorName,
            actorDesignation,
            request.Action,
            request.Remarks,
            isSuperAdmin,
            cancellationToken);

        return result.Success
            ? new ApiResponse<TaskLeaveActionResult>(true, result.Message, result)
            : new ApiResponse<TaskLeaveActionResult>(false, result.Message, result);
    }
}
