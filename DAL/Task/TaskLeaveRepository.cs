using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using HRMSAPI.AppCode;
using HRMSAPI.MODEL.TaskModule;

namespace HRMSAPI.DAL.TaskModule;

public sealed class TaskLeaveRepository(PostgreSqlDataAccess dataAccess) : ITaskLeaveRepository
{
    public async Task<TaskLeavePagedResponse> GetAssignedLeavesAsync(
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
        if (page <= 0) page = 1;
        if (pageSize <= 0) pageSize = 10;
        var offset = (page - 1) * pageSize;

        var isSuperAdmin = string.Equals(roleCode, "SUP", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(roleCode, "SUPERADMIN", StringComparison.OrdinalIgnoreCase);

        long actorId = 0;
        string actorType = "GOVERNMENT";
        if (officialId.HasValue && officialId.Value > 0)
        {
            actorId = officialId.Value;
            actorType = "GOVERNMENT";
        }
        else if (employeeId.HasValue && employeeId.Value > 0)
        {
            actorId = employeeId.Value;
            actorType = "CONTRACTUAL";
        }

        var filterStatus = string.IsNullOrWhiteSpace(status) || string.Equals(status, "ALL", StringComparison.OrdinalIgnoreCase)
            ? null
            : status.Trim().ToUpperInvariant();

        var searchTrim = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";

        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // Build base condition
        // If filterStatus is 'PENDING' or default:
        // Must be currently assigned to this user (or superadmin).
        // If filterStatus is not 'PENDING' (e.g. APPROVED, REJECTED, or ALL):
        // Can be currently assigned OR acted upon by this user in workflow history.
        var whereClause = @"
            WHERE 1=1
        ";

        if (filterStatus == "PENDING" || (filterStatus == null && !isSuperAdmin))
        {
            if (!isSuperAdmin)
            {
                whereClause += @"
                    AND l.leave_status = 'PENDING'
                    AND (
                        (l.current_approver_id = @ActorId AND UPPER(COALESCE(l.current_approver_type, 'GOVERNMENT')) IN (@TypeAbbr, @TypeFull))
                    )
                ";
            }
            else if (filterStatus == "PENDING")
            {
                whereClause += " AND l.leave_status = 'PENDING' ";
            }
        }
        else
        {
            if (!isSuperAdmin)
            {
                whereClause += @"
                    AND (
                        (l.current_approver_id = @ActorId AND UPPER(COALESCE(l.current_approver_type, 'GOVERNMENT')) IN (@TypeAbbr, @TypeFull))
                        OR EXISTS (
                            SELECT 1 FROM workflow.workflow_action_leave wal 
                            WHERE wal.workflow_instance_ref = l.leave_id 
                              AND wal.action_by = @ActorId 
                              AND UPPER(COALESCE(wal.action_by_type, 'GOVERNMENT')) IN (@TypeAbbr, @TypeFull)
                        )
                    )
                ";
            }

            if (!string.IsNullOrWhiteSpace(filterStatus))
            {
                whereClause += " AND l.leave_status = @FilterStatus ";
            }
        }

        if (fromDate.HasValue)
        {
            whereClause += " AND l.from_date >= @FromDate ";
        }

        if (toDate.HasValue)
        {
            whereClause += " AND l.to_date <= @ToDate ";
        }

        if (!string.IsNullOrWhiteSpace(searchTrim))
        {
            whereClause += @"
                AND (
                    em.emp_code ILIKE @Search
                    OR em.emp_name ILIKE @Search
                    OR l.leave_type_code ILIKE @Search
                    OR CAST(l.leave_id AS text) ILIKE @Search
                )
            ";
        }

        var countSql = $@"
            SELECT COUNT(*) 
            FROM leave.employee_leave l
            JOIN employee.employee_master em ON em.employee_id = l.employee_id
            {whereClause};
        ";

        var queryParams = new
        {
            ActorId = actorId,
            TypeAbbr = actorType == "CONTRACTUAL" ? "C" : "G",
            TypeFull = actorType,
            FilterStatus = filterStatus,
            FromDate = fromDate?.Date,
            ToDate = toDate?.Date,
            Search = searchTrim,
            Offset = offset,
            PageSize = pageSize
        };

        var totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, queryParams, cancellationToken: cancellationToken));

        var selectSql = $@"
            SELECT 
                l.leave_id AS LeaveId,
                CONCAT('LV-', EXTRACT(YEAR FROM l.applied_date), '-', LPAD(l.leave_id::text, 6, '0')) AS ApplicationNo,
                l.employee_id AS EmployeeId,
                COALESCE(em.emp_code, '') AS EmployeeCode,
                COALESCE(em.emp_name, '') AS EmployeeName,
                dm.designation_name AS DesignationName,
                dep.department_name AS DepartmentName,
                off.office_name AS OfficeName,
                l.leave_type_id AS LeaveTypeId,
                l.leave_type_code AS LeaveTypeCode,
                COALESCE(l.reason, lrm.reason_name, '') AS LeaveReason,
                l.from_date AS FromDate,
                l.to_date AS ToDate,
                l.total_days AS TotalDays,
                l.is_half_day AS IsHalfDay,
                COALESCE(l.station_leave_required, false) AS StationLeaveRequired,
                l.applied_date AS AppliedDate,
                l.workflow_id AS WorkflowId,
                wm.workflow_name AS WorkflowName,
                l.current_workflow_level_id AS CurrentWorkflowLevelId,
                COALESCE(l.current_level_no, 1) AS CurrentLevelNo,
                COALESCE(wl.level_name, CONCAT('Level ', COALESCE(l.current_level_no, 1))) AS CurrentLevelName,
                l.current_approver_id AS CurrentApproverId,
                l.current_approver_type AS CurrentApproverType,
                l.leave_status AS LeaveStatus,
                l.latest_remarks AS LatestRemarks,
                CASE WHEN COALESCE(wl.allow_forward, 1) = 1 THEN true ELSE false END AS AllowForward,
                CASE WHEN COALESCE(wl.allow_reject, 1) = 1 THEN true ELSE false END AS AllowReject,
                CASE WHEN COALESCE(wl.allow_approve, 0) = 1 THEN true ELSE false END AS AllowApprove
            FROM leave.employee_leave l
            JOIN employee.employee_master em ON em.employee_id = l.employee_id
            LEFT JOIN master.leave_reason_master lrm ON lrm.id = l.leave_reason_id
            LEFT JOIN master.designation_master dm ON dm.designation_id = em.designation_id AND dm.lang_code = 1
            LEFT JOIN master.department_master dep ON dep.department_id = em.department_id AND dep.lang_code = 1
            LEFT JOIN master.office_master off ON off.office_id = em.office_id AND off.lang_code = 1
            LEFT JOIN workflow.workflow_master wm ON wm.workflow_id = l.workflow_id
            LEFT JOIN workflow.workflow_level wl ON wl.workflow_level_id = l.current_workflow_level_id
            {whereClause}
            ORDER BY l.applied_date DESC, l.leave_id DESC
            LIMIT @PageSize OFFSET @Offset;
        ";

        var items = (await connection.QueryAsync<TaskLeaveListItemDto>(
            new CommandDefinition(selectSql, queryParams, cancellationToken: cancellationToken))).AsList();

        // Check if current level is the terminal/final level and get next level info
        foreach (var item in items)
        {
            if (item.WorkflowId.HasValue && item.WorkflowId.Value > 0)
            {
                const string nextLevelSql = @"
                    SELECT workflow_level_id, level_no, level_name 
                    FROM workflow.workflow_level 
                    WHERE workflow_id = @WorkflowId AND level_no > @CurrentLevelNo
                    ORDER BY level_no ASC
                    LIMIT 1;
                ";
                var nextLevel = await connection.QuerySingleOrDefaultAsync<(int workflow_level_id, int level_no, string level_name)?>(
                    new CommandDefinition(nextLevelSql, new { WorkflowId = item.WorkflowId.Value, CurrentLevelNo = item.CurrentLevelNo }, cancellationToken: cancellationToken));

                if (!nextLevel.HasValue)
                {
                    item.IsFinalLevel = true;
                    item.AllowApprove = true;
                    item.AllowForward = false;
                }
                else
                {
                    item.IsFinalLevel = false;
                    item.NextLevelNo = nextLevel.Value.level_no;
                    item.NextLevelName = nextLevel.Value.level_name;
                }
            }
            else
            {
                // Fallback for unlinked workflows
                item.IsFinalLevel = true;
                item.AllowApprove = true;
                item.AllowForward = false;
            }
        }

        return new TaskLeavePagedResponse
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<TaskLeaveDetailDto?> GetTaskLeaveDetailAsync(
        long leaveId,
        long? officialId,
        long? employeeId,
        long? roleId,
        string? roleCode,
        CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            SELECT 
                l.leave_id AS LeaveId,
                CONCAT('LV-', EXTRACT(YEAR FROM l.applied_date), '-', LPAD(l.leave_id::text, 6, '0')) AS ApplicationNo,
                l.employee_id AS EmployeeId,
                COALESCE(em.emp_code, '') AS EmployeeCode,
                COALESCE(em.emp_name, '') AS EmployeeName,
                dm.designation_name AS DesignationName,
                dep.department_name AS DepartmentName,
                off.office_name AS OfficeName,
                l.leave_type_id AS LeaveTypeId,
                l.leave_type_code AS LeaveTypeCode,
                COALESCE(l.reason, lrm.reason_name, '') AS LeaveReason,
                l.from_date AS FromDate,
                l.to_date AS ToDate,
                l.total_days AS TotalDays,
                l.is_half_day AS IsHalfDay,
                COALESCE(l.station_leave_required, false) AS StationLeaveRequired,
                l.applied_date AS AppliedDate,
                l.workflow_id AS WorkflowId,
                wm.workflow_name AS WorkflowName,
                l.current_workflow_level_id AS CurrentWorkflowLevelId,
                COALESCE(l.current_level_no, 1) AS CurrentLevelNo,
                COALESCE(wl.level_name, CONCAT('Level ', COALESCE(l.current_level_no, 1))) AS CurrentLevelName,
                l.current_approver_id AS CurrentApproverId,
                l.current_approver_type AS CurrentApproverType,
                l.leave_status AS LeaveStatus,
                l.latest_remarks AS LatestRemarks,
                CASE WHEN COALESCE(wl.allow_forward, 1) = 1 THEN true ELSE false END AS AllowForward,
                CASE WHEN COALESCE(wl.allow_reject, 1) = 1 THEN true ELSE false END AS AllowReject,
                CASE WHEN COALESCE(wl.allow_approve, 0) = 1 THEN true ELSE false END AS AllowApprove
            FROM leave.employee_leave l
            JOIN employee.employee_master em ON em.employee_id = l.employee_id
            LEFT JOIN master.leave_reason_master lrm ON lrm.id = l.leave_reason_id
            LEFT JOIN master.designation_master dm ON dm.designation_id = em.designation_id AND dm.lang_code = 1
            LEFT JOIN master.department_master dep ON dep.department_id = em.department_id AND dep.lang_code = 1
            LEFT JOIN master.office_master off ON off.office_id = em.office_id AND off.lang_code = 1
            LEFT JOIN workflow.workflow_master wm ON wm.workflow_id = l.workflow_id
            LEFT JOIN workflow.workflow_level wl ON wl.workflow_level_id = l.current_workflow_level_id
            WHERE l.leave_id = @LeaveId;
        ";

        var leave = await connection.QuerySingleOrDefaultAsync<TaskLeaveListItemDto>(
            new CommandDefinition(sql, new { LeaveId = leaveId }, cancellationToken: cancellationToken));

        if (leave is null) return null;

        // Terminal level check
        if (leave.WorkflowId.HasValue && leave.WorkflowId.Value > 0)
        {
            const string nextLevelSql = @"
                SELECT workflow_level_id, level_no, level_name 
                FROM workflow.workflow_level 
                WHERE workflow_id = @WorkflowId AND level_no > @CurrentLevelNo
                ORDER BY level_no ASC
                LIMIT 1;
            ";
            var nextLevel = await connection.QuerySingleOrDefaultAsync<(int workflow_level_id, int level_no, string level_name)?>(
                new CommandDefinition(nextLevelSql, new { WorkflowId = leave.WorkflowId.Value, CurrentLevelNo = leave.CurrentLevelNo }, cancellationToken: cancellationToken));

            if (!nextLevel.HasValue)
            {
                leave.IsFinalLevel = true;
                leave.AllowApprove = true;
                leave.AllowForward = false;
            }
            else
            {
                leave.IsFinalLevel = false;
                leave.NextLevelNo = nextLevel.Value.level_no;
                leave.NextLevelName = nextLevel.Value.level_name;
            }
        }
        else
        {
            leave.IsFinalLevel = true;
            leave.AllowApprove = true;
            leave.AllowForward = false;
        }

        // Audit History from workflow.workflow_action_leave
        const string historySql = @"
            SELECT 
                wal.action_id AS ActionId,
                wal.workflow_instance_ref AS WorkflowInstanceRef,
                wal.workflow_id AS WorkflowId,
                wal.current_level_id AS LevelId,
                wal.current_level_no AS LevelNo,
                wal.level_name AS LevelName,
                wal.action_by AS ActionBy,
                wal.action_by_name AS ActionByName,
                wal.action_by_designation AS ActionByDesignation,
                wal.action_by_type AS ActionByType,
                wal.action_type AS ActionType,
                wal.previous_status AS PreviousStatus,
                wal.new_status AS NewStatus,
                wal.action_remarks AS ActionRemarks,
                wal.next_to_level_id AS NextToLevelId,
                wal.next_to_user_id AS NextToUserId,
                wal.action_date AS ActionDate
            FROM workflow.workflow_action_leave wal
            WHERE wal.workflow_instance_ref = @LeaveId
            ORDER BY wal.action_id ASC;
        ";

        var history = (await connection.QueryAsync<WorkflowActionHistoryDto>(
            new CommandDefinition(historySql, new { LeaveId = leaveId }, cancellationToken: cancellationToken))).AsList();

        // Get applicant balance for this leave type
        const string balSql = @"
            SELECT current_balance, pending_applied, consumed_approved
            FROM leave.employee_leave_balance
            WHERE employee_id = @EmployeeId AND leave_type_id = @LeaveTypeId
            ORDER BY balance_id DESC
            LIMIT 1;
        ";

        var bal = await connection.QuerySingleOrDefaultAsync<(decimal current_balance, decimal pending_applied, decimal consumed_approved)?>(
            new CommandDefinition(balSql, new { EmployeeId = leave.EmployeeId, LeaveTypeId = leave.LeaveTypeId }, cancellationToken: cancellationToken));

        return new TaskLeaveDetailDto
        {
            Leave = leave,
            AuditHistory = history,
            AvailableBalance = bal?.current_balance ?? 0m,
            PendingBalance = bal?.pending_applied ?? 0m,
            ConsumedBalance = bal?.consumed_approved ?? 0m
        };
    }

    public async Task<TaskLeaveActionResult> ProcessWorkflowActionAsync(
        long leaveId,
        long actorId,
        string actorType,
        string actorName,
        string? actorDesignation,
        string action,
        string? remarks,
        bool isSuperAdmin,
        CancellationToken cancellationToken)
    {
        var actionUpper = action?.Trim().ToUpperInvariant() ?? string.Empty;
        if (actionUpper != "FORWARD" && actionUpper != "APPROVE" && actionUpper != "REJECT")
        {
            return new TaskLeaveActionResult { Success = false, Message = "Action must be FORWARD, APPROVE, or REJECT." };
        }

        if (actionUpper == "REJECT" && string.IsNullOrWhiteSpace(remarks))
        {
            return new TaskLeaveActionResult { Success = false, Message = "Rejection remarks are mandatory." };
        }

        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            // 1. Lock and validate leave application
            const string lockLeaveSql = @"
                SELECT 
                    leave_id, employee_id, leave_type_id, leave_status, total_days, financial_year,
                    workflow_id, current_workflow_level_id, current_level_no, current_approver_id, current_approver_type
                FROM leave.employee_leave
                WHERE leave_id = @LeaveId
                FOR UPDATE;
            ";

            var leaveRow = await connection.QuerySingleOrDefaultAsync<(
                long leave_id, long employee_id, long leave_type_id, string leave_status, decimal total_days, string financial_year,
                int? workflow_id, int? current_workflow_level_id, int? current_level_no, long? current_approver_id, string? current_approver_type)?>(
                new CommandDefinition(lockLeaveSql, new { LeaveId = leaveId }, transaction, cancellationToken: cancellationToken));

            if (!leaveRow.HasValue)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new TaskLeaveActionResult { Success = false, Message = "Leave application not found." };
            }

            var leave = leaveRow.Value;

            if (!string.Equals(leave.leave_status, "PENDING", StringComparison.OrdinalIgnoreCase))
            {
                await transaction.RollbackAsync(cancellationToken);
                return new TaskLeaveActionResult
                {
                    Success = false,
                    Message = $"Leave application is already {leave.leave_status} and cannot be processed.",
                    LeaveId = leaveId,
                    NewStatus = leave.leave_status
                };
            }

            // 2. Strict approver authorization check
            if (!isSuperAdmin)
            {
                var normActorType = string.Equals(actorType, "CONTRACTUAL", StringComparison.OrdinalIgnoreCase) || string.Equals(actorType, "C", StringComparison.OrdinalIgnoreCase)
                    ? "CONTRACTUAL" : "GOVERNMENT";

                var normApproverType = string.Equals(leave.current_approver_type, "CONTRACTUAL", StringComparison.OrdinalIgnoreCase) || string.Equals(leave.current_approver_type, "C", StringComparison.OrdinalIgnoreCase)
                    ? "CONTRACTUAL" : "GOVERNMENT";

                if (leave.current_approver_id != actorId || normApproverType != normActorType)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new TaskLeaveActionResult
                    {
                        Success = false,
                        Message = $"Unauthorized: You are not the assigned approver for this leave application at Level {leave.current_level_no ?? 1}."
                    };
                }
            }

            var currentLevelNo = leave.current_level_no ?? 1;
            var workflowId = leave.workflow_id ?? 0;

            // 3. Resolve Current Level Info
            const string currLevelSql = @"
                SELECT workflow_level_id, level_no, level_name,
                       CASE WHEN allow_forward = 1 THEN true ELSE false END AS allow_forward,
                       CASE WHEN allow_reject = 1 THEN true ELSE false END AS allow_reject,
                       CASE WHEN allow_approve = 1 THEN true ELSE false END AS allow_approve
                FROM workflow.workflow_level
                WHERE workflow_id = @WorkflowId AND level_no = @LevelNo
                LIMIT 1;
            ";

            var currLevel = await connection.QuerySingleOrDefaultAsync<(
                int workflow_level_id, int level_no, string level_name, bool allow_forward, bool allow_reject, bool allow_approve)?>(
                new CommandDefinition(currLevelSql, new { WorkflowId = workflowId, LevelNo = currentLevelNo }, transaction, cancellationToken: cancellationToken));

            var currLevelName = currLevel?.level_name ?? $"Level {currentLevelNo}";
            var currLevelId = currLevel?.workflow_level_id ?? leave.current_workflow_level_id;

            // Check if a next level exists
            const string nextLevelSql = @"
                SELECT workflow_level_id, level_no, level_name, approver_type, approver_user_id
                FROM workflow.workflow_level
                WHERE workflow_id = @WorkflowId AND level_no > @CurrentLevelNo
                ORDER BY level_no ASC
                LIMIT 1;
            ";

            var nextLevel = await connection.QuerySingleOrDefaultAsync<(
                int workflow_level_id, int level_no, string level_name, string? approver_type, long? approver_user_id)?>(
                new CommandDefinition(nextLevelSql, new { WorkflowId = workflowId, CurrentLevelNo = currentLevelNo }, transaction, cancellationToken: cancellationToken));

            var isFinalLevel = !nextLevel.HasValue;

            // ==========================================
            // ACTION: REJECT
            // ==========================================
            if (actionUpper == "REJECT")
            {
                // Update main leave application
                const string updateRejectSql = @"
                    UPDATE leave.employee_leave
                    SET leave_status = 'REJECTED',
                        action_date = CURRENT_TIMESTAMP,
                        action_by_official_id = @ActorId,
                        rejection_reason = @Remarks,
                        latest_remarks = @Remarks,
                        is_completed = true,
                        updated_at = CURRENT_TIMESTAMP
                    WHERE leave_id = @LeaveId;
                ";

                await connection.ExecuteAsync(new CommandDefinition(
                    updateRejectSql,
                    new { LeaveId = leaveId, ActorId = actorId, Remarks = remarks!.Trim() },
                    transaction,
                    cancellationToken: cancellationToken));

                // Restore deducted balance (idempotent check)
                const string checkRefundSql = "SELECT 1 FROM leave.leave_balance_transaction WHERE leave_id = @LeaveId AND transaction_type = 'CREDIT';";
                var alreadyRefunded = await connection.ExecuteScalarAsync<int?>(
                    new CommandDefinition(checkRefundSql, new { LeaveId = leaveId }, transaction, cancellationToken: cancellationToken));

                if (!alreadyRefunded.HasValue)
                {
                    const string restoreBalSql = @"
                        UPDATE leave.employee_leave_balance
                        SET current_balance = current_balance + @TotalDays,
                            pending_applied = GREATEST(0.0, pending_applied - @TotalDays),
                            updated_at = CURRENT_TIMESTAMP
                        WHERE employee_id = @EmployeeId AND leave_type_id = @LeaveTypeId AND financial_year = @FinancialYear;
                    ";

                    await connection.ExecuteAsync(new CommandDefinition(
                        restoreBalSql,
                        new { TotalDays = leave.total_days, EmployeeId = leave.employee_id, LeaveTypeId = leave.leave_type_id, FinancialYear = leave.financial_year },
                        transaction,
                        cancellationToken: cancellationToken));

                    const string auditCreditSql = @"
                        INSERT INTO leave.leave_balance_transaction (
                            employee_id, leave_id, leave_type_id, transaction_type, days, transaction_date, remarks, created_by, financial_year
                        )
                        VALUES (
                            @EmployeeId, @LeaveId, @LeaveTypeId, 'CREDIT', @TotalDays, CURRENT_TIMESTAMP, @Remarks, @ActorId, @FinancialYear
                        );
                    ";

                    await connection.ExecuteAsync(new CommandDefinition(
                        auditCreditSql,
                        new
                        {
                            EmployeeId = leave.employee_id,
                            LeaveId = leaveId,
                            LeaveTypeId = leave.leave_type_id,
                            TotalDays = leave.total_days,
                            Remarks = $"Leave balance restored upon workflow rejection: {remarks.Trim()}",
                            ActorId = actorId,
                            FinancialYear = leave.financial_year
                        },
                        transaction,
                        cancellationToken: cancellationToken));
                }

                // Insert into workflow audit history
                const string insertActionSql = @"
                    INSERT INTO workflow.workflow_action_leave (
                        workflow_instance_ref, workflow_id, employee_id, current_level_id, current_level_no,
                        action_by, action_type, previous_status, new_status, action_remarks,
                        next_to_level_id, next_to_user_id, is_active, action_date, created_at,
                        action_by_name, action_by_designation, action_by_type, level_name
                    )
                    VALUES (
                        @LeaveId, @WorkflowId, @EmployeeId, @CurrentLevelId, @CurrentLevelNo,
                        @ActionBy, 'REJECT', 'PENDING', 'REJECTED', @Remarks,
                        NULL, NULL, 1, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP,
                        @ActionByName, @ActionByDesignation, @ActionByType, @LevelName
                    );
                ";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertActionSql,
                    new
                    {
                        LeaveId = leaveId,
                        WorkflowId = workflowId,
                        EmployeeId = leave.employee_id,
                        CurrentLevelId = currLevelId,
                        CurrentLevelNo = currentLevelNo,
                        ActionBy = actorId,
                        Remarks = remarks.Trim(),
                        ActionByName = actorName,
                        ActionByDesignation = actorDesignation,
                        ActionByType = actorType,
                        LevelName = currLevelName
                    },
                    transaction,
                    cancellationToken: cancellationToken));

                await transaction.CommitAsync(cancellationToken);

                return new TaskLeaveActionResult
                {
                    Success = true,
                    Message = $"Leave application rejected successfully. {leave.total_days} day(s) have been restored to the employee's balance.",
                    LeaveId = leaveId,
                    NewStatus = "REJECTED"
                };
            }

            // ==========================================
            // ACTION: FORWARD
            // ==========================================
            if (actionUpper == "FORWARD")
            {
                if (isFinalLevel)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new TaskLeaveActionResult
                    {
                        Success = false,
                        Message = "This application is already at the final approval level and cannot be forwarded further. Please Approve or Reject."
                    };
                }

                var nextLvl = nextLevel!.Value;

                // Discover assigned approver for next level:
                // 1) From employee officer mapping
                const string mapApproverSql = @"
                    SELECT approver_user_id, approver_type
                    FROM workflow.workflow_officer_mapping
                    WHERE employee_id = @EmployeeId AND workflow_id = @WorkflowId AND workflow_level_id = @WorkflowLevelId AND is_active = 1
                    LIMIT 1;
                ";

                var mappedApprover = await connection.QuerySingleOrDefaultAsync<(long approver_user_id, string approver_type)?>(
                    new CommandDefinition(mapApproverSql, new { EmployeeId = leave.employee_id, WorkflowId = workflowId, WorkflowLevelId = nextLvl.workflow_level_id }, transaction, cancellationToken: cancellationToken));

                long nextApproverId;
                string nextApproverType;

                if (mappedApprover.HasValue)
                {
                    nextApproverId = mappedApprover.Value.approver_user_id;
                    nextApproverType = string.Equals(mappedApprover.Value.approver_type, "C", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(mappedApprover.Value.approver_type, "CONTRACTUAL", StringComparison.OrdinalIgnoreCase)
                                       ? "CONTRACTUAL" : "GOVERNMENT";
                }
                else if (nextLvl.approver_user_id.HasValue && nextLvl.approver_user_id.Value > 0)
                {
                    nextApproverId = nextLvl.approver_user_id.Value;
                    nextApproverType = string.Equals(nextLvl.approver_type, "C", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(nextLvl.approver_type, "CONTRACTUAL", StringComparison.OrdinalIgnoreCase)
                                       ? "CONTRACTUAL" : "GOVERNMENT";
                }
                else
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new TaskLeaveActionResult
                    {
                        Success = false,
                        Message = $"Cannot forward: No officer mapped for next approval level '{nextLvl.level_name}' (Level {nextLvl.level_no}). Please configure officer mapping."
                    };
                }

                // Update main leave application
                const string updateForwardSql = @"
                    UPDATE leave.employee_leave
                    SET current_workflow_level_id = @NextLevelId,
                        current_level_no = @NextLevelNo,
                        current_approver_id = @NextApproverId,
                        current_approver_type = @NextApproverType,
                        latest_remarks = @Remarks,
                        updated_at = CURRENT_TIMESTAMP
                    WHERE leave_id = @LeaveId;
                ";

                await connection.ExecuteAsync(new CommandDefinition(
                    updateForwardSql,
                    new
                    {
                        NextLevelId = nextLvl.workflow_level_id,
                        NextLevelNo = nextLvl.level_no,
                        NextApproverId = nextApproverId,
                        NextApproverType = nextApproverType,
                        Remarks = string.IsNullOrWhiteSpace(remarks) ? "Forwarded to next level" : remarks.Trim(),
                        LeaveId = leaveId
                    },
                    transaction,
                    cancellationToken: cancellationToken));

                // Insert into workflow audit history
                const string insertActionSql = @"
                    INSERT INTO workflow.workflow_action_leave (
                        workflow_instance_ref, workflow_id, employee_id, current_level_id, current_level_no,
                        action_by, action_type, previous_status, new_status, action_remarks,
                        next_to_level_id, next_to_user_id, is_active, action_date, created_at,
                        action_by_name, action_by_designation, action_by_type, level_name
                    )
                    VALUES (
                        @LeaveId, @WorkflowId, @EmployeeId, @CurrentLevelId, @CurrentLevelNo,
                        @ActionBy, 'FORWARD', 'PENDING', 'PENDING', @Remarks,
                        @NextLevelId, @NextUserId, 1, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP,
                        @ActionByName, @ActionByDesignation, @ActionByType, @LevelName
                    );
                ";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertActionSql,
                    new
                    {
                        LeaveId = leaveId,
                        WorkflowId = workflowId,
                        EmployeeId = leave.employee_id,
                        CurrentLevelId = currLevelId,
                        CurrentLevelNo = currentLevelNo,
                        ActionBy = actorId,
                        Remarks = string.IsNullOrWhiteSpace(remarks) ? "Forwarded to next level" : remarks.Trim(),
                        NextLevelId = nextLvl.workflow_level_id,
                        NextUserId = nextApproverId,
                        ActionByName = actorName,
                        ActionByDesignation = actorDesignation,
                        ActionByType = actorType,
                        LevelName = currLevelName
                    },
                    transaction,
                    cancellationToken: cancellationToken));

                await transaction.CommitAsync(cancellationToken);

                return new TaskLeaveActionResult
                {
                    Success = true,
                    Message = $"Leave application forwarded successfully to {nextLvl.level_name} (Level {nextLvl.level_no}).",
                    LeaveId = leaveId,
                    NewStatus = "PENDING",
                    NextLevelNo = nextLvl.level_no,
                    NextLevelName = nextLvl.level_name
                };
            }

            // ==========================================
            // ACTION: APPROVE
            // ==========================================
            if (actionUpper == "APPROVE")
            {
                // If there's a next level and current level doesn't allow direct final approve,
                // advise forwarding instead
                if (!isFinalLevel && (currLevel == null || !currLevel.Value.allow_approve))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new TaskLeaveActionResult
                    {
                        Success = false,
                        Message = "Direct approval is not permitted at this level. Please forward the application to the next level."
                    };
                }

                // Update main leave application
                const string updateApproveSql = @"
                    UPDATE leave.employee_leave
                    SET leave_status = 'APPROVED',
                        action_date = CURRENT_TIMESTAMP,
                        action_by_official_id = @ActorId,
                        latest_remarks = @Remarks,
                        is_completed = true,
                        updated_at = CURRENT_TIMESTAMP
                    WHERE leave_id = @LeaveId;
                ";

                await connection.ExecuteAsync(new CommandDefinition(
                    updateApproveSql,
                    new
                    {
                        LeaveId = leaveId,
                        ActorId = actorId,
                        Remarks = string.IsNullOrWhiteSpace(remarks) ? "Approved" : remarks.Trim()
                    },
                    transaction,
                    cancellationToken: cancellationToken));

                // Finalize employee balance: transfer pending_applied -> consumed_approved
                const string finalizeBalSql = @"
                    UPDATE leave.employee_leave_balance
                    SET pending_applied = GREATEST(0.0, pending_applied - @TotalDays),
                        consumed_approved = consumed_approved + @TotalDays,
                        updated_at = CURRENT_TIMESTAMP
                    WHERE employee_id = @EmployeeId AND leave_type_id = @LeaveTypeId AND financial_year = @FinancialYear;
                ";

                await connection.ExecuteAsync(new CommandDefinition(
                    finalizeBalSql,
                    new { TotalDays = leave.total_days, EmployeeId = leave.employee_id, LeaveTypeId = leave.leave_type_id, FinancialYear = leave.financial_year },
                    transaction,
                    cancellationToken: cancellationToken));

                // Insert into workflow audit history
                const string insertActionSql = @"
                    INSERT INTO workflow.workflow_action_leave (
                        workflow_instance_ref, workflow_id, employee_id, current_level_id, current_level_no,
                        action_by, action_type, previous_status, new_status, action_remarks,
                        next_to_level_id, next_to_user_id, is_active, action_date, created_at,
                        action_by_name, action_by_designation, action_by_type, level_name
                    )
                    VALUES (
                        @LeaveId, @WorkflowId, @EmployeeId, @CurrentLevelId, @CurrentLevelNo,
                        @ActionBy, 'APPROVE', 'PENDING', 'APPROVED', @Remarks,
                        NULL, NULL, 1, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP,
                        @ActionByName, @ActionByDesignation, @ActionByType, @LevelName
                    );
                ";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertActionSql,
                    new
                    {
                        LeaveId = leaveId,
                        WorkflowId = workflowId,
                        EmployeeId = leave.employee_id,
                        CurrentLevelId = currLevelId,
                        CurrentLevelNo = currentLevelNo,
                        ActionBy = actorId,
                        Remarks = string.IsNullOrWhiteSpace(remarks) ? "Approved" : remarks.Trim(),
                        ActionByName = actorName,
                        ActionByDesignation = actorDesignation,
                        ActionByType = actorType,
                        LevelName = currLevelName
                    },
                    transaction,
                    cancellationToken: cancellationToken));

                await transaction.CommitAsync(cancellationToken);

                return new TaskLeaveActionResult
                {
                    Success = true,
                    Message = "Leave application approved successfully.",
                    LeaveId = leaveId,
                    NewStatus = "APPROVED"
                };
            }

            await transaction.RollbackAsync(cancellationToken);
            return new TaskLeaveActionResult { Success = false, Message = "Invalid action." };
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new TaskLeaveActionResult
            {
                Success = false,
                Message = $"Transaction failed: {ex.Message}"
            };
        }
    }
}
