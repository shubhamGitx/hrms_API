using System.Data;
using Dapper;
using HRMSAPI.AppCode;
using HRMSAPI.MODEL.Workflow;

namespace HRMSAPI.DAL.Workflow;

public sealed class WorkflowRepository(PostgreSqlDataAccess dataAccess) : IWorkflowRepository
{
    public async Task<IReadOnlyList<WorkflowMasterDto>> GetWorkflowsAsync(string? moduleCode, string? status, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var sql = """
            SELECT 
                wm.workflow_id AS WorkflowId,
                wm.workflow_name AS WorkflowName,
                wm.workflow_description AS WorkflowDescription,
                wm.module_code AS ModuleCode,
                wm.department_id AS DepartmentId,
                COALESCE(dept.department_name, 'General Administration') AS DepartmentName,
                wm.effective_from AS EffectiveFrom,
                wm.effective_to AS EffectiveTo,
                wm.workflow_status AS WorkflowStatus,
                wm.version_no AS VersionNo,
                CASE WHEN wm.is_default = 1 THEN true ELSE false END AS IsDefault,
                wm.remarks AS Remarks,
                CASE WHEN wm.is_active = 1 THEN true ELSE false END AS IsActive,
                COALESCE(lvl_count.cnt, 0) AS TotalLevels,
                wm.created_at AS CreatedAt,
                wm.updated_at AS UpdatedAt
            FROM workflow.workflow_master wm
            LEFT JOIN master.department_master dept 
                ON dept.department_id = wm.department_id AND dept.lang_code = 1
            LEFT JOIN (
                SELECT workflow_id, COUNT(*) AS cnt 
                FROM workflow.workflow_level 
                GROUP BY workflow_id
            ) lvl_count ON lvl_count.workflow_id = wm.workflow_id
            WHERE wm.is_active = 1
              AND (@ModuleCode IS NULL OR UPPER(wm.module_code) = UPPER(@ModuleCode))
              AND (@Status IS NULL OR @Status = 'ALL' OR wm.workflow_status = @Status)
            ORDER BY wm.is_default DESC, wm.workflow_id DESC;
            """;

        var command = new CommandDefinition(
            sql, 
            new 
            { 
                ModuleCode = string.IsNullOrWhiteSpace(moduleCode) ? null : moduleCode.Trim(),
                Status = string.IsNullOrWhiteSpace(status) ? null : status.Trim()
            }, 
            cancellationToken: cancellationToken);

        var results = await connection.QueryAsync<WorkflowMasterDto>(command);
        return results.AsList();
    }

    public async Task<WorkflowMasterDto?> GetWorkflowByIdAsync(int workflowId, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT 
                wm.workflow_id AS WorkflowId,
                wm.workflow_name AS WorkflowName,
                wm.workflow_description AS WorkflowDescription,
                wm.module_code AS ModuleCode,
                wm.department_id AS DepartmentId,
                COALESCE(dept.department_name, 'General Administration') AS DepartmentName,
                wm.effective_from AS EffectiveFrom,
                wm.effective_to AS EffectiveTo,
                wm.workflow_status AS WorkflowStatus,
                wm.version_no AS VersionNo,
                CASE WHEN wm.is_default = 1 THEN true ELSE false END AS IsDefault,
                wm.remarks AS Remarks,
                CASE WHEN wm.is_active = 1 THEN true ELSE false END AS IsActive,
                COALESCE(lvl_count.cnt, 0) AS TotalLevels,
                wm.created_at AS CreatedAt,
                wm.updated_at AS UpdatedAt
            FROM workflow.workflow_master wm
            LEFT JOIN master.department_master dept 
                ON dept.department_id = wm.department_id AND dept.lang_code = 1
            LEFT JOIN (
                SELECT workflow_id, COUNT(*) AS cnt 
                FROM workflow.workflow_level 
                GROUP BY workflow_id
            ) lvl_count ON lvl_count.workflow_id = wm.workflow_id
            WHERE wm.workflow_id = @WorkflowId;
            """;

        var command = new CommandDefinition(sql, new { WorkflowId = workflowId }, cancellationToken: cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<WorkflowMasterDto>(command);
    }

    public async Task<WorkflowMasterDto> CreateWorkflowAsync(CreateWorkflowRequest request, long createdBy, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            if (request.IsDefault)
            {
                // Reset other default workflows in same department and module
                const string resetDefaultSql = """
                    UPDATE workflow.workflow_master
                    SET is_default = 0, updated_at = CURRENT_TIMESTAMP
                    WHERE module_code = @ModuleCode 
                      AND COALESCE(department_id, 0) = COALESCE(@DepartmentId, 0);
                    """;
                await connection.ExecuteAsync(new CommandDefinition(resetDefaultSql, new { request.ModuleCode, request.DepartmentId }, transaction, cancellationToken: cancellationToken));
            }

            const string insertSql = """
                INSERT INTO workflow.workflow_master (
                    workflow_name,
                    workflow_description,
                    module_code,
                    department_id,
                    effective_from,
                    effective_to,
                    workflow_status,
                    version_no,
                    is_default,
                    remarks,
                    created_by,
                    created_at,
                    is_active
                ) VALUES (
                    @WorkflowName,
                    @WorkflowDescription,
                    @ModuleCode,
                    @DepartmentId,
                    @EffectiveFrom,
                    @EffectiveTo,
                    @WorkflowStatus,
                    1,
                    @IsDefault,
                    @Remarks,
                    @CreatedBy,
                    CURRENT_TIMESTAMP,
                    1
                ) RETURNING workflow_id;
                """;

            var newId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                insertSql,
                new
                {
                    request.WorkflowName,
                    request.WorkflowDescription,
                    ModuleCode = request.ModuleCode.Trim().ToUpperInvariant(),
                    request.DepartmentId,
                    EffectiveFrom = request.EffectiveFrom.Date,
                    EffectiveTo = request.EffectiveTo?.Date,
                    WorkflowStatus = string.IsNullOrWhiteSpace(request.WorkflowStatus) ? "DRAFT" : request.WorkflowStatus.Trim().ToUpperInvariant(),
                    IsDefault = request.IsDefault ? 1 : 0,
                    request.Remarks,
                    CreatedBy = createdBy
                },
                transaction,
                cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);

            var created = await GetWorkflowByIdAsync(newId, cancellationToken);
            return created!;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<WorkflowMasterDto> UpdateWorkflowAsync(UpdateWorkflowRequest request, long updatedBy, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            if (request.IsDefault)
            {
                const string resetDefaultSql = """
                    UPDATE workflow.workflow_master
                    SET is_default = 0, updated_at = CURRENT_TIMESTAMP
                    WHERE module_code = @ModuleCode 
                      AND COALESCE(department_id, 0) = COALESCE(@DepartmentId, 0)
                      AND workflow_id != @WorkflowId;
                    """;
                await connection.ExecuteAsync(new CommandDefinition(resetDefaultSql, new { request.ModuleCode, request.DepartmentId, request.WorkflowId }, transaction, cancellationToken: cancellationToken));
            }

            const string updateSql = """
                UPDATE workflow.workflow_master
                SET workflow_name = @WorkflowName,
                    workflow_description = @WorkflowDescription,
                    module_code = @ModuleCode,
                    department_id = @DepartmentId,
                    effective_from = @EffectiveFrom,
                    effective_to = @EffectiveTo,
                    workflow_status = @WorkflowStatus,
                    is_default = @IsDefault,
                    remarks = @Remarks,
                    updated_by = @UpdatedBy,
                    updated_at = CURRENT_TIMESTAMP
                WHERE workflow_id = @WorkflowId;
                """;

            await connection.ExecuteAsync(new CommandDefinition(
                updateSql,
                new
                {
                    request.WorkflowName,
                    request.WorkflowDescription,
                    ModuleCode = request.ModuleCode.Trim().ToUpperInvariant(),
                    request.DepartmentId,
                    EffectiveFrom = request.EffectiveFrom.Date,
                    EffectiveTo = request.EffectiveTo?.Date,
                    WorkflowStatus = string.IsNullOrWhiteSpace(request.WorkflowStatus) ? "DRAFT" : request.WorkflowStatus.Trim().ToUpperInvariant(),
                    IsDefault = request.IsDefault ? 1 : 0,
                    request.Remarks,
                    UpdatedBy = updatedBy,
                    request.WorkflowId
                },
                transaction,
                cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);

            var updated = await GetWorkflowByIdAsync(request.WorkflowId, cancellationToken);
            return updated!;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> PublishWorkflowAsync(int workflowId, long publishedBy, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            UPDATE workflow.workflow_master
            SET workflow_status = 'PUBLISHED',
                published_by = @PublishedBy,
                published_at = CURRENT_TIMESTAMP,
                updated_at = CURRENT_TIMESTAMP
            WHERE workflow_id = @WorkflowId;
            """;

        var affected = await connection.ExecuteAsync(new CommandDefinition(sql, new { WorkflowId = workflowId, PublishedBy = publishedBy }, cancellationToken: cancellationToken));
        return affected > 0;
    }

    public async Task<IReadOnlyList<WorkflowLevelDto>> GetWorkflowLevelsAsync(int workflowId, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT 
                wl.workflow_level_id AS WorkflowLevelId,
                wl.workflow_id AS WorkflowId,
                wl.level_no AS LevelNo,
                wl.level_code AS LevelCode,
                wl.level_name AS LevelName,
                wl.approver_type AS ApproverType,
                wl.approver_role_id AS ApproverRoleId,
                urm.role_name AS ApproverRoleName,
                wl.approver_user_id AS ApproverUserId,
                om.official_name AS ApproverUserName,
                wl.approver_designation_id AS ApproverDesignationId,
                dm.designation_name AS ApproverDesignationName,
                wl.action_type AS ActionType,
                CASE WHEN wl.is_mandatory = 1 THEN true ELSE false END AS IsMandatory,
                wl.sla_days AS SlaDays,
                wl.escalation_days AS EscalationDays,
                CASE WHEN wl.allow_forward = 1 THEN true ELSE false END AS AllowForward,
                CASE WHEN wl.allow_return = 1 THEN true ELSE false END AS AllowReturn,
                CASE WHEN wl.allow_reject = 1 THEN true ELSE false END AS AllowReject,
                CASE WHEN wl.allow_approve = 1 THEN true ELSE false END AS AllowApprove,
                wl.display_order AS DisplayOrder,
                wl.level_status AS LevelStatus,
                wl.remarks AS Remarks
            FROM workflow.workflow_level wl
            LEFT JOIN master.user_role_master urm 
                ON urm.user_role_id = wl.approver_role_id AND urm.lang_code = 1
            LEFT JOIN master.designation_master dm 
                ON dm.designation_id = wl.approver_designation_id AND dm.lang_code = 1
            LEFT JOIN official.official_master om 
                ON om.official_id = wl.approver_user_id
            WHERE wl.workflow_id = @WorkflowId
            ORDER BY wl.level_no ASC;
            """;

        var command = new CommandDefinition(sql, new { WorkflowId = workflowId }, cancellationToken: cancellationToken);
        var results = await connection.QueryAsync<WorkflowLevelDto>(command);
        return results.AsList();
    }

    public async Task<IReadOnlyList<WorkflowLevelDto>> SaveWorkflowLevelsAsync(
        int workflowId, 
        IReadOnlyList<WorkflowLevelDto> levels, 
        long userId, 
        CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            // Delete existing levels for this workflow
            const string deleteSql = "DELETE FROM workflow.workflow_level WHERE workflow_id = @WorkflowId;";
            await connection.ExecuteAsync(new CommandDefinition(deleteSql, new { WorkflowId = workflowId }, transaction, cancellationToken: cancellationToken));

            const string insertSql = """
                INSERT INTO workflow.workflow_level (
                    workflow_id,
                    level_no,
                    level_code,
                    level_name,
                    approver_type,
                    approver_role_id,
                    approver_user_id,
                    approver_designation_id,
                    action_type,
                    is_mandatory,
                    sla_days,
                    escalation_days,
                    allow_forward,
                    allow_return,
                    allow_reject,
                    allow_approve,
                    display_order,
                    level_status,
                    remarks,
                    created_by,
                    created_at
                ) VALUES (
                    @WorkflowId,
                    @LevelNo,
                    @LevelCode,
                    @LevelName,
                    @ApproverType,
                    @ApproverRoleId,
                    @ApproverUserId,
                    @ApproverDesignationId,
                    @ActionType,
                    @IsMandatory,
                    @SlaDays,
                    @EscalationDays,
                    @AllowForward,
                    @AllowReturn,
                    @AllowReject,
                    @AllowApprove,
                    @DisplayOrder,
                    1,
                    @Remarks,
                    @CreatedBy,
                    CURRENT_TIMESTAMP
                );
                """;

            for (int i = 0; i < levels.Count; i++)
            {
                var lvl = levels[i];
                var levelNum = i + 1;

                await connection.ExecuteAsync(new CommandDefinition(
                    insertSql,
                    new
                    {
                        WorkflowId = workflowId,
                        LevelNo = levelNum,
                        LevelCode = string.IsNullOrWhiteSpace(lvl.LevelCode) ? $"L{levelNum}" : lvl.LevelCode.Trim(),
                        LevelName = lvl.LevelName.Trim(),
                        ApproverType = string.IsNullOrWhiteSpace(lvl.ApproverType) ? "ROLE" : lvl.ApproverType.Trim().ToUpperInvariant(),
                        lvl.ApproverRoleId,
                        lvl.ApproverUserId,
                        lvl.ApproverDesignationId,
                        ActionType = lvl.ActionType <= 0 ? (levelNum == levels.Count ? 1 : 3) : lvl.ActionType,
                        IsMandatory = lvl.IsMandatory ? 1 : 0,
                        SlaDays = lvl.SlaDays ?? 3,
                        lvl.EscalationDays,
                        AllowForward = lvl.AllowForward ? 1 : 0,
                        AllowReturn = lvl.AllowReturn ? 1 : 0,
                        AllowReject = lvl.AllowReject ? 1 : 0,
                        AllowApprove = lvl.AllowApprove ? 1 : 0,
                        DisplayOrder = levelNum,
                        lvl.Remarks,
                        CreatedBy = userId
                    },
                    transaction,
                    cancellationToken: cancellationToken));
            }

            // Update workflow updated_at
            const string touchWorkflowSql = "UPDATE workflow.workflow_master SET updated_at = CURRENT_TIMESTAMP WHERE workflow_id = @WorkflowId;";
            await connection.ExecuteAsync(new CommandDefinition(touchWorkflowSql, new { WorkflowId = workflowId }, transaction, cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);

            return await GetWorkflowLevelsAsync(workflowId, cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<WorkflowOfficerMappingDto>> GetOfficerMappingsAsync(int workflowId, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT 
                wom.officer_mapping_id AS OfficerMappingId,
                wom.workflow_id AS WorkflowId,
                wom.workflow_level_id AS WorkflowLevelId,
                wl.level_name AS LevelName,
                wom.employee_id AS EmployeeId,
                em.emp_name AS EmployeeName,
                COALESCE(em.emp_code, em.contract_no, '') AS EmployeeCode,
                wom.approver_user_id AS ApproverUserId,
                om.official_name AS ApproverUserName,
                wom.effective_from AS EffectiveFrom,
                wom.effective_to AS EffectiveTo,
                CASE WHEN wom.is_active = 1 THEN true ELSE false END AS IsActive
            FROM workflow.workflow_officer_mapping wom
            LEFT JOIN workflow.workflow_level wl ON wl.workflow_level_id = wom.workflow_level_id
            LEFT JOIN employee.employee_master em ON em.employee_id = wom.employee_id
            LEFT JOIN official.official_master om ON om.official_id = wom.approver_user_id
            WHERE wom.workflow_id = @WorkflowId
            ORDER BY wom.officer_mapping_id DESC;
            """;

        var command = new CommandDefinition(sql, new { WorkflowId = workflowId }, cancellationToken: cancellationToken);
        var results = await connection.QueryAsync<WorkflowOfficerMappingDto>(command);
        return results.AsList();
    }

    public async Task<WorkflowOfficerMappingDto> SaveOfficerMappingAsync(SaveOfficerMappingRequest request, long userId, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            INSERT INTO workflow.workflow_officer_mapping (
                workflow_id,
                workflow_level_id,
                employee_id,
                approver_user_id,
                effective_from,
                effective_to,
                is_active,
                created_by,
                created_at
            ) VALUES (
                @WorkflowId,
                @WorkflowLevelId,
                @EmployeeId,
                @ApproverUserId,
                @EffectiveFrom,
                @EffectiveTo,
                @IsActive,
                @CreatedBy,
                CURRENT_TIMESTAMP
            )
            ON CONFLICT (workflow_id, workflow_level_id, employee_id, is_active)
            DO UPDATE SET 
                approver_user_id = EXCLUDED.approver_user_id,
                effective_from = EXCLUDED.effective_from,
                effective_to = EXCLUDED.effective_to,
                updated_by = @CreatedBy,
                updated_at = CURRENT_TIMESTAMP
            RETURNING officer_mapping_id;
            """;

        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            sql,
            new
            {
                request.WorkflowId,
                request.WorkflowLevelId,
                request.EmployeeId,
                request.ApproverUserId,
                EffectiveFrom = request.EffectiveFrom.Date,
                EffectiveTo = request.EffectiveTo?.Date,
                IsActive = request.IsActive ? 1 : 0,
                CreatedBy = userId
            },
            cancellationToken: cancellationToken));

        var list = await GetOfficerMappingsAsync(request.WorkflowId, cancellationToken);
        return list.FirstOrDefault(m => m.OfficerMappingId == id) ?? new WorkflowOfficerMappingDto
        {
            OfficerMappingId = id,
            WorkflowId = request.WorkflowId,
            WorkflowLevelId = request.WorkflowLevelId,
            EmployeeId = request.EmployeeId,
            ApproverUserId = request.ApproverUserId,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            IsActive = request.IsActive
        };
    }

    public async Task<WorkflowMasterDataResponse> GetWorkflowMastersAsync(CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // 1. Departments
        const string deptSql = """
            SELECT department_id AS Id, department_name AS Name, department_code AS Code
            FROM master.department_master
            WHERE lang_code = 1 AND is_active = true
            ORDER BY department_name;
            """;
        var departments = (await connection.QueryAsync<WorkflowMasterOption>(new CommandDefinition(deptSql, cancellationToken: cancellationToken))).AsList();

        // 2. Roles
        const string roleSql = """
            SELECT user_role_id AS Id, role_name AS Name, role_code AS Code
            FROM master.user_role_master
            WHERE lang_code = 1 AND is_active = true
            ORDER BY user_role_id;
            """;
        var roles = (await connection.QueryAsync<WorkflowMasterOption>(new CommandDefinition(roleSql, cancellationToken: cancellationToken))).AsList();

        // 3. Designations
        const string desigSql = """
            SELECT designation_id AS Id, designation_name AS Name
            FROM master.designation_master
            WHERE lang_code = 1
            ORDER BY designation_name;
            """;
        var designations = (await connection.QueryAsync<WorkflowMasterOption>(new CommandDefinition(desigSql, cancellationToken: cancellationToken))).AsList();

        // 4. Officials
        const string offSql = """
            SELECT official_id AS Id, official_name AS Name
            FROM official.official_master
            ORDER BY official_name;
            """;
        var officials = (await connection.QueryAsync<WorkflowMasterOption>(new CommandDefinition(offSql, cancellationToken: cancellationToken))).AsList();

        var modules = new List<WorkflowMasterOption>
        {
            new() { Id = "LEAVE", Name = "Leave Management", Code = "LEAVE" },
            new() { Id = "ATTENDANCE", Name = "Attendance Regularization", Code = "ATTENDANCE" },
            new() { Id = "TOUR", Name = "Official Tour Request", Code = "TOUR" }
        };

        return new WorkflowMasterDataResponse
        {
            Modules = modules,
            Departments = departments,
            Roles = roles,
            Designations = designations,
            Officials = officials
        };
    }

    public async Task<OfficerMappingEmployeeListResponse> GetCompletedEmployeesForMappingAsync(
        int page, 
        int pageSize, 
        string? search, 
        long? departmentId, 
        long? designationId, 
        string? mappingStatus, 
        CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        page = page <= 0 ? 1 : page;
        pageSize = pageSize <= 0 ? 10 : (pageSize > 100 ? 100 : pageSize);
        var offset = (page - 1) * pageSize;
        var cleanSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var cleanStatus = string.IsNullOrWhiteSpace(mappingStatus) ? "ALL" : mappingStatus.Trim().ToUpperInvariant();

        // 1. Fetch departments and designations for filter dropdowns
        const string mastersSql = """
            SELECT department_id AS Id, department_name AS Name, department_code AS Code
            FROM master.department_master
            WHERE lang_code = 1 AND is_active = true
            ORDER BY department_name;

            SELECT designation_id AS Id, designation_name AS Name
            FROM master.designation_master
            WHERE lang_code = 1
            ORDER BY designation_name;
            """;

        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(mastersSql, cancellationToken: cancellationToken));
        var departments = (await multi.ReadAsync<WorkflowMasterOption>()).AsList();
        var designations = (await multi.ReadAsync<WorkflowMasterOption>()).AsList();

        // 2. Base CTE for 100% completed employees
        var sql = """
            WITH CompletedEmployees AS (
                SELECT 
                    e.employee_id AS EmployeeId,
                    COALESCE(e.emp_code, e.contract_no, '') AS EmployeeCode,
                    e.emp_name AS EmployeeName,
                    e.designation_id AS DesignationId,
                    d.designation_name AS DesignationName,
                    e.office_id AS OfficeId,
                    o.office_name AS OfficeName,
                    e.department_id AS DepartmentId,
                    dept.department_name AS DepartmentName,
                    e.official_mobile AS OfficialMobile,
                    100 AS ProfileCompletion,
                    CASE WHEN COALESCE(wom.active_count, 0) > 0 THEN true ELSE false END AS IsMapped,
                    CASE WHEN COALESCE(wom.active_count, 0) > 0 THEN 'Mapped' ELSE 'Not Mapped' END AS MappingStatus,
                    wom.workflow_id AS WorkflowId,
                    wm.workflow_name AS WorkflowName
                FROM employee.employee_master e
                LEFT JOIN master.designation_master d ON d.designation_id = e.designation_id AND d.lang_code = 1
                LEFT JOIN master.office_master o ON o.office_id = e.office_id AND o.lang_code = 1
                LEFT JOIN master.department_master dept ON dept.department_id = e.department_id AND dept.lang_code = 1
                LEFT JOIN (
                    SELECT 
                        employee_id, 
                        MAX(workflow_id) AS workflow_id,
                        COUNT(*) AS active_count
                    FROM workflow.workflow_officer_mapping
                    WHERE is_active = 1
                    GROUP BY employee_id
                ) wom ON wom.employee_id = e.employee_id
                LEFT JOIN workflow.workflow_master wm ON wm.workflow_id = wom.workflow_id
                WHERE (
                    1 + CASE WHEN EXISTS(SELECT 1 FROM employee.employee_address a WHERE a.employee_id = e.employee_id) THEN 1 ELSE 0 END
                      + CASE WHEN EXISTS(SELECT 1 FROM employee.emp_qualification q WHERE q.employee_id = e.employee_id) THEN 1 ELSE 0 END
                      + CASE WHEN EXISTS(SELECT 1 FROM employee.employee_bank_details b WHERE b.employee_id = e.employee_id) THEN 1 ELSE 0 END
                      + CASE WHEN EXISTS(SELECT 1 FROM employee.employee_nominee n WHERE n.employee_id = e.employee_id) THEN 1 ELSE 0 END
                ) = 5
            )
            SELECT 
                COUNT(*) OVER() AS TotalCount,
                c.*
            FROM CompletedEmployees c
            WHERE (@Search IS NULL OR 
                   LOWER(c.EmployeeCode) LIKE LOWER(CONCAT('%', @Search, '%')) OR
                   LOWER(c.EmployeeName) LIKE LOWER(CONCAT('%', @Search, '%')) OR
                   LOWER(COALESCE(c.OfficialMobile, '')) LIKE LOWER(CONCAT('%', @Search, '%')) OR
                   LOWER(COALESCE(c.DesignationName, '')) LIKE LOWER(CONCAT('%', @Search, '%')) OR
                   LOWER(COALESCE(c.OfficeName, '')) LIKE LOWER(CONCAT('%', @Search, '%')) OR
                   LOWER(COALESCE(c.DepartmentName, '')) LIKE LOWER(CONCAT('%', @Search, '%')))
              AND (@DepartmentId IS NULL OR c.DepartmentId = @DepartmentId)
              AND (@DesignationId IS NULL OR c.DesignationId = @DesignationId)
              AND (@Status = 'ALL' OR 
                   (@Status = 'MAPPED' AND c.IsMapped = true) OR 
                   (@Status = 'NOT_MAPPED' AND c.IsMapped = false))
            ORDER BY c.IsMapped ASC, c.EmployeeId DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var command = new CommandDefinition(
            sql, 
            new 
            { 
                Search = cleanSearch, 
                DepartmentId = departmentId > 0 ? departmentId : null, 
                DesignationId = designationId > 0 ? designationId : null, 
                Status = cleanStatus,
                PageSize = pageSize,
                Offset = offset
            }, 
            cancellationToken: cancellationToken);

        var rows = (await connection.QueryAsync<dynamic>(command)).AsList();
        var totalCount = rows.Count > 0 ? (int)rows[0].totalcount : 0;

        var items = rows.Select(r => new OfficerMappingEmployeeDto
        {
            EmployeeId = (long)r.employeeid,
            EmployeeCode = (string)(r.employeecode ?? string.Empty),
            EmployeeName = (string)(r.employeename ?? string.Empty),
            DesignationId = r.designationid is null ? null : (long?)r.designationid,
            DesignationName = (string?)r.designationname,
            OfficeId = r.officeid is null ? null : (long?)r.officeid,
            OfficeName = (string?)r.officename,
            DepartmentId = r.departmentid is null ? null : (long?)r.departmentid,
            DepartmentName = (string?)r.departmentname,
            OfficialMobile = (string?)r.officialmobile,
            ProfileCompletion = 100,
            IsMapped = (bool)r.ismapped,
            MappingStatus = (string)r.mappingstatus,
            WorkflowId = r.workflowid is null ? null : (int?)r.workflowid,
            WorkflowName = (string?)r.workflowname
        }).ToList();

        return new OfficerMappingEmployeeListResponse
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            Departments = departments,
            Designations = designations
        };
    }

    public async Task<IReadOnlyList<OfficerSearchDto>> SearchOfficersAsync(
        string employeeType, 
        string? query, 
        int limit, 
        long? excludeEmployeeId,
        CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        limit = limit <= 0 ? 25 : (limit > 100 ? 100 : limit);
        var cleanQuery = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
        var isGov = employeeType.Trim().Equals("GOVERNMENT", StringComparison.OrdinalIgnoreCase) || 
                    employeeType.Trim().Equals("G", StringComparison.OrdinalIgnoreCase);

        if (isGov)
        {
            const string govSql = """
                SELECT 
                    o.official_id AS RecordId,
                    COALESCE(NULLIF(l.user_id, ''), CONCAT('OFF-', o.official_id)) AS Code,
                    o.official_name AS Name,
                    COALESCE(o.phone, '') AS Mobile,
                    COALESCE(o.designation, '') AS Designation,
                    COALESCE(off.office_name, '') AS Office,
                    COALESCE(dept.department_name, '') AS Department,
                    'GOVERNMENT' AS SourceType
                FROM official.official_master o
                LEFT JOIN login.official_login l ON l.official_id = o.official_id
                LEFT JOIN master.office_master off ON off.office_id = o.office_id AND off.lang_code = 1
                LEFT JOIN master.department_master dept ON dept.department_id = o.department_id AND dept.lang_code = 1
                WHERE o.is_active = true
                  AND (CAST(@ExcludeEmployeeId AS BIGINT) IS NULL OR NOT EXISTS (
                      SELECT 1 FROM employee.employee_master em 
                      WHERE em.employee_id = CAST(@ExcludeEmployeeId AS BIGINT) 
                        AND (
                            (NULLIF(em.official_mobile, '') IS NOT NULL AND em.official_mobile = o.phone)
                            OR (NULLIF(em.emp_code, '') IS NOT NULL AND LOWER(em.emp_code) = LOWER(l.user_id))
                        )
                  ))
                  AND (@Query IS NULL OR @Query = '' OR
                       LOWER(COALESCE(l.user_id, '')) LIKE LOWER(CONCAT('%', @Query, '%')) OR
                       LOWER(CONCAT('OFF-', o.official_id)) LIKE LOWER(CONCAT('%', @Query, '%')) OR
                       LOWER(o.official_name) LIKE LOWER(CONCAT('%', @Query, '%')) OR
                       LOWER(COALESCE(o.phone, '')) LIKE LOWER(CONCAT('%', @Query, '%')) OR
                       CAST(o.official_id AS TEXT) = @Query)
                ORDER BY o.official_name ASC
                LIMIT @Limit;
                """;

            var command = new CommandDefinition(govSql, new { Query = cleanQuery, Limit = limit, ExcludeEmployeeId = excludeEmployeeId }, cancellationToken: cancellationToken);
            return (await connection.QueryAsync<OfficerSearchDto>(command)).AsList();
        }
        else
        {
            const string contSql = """
                SELECT 
                    e.employee_id AS RecordId,
                    COALESCE(e.emp_code, e.contract_no, '') AS Code,
                    e.emp_name AS Name,
                    COALESCE(e.official_mobile, '') AS Mobile,
                    COALESCE(d.designation_name, '') AS Designation,
                    COALESCE(o.office_name, '') AS Office,
                    COALESCE(dept.department_name, '') AS Department,
                    'CONTRACTUAL' AS SourceType
                FROM employee.employee_master e
                LEFT JOIN master.designation_master d ON d.designation_id = e.designation_id AND d.lang_code = 1
                LEFT JOIN master.office_master o ON o.office_id = e.office_id AND o.lang_code = 1
                LEFT JOIN master.department_master dept ON dept.department_id = e.department_id AND dept.lang_code = 1
                WHERE (CAST(@ExcludeEmployeeId AS BIGINT) IS NULL OR e.employee_id != CAST(@ExcludeEmployeeId AS BIGINT))
                  AND (@Query IS NULL OR @Query = '' OR
                       LOWER(COALESCE(e.emp_code, e.contract_no, '')) LIKE LOWER(CONCAT('%', @Query, '%')) OR
                       LOWER(e.emp_name) LIKE LOWER(CONCAT('%', @Query, '%')) OR
                       LOWER(COALESCE(e.official_mobile, '')) LIKE LOWER(CONCAT('%', @Query, '%')) OR
                       CAST(e.employee_id AS TEXT) = @Query)
                ORDER BY e.emp_name ASC
                LIMIT @Limit;
                """;

            var command = new CommandDefinition(contSql, new { Query = cleanQuery, Limit = limit, ExcludeEmployeeId = excludeEmployeeId }, cancellationToken: cancellationToken);
            return (await connection.QueryAsync<OfficerSearchDto>(command)).AsList();
        }
    }

    public async Task<EmployeeOfficerMappingDetailDto?> GetEmployeeOfficerMappingDetailAsync(long employeeId, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // 1. Fetch employee info
        const string empSql = """
            SELECT 
                e.employee_id AS EmployeeId,
                COALESCE(e.emp_code, e.contract_no, '') AS EmployeeCode,
                e.emp_name AS EmployeeName,
                d.designation_name AS DesignationName,
                o.office_name AS OfficeName,
                dept.department_name AS DepartmentName,
                e.official_mobile AS OfficialMobile
            FROM employee.employee_master e
            LEFT JOIN master.designation_master d ON d.designation_id = e.designation_id AND d.lang_code = 1
            LEFT JOIN master.office_master o ON o.office_id = e.office_id AND o.lang_code = 1
            LEFT JOIN master.department_master dept ON dept.department_id = e.department_id AND dept.lang_code = 1
            WHERE e.employee_id = @EmployeeId;
            """;

        var emp = await connection.QuerySingleOrDefaultAsync<dynamic>(new CommandDefinition(empSql, new { EmployeeId = employeeId }, cancellationToken: cancellationToken));
        if (emp is null) return null;

        // 2. Fetch active mappings for this employee
        const string mappingSql = """
            SELECT 
                wom.officer_mapping_id AS OfficerMappingId,
                wom.workflow_id AS WorkflowId,
                wm.workflow_name AS WorkflowName,
                wom.workflow_level_id AS WorkflowLevelId,
                wl.level_no AS LevelNo,
                COALESCE(wl.level_code, CONCAT('L', wl.level_no)) AS LevelCode,
                wl.level_name AS LevelName,
                CASE WHEN wl.is_mandatory = 1 THEN true ELSE false END AS IsMandatory,
                wom.approver_user_id AS ApproverRecordId,
                CASE 
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL') THEN 'CONTRACTUAL'
                    ELSE 'GOVERNMENT'
                END AS ApproverType,
                CASE 
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL') THEN COALESCE(em.emp_code, em.contract_no, '')
                    ELSE COALESCE(NULLIF(ol.user_id, ''), CONCAT('OFF-', om.official_id))
                END AS ApproverCode,
                CASE 
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL') THEN em.emp_name
                    ELSE om.official_name
                END AS ApproverName,
                CASE 
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL') THEN em.official_mobile
                    ELSE om.phone
                END AS ApproverMobile,
                CASE 
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL') THEN edm.designation_name
                    ELSE om.designation
                END AS ApproverDesignation,
                CASE 
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL') THEN eo.office_name
                    ELSE ooff.office_name
                END AS ApproverOffice,
                CASE 
                    WHEN UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL') THEN edept.department_name
                    ELSE odept.department_name
                END AS ApproverDepartment,
                wom.effective_from AS EffectiveFrom,
                wom.effective_to AS EffectiveTo
            FROM workflow.workflow_officer_mapping wom
            JOIN workflow.workflow_master wm ON wm.workflow_id = wom.workflow_id
            JOIN workflow.workflow_level wl ON wl.workflow_level_id = wom.workflow_level_id
            LEFT JOIN employee.employee_master em 
                ON em.employee_id = wom.approver_user_id AND UPPER(COALESCE(wom.approver_type, 'G')) IN ('C', 'CONTRACTUAL')
            LEFT JOIN master.designation_master edm 
                ON edm.designation_id = em.designation_id AND edm.lang_code = 1
            LEFT JOIN master.office_master eo 
                ON eo.office_id = em.office_id AND eo.lang_code = 1
            LEFT JOIN master.department_master edept 
                ON edept.department_id = em.department_id AND edept.lang_code = 1
            LEFT JOIN official.official_master om 
                ON om.official_id = wom.approver_user_id AND UPPER(COALESCE(wom.approver_type, 'G')) IN ('G', 'GOVERNMENT')
            LEFT JOIN login.official_login ol
                ON ol.official_id = om.official_id
            LEFT JOIN master.office_master ooff 
                ON ooff.office_id = om.office_id AND ooff.lang_code = 1
            LEFT JOIN master.department_master odept 
                ON odept.department_id = om.department_id AND odept.lang_code = 1
            WHERE wom.employee_id = @EmployeeId AND wom.is_active = 1
            ORDER BY wl.level_no ASC;
            """;

        var levelRows = (await connection.QueryAsync<dynamic>(new CommandDefinition(mappingSql, new { EmployeeId = employeeId }, cancellationToken: cancellationToken))).AsList();

        var workflowId = levelRows.Count > 0 ? (int)levelRows[0].workflowid : 0;
        var workflowName = levelRows.Count > 0 ? (string)(levelRows[0].workflowname ?? string.Empty) : string.Empty;
        var effFrom = levelRows.Count > 0 ? (DateTime?)levelRows[0].effectivefrom : null;
        var effTo = levelRows.Count > 0 ? (DateTime?)levelRows[0].effectiveto : null;

        List<EmployeeLevelMappingDto> levels;

        if (levelRows.Count > 0)
        {
            levels = levelRows.Select(r => new EmployeeLevelMappingDto
            {
                WorkflowLevelId = (int)r.workflowlevelid,
                LevelNo = (int)r.levelno,
                LevelCode = (string)(r.levelcode ?? string.Empty),
                LevelName = (string)(r.levelname ?? string.Empty),
                IsMandatory = (bool)r.ismandatory,
                ApproverType = (string)r.approvertype,
                ApproverRecordId = (long)r.approverrecordid,
                ApproverCode = (string)(r.approvercode ?? string.Empty),
                ApproverName = (string)(r.approvername ?? string.Empty),
                ApproverMobile = (string?)r.approvermobile,
                ApproverDesignation = (string?)r.approverdesignation,
                ApproverOffice = (string?)r.approveroffice,
                ApproverDepartment = (string?)r.approverdepartment,
                EffectiveFrom = (DateTime)r.effectivefrom,
                EffectiveTo = r.effectiveto is null ? null : (DateTime?)r.effectiveto
            }).ToList();
        }
        else
        {
            // Fallback to active/published workflow for module 'LEAVE'
            const string fallbackWfSql = """
                SELECT 
                    wm.workflow_id AS WorkflowId,
                    wm.workflow_name AS WorkflowName,
                    wm.effective_from AS EffectiveFrom,
                    wm.effective_to AS EffectiveTo,
                    wl.workflow_level_id AS WorkflowLevelId,
                    wl.level_no AS LevelNo,
                    COALESCE(wl.level_code, CONCAT('L', wl.level_no)) AS LevelCode,
                    wl.level_name AS LevelName,
                    CASE WHEN wl.is_mandatory = 1 THEN true ELSE false END AS IsMandatory,
                    COALESCE(wl.approver_type, 'GOVERNMENT') AS ApproverType,
                    COALESCE(wl.approver_user_id, 0) AS ApproverRecordId,
                    COALESCE(rm.role_name, dm.designation_name, 'Reporting Authority') AS ApproverRoleOrDesigName
                FROM workflow.workflow_master wm
                JOIN workflow.workflow_level wl ON wl.workflow_id = wm.workflow_id
                LEFT JOIN master.role_master rm ON rm.role_id = wl.approver_role_id
                LEFT JOIN master.designation_master dm ON dm.designation_id = wl.approver_designation_id AND dm.lang_code = 1
                WHERE UPPER(wm.module_code) = 'LEAVE' AND wm.is_active = 1
                ORDER BY wm.is_default DESC, wm.workflow_id DESC, wl.level_no ASC;
                """;

            var fallbackRows = (await connection.QueryAsync<dynamic>(new CommandDefinition(fallbackWfSql, cancellationToken: cancellationToken))).AsList();

            if (fallbackRows.Count > 0)
            {
                workflowId = (int)fallbackRows[0].workflowid;
                workflowName = (string)(fallbackRows[0].workflowname ?? "Standard Leave Approval Workflow");
                effFrom = (DateTime?)fallbackRows[0].effectivefrom;
                effTo = (DateTime?)fallbackRows[0].effectiveto;

                // Also fetch reporting official if mapped in employee_master
                const string roSql = """
                    SELECT 
                        om.official_id AS OfficialId,
                        om.official_name AS OfficialName,
                        COALESCE(NULLIF(ol.user_id, ''), CONCAT('OFF-', om.official_id)) AS OfficialCode,
                        om.phone AS OfficialMobile,
                        om.designation AS DesignationName,
                        dept.department_name AS DepartmentName,
                        ooff.office_name AS OfficeName
                    FROM official.official_master om
                    LEFT JOIN login.official_login ol ON ol.official_id = om.official_id
                    LEFT JOIN master.department_master dept ON dept.department_id = om.department_id AND dept.lang_code = 1
                    LEFT JOIN master.office_master ooff ON ooff.office_id = om.office_id AND ooff.lang_code = 1
                    WHERE om.official_id = (SELECT reporting_official_id FROM employee.employee_master WHERE employee_id = @EmployeeId LIMIT 1);
                    """;

                var ro = await connection.QuerySingleOrDefaultAsync<dynamic>(new CommandDefinition(roSql, new { EmployeeId = employeeId }, cancellationToken: cancellationToken));

                levels = fallbackRows.Select(r =>
                {
                    bool isL1 = (int)r.levelno == 1;
                    string appType = (string)(r.approvertype ?? "GOVERNMENT");
                    string appCode = isL1 && ro != null ? (string)(ro.officialcode ?? "") : (string)(r.approverroleordesigname ?? "Reporting Authority");
                    string appName = isL1 && ro != null ? (string)(ro.officialname ?? "") : (string)(r.approverroleordesigname ?? "Reporting Officer");
                    string? appMobile = isL1 && ro != null ? (string?)ro.officialmobile : null;
                    string? appDesig = isL1 && ro != null ? (string?)ro.designationname : (string?)r.approverroleordesigname;
                    string? appOffice = isL1 && ro != null ? (string?)ro.officename : null;
                    string? appDept = isL1 && ro != null ? (string?)ro.departmentname : null;
                    long recId = isL1 && ro != null ? (long)ro.officialid : ((long?)r.approverrecordid ?? 0L);

                    return new EmployeeLevelMappingDto
                    {
                        WorkflowLevelId = (int)r.workflowlevelid,
                        LevelNo = (int)r.levelno,
                        LevelCode = (string)(r.levelcode ?? string.Empty),
                        LevelName = (string)(r.levelname ?? string.Empty),
                        IsMandatory = (bool)r.ismandatory,
                        ApproverType = appType,
                        ApproverRecordId = recId,
                        ApproverCode = appCode,
                        ApproverName = appName,
                        ApproverMobile = appMobile,
                        ApproverDesignation = appDesig,
                        ApproverOffice = appOffice,
                        ApproverDepartment = appDept,
                        EffectiveFrom = effFrom ?? DateTime.UtcNow,
                        EffectiveTo = effTo
                    };
                }).ToList();
            }
            else
            {
                levels = new List<EmployeeLevelMappingDto>();
            }
        }

        return new EmployeeOfficerMappingDetailDto
        {
            EmployeeId = (long)emp.employeeid,
            EmployeeCode = (string)(emp.employeecode ?? string.Empty),
            EmployeeName = (string)(emp.employeename ?? string.Empty),
            DesignationName = (string?)emp.designationname,
            OfficeName = (string?)emp.officename,
            DepartmentName = (string?)emp.departmentname,
            OfficialMobile = (string?)emp.officialmobile,
            WorkflowId = workflowId,
            WorkflowName = workflowName,
            EffectiveFrom = effFrom,
            EffectiveTo = effTo,
            Levels = levels
        };
    }

    public async Task<EmployeeOfficerMappingDetailDto> SaveEmployeeOfficerMappingAsync(
        SaveEmployeeOfficerMappingRequest request, 
        long userId, 
        CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            // 1. Deactivate existing active mappings for this employee
            const string deactivateSql = """
                DELETE FROM workflow.workflow_officer_mapping
                WHERE employee_id = @EmployeeId;
                """;

            await connection.ExecuteAsync(new CommandDefinition(deactivateSql, new { request.EmployeeId }, transaction, cancellationToken: cancellationToken));

            // 2. Insert new assignments
            const string insertSql = """
                INSERT INTO workflow.workflow_officer_mapping (
                    workflow_id,
                    workflow_level_id,
                    employee_id,
                    approver_user_id,
                    approver_type,
                    effective_from,
                    effective_to,
                    is_active,
                    created_by,
                    created_at
                ) VALUES (
                    @WorkflowId,
                    @WorkflowLevelId,
                    @EmployeeId,
                    @ApproverRecordId,
                    @ApproverType,
                    @EffectiveFrom,
                    @EffectiveTo,
                    1,
                    @CreatedBy,
                    CURRENT_TIMESTAMP
                );
                """;

            var effFrom = request.EffectiveFrom?.Date ?? DateTime.UtcNow.Date;
            var effTo = request.EffectiveTo?.Date;

            foreach (var lvl in request.LevelAssignments)
            {
                var typeCode = (lvl.ApproverType.Trim().Equals("CONTRACTUAL", StringComparison.OrdinalIgnoreCase) || 
                                lvl.ApproverType.Trim().Equals("C", StringComparison.OrdinalIgnoreCase)) ? "C" : "G";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertSql,
                    new
                    {
                        request.WorkflowId,
                        lvl.WorkflowLevelId,
                        request.EmployeeId,
                        lvl.ApproverRecordId,
                        ApproverType = typeCode,
                        EffectiveFrom = effFrom,
                        EffectiveTo = effTo,
                        CreatedBy = userId
                    },
                    transaction,
                    cancellationToken: cancellationToken));
            }

            await transaction.CommitAsync(cancellationToken);

            var result = await GetEmployeeOfficerMappingDetailAsync(request.EmployeeId, cancellationToken);
            return result!;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> IsEmployeeProfile100PercentAsync(long employeeId, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT (
                1 + CASE WHEN EXISTS(SELECT 1 FROM employee.employee_address a WHERE a.employee_id = @EmployeeId) THEN 1 ELSE 0 END
                  + CASE WHEN EXISTS(SELECT 1 FROM employee.emp_qualification q WHERE q.employee_id = @EmployeeId) THEN 1 ELSE 0 END
                  + CASE WHEN EXISTS(SELECT 1 FROM employee.employee_bank_details b WHERE b.employee_id = @EmployeeId) THEN 1 ELSE 0 END
                  + CASE WHEN EXISTS(SELECT 1 FROM employee.employee_nominee n WHERE n.employee_id = @EmployeeId) THEN 1 ELSE 0 END
            ) = 5;
            """;

        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { EmployeeId = employeeId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> DoesOfficerExistAsync(string employeeType, long recordId, CancellationToken cancellationToken)
    {
        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var isGov = employeeType.Trim().Equals("GOVERNMENT", StringComparison.OrdinalIgnoreCase) || 
                    employeeType.Trim().Equals("G", StringComparison.OrdinalIgnoreCase);

        if (isGov)
        {
            const string sql = "SELECT EXISTS(SELECT 1 FROM official.official_master WHERE official_id = @Id AND is_active = true);";
            return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { Id = recordId }, cancellationToken: cancellationToken));
        }
        else
        {
            const string sql = "SELECT EXISTS(SELECT 1 FROM employee.employee_master WHERE employee_id = @Id);";
            return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { Id = recordId }, cancellationToken: cancellationToken));
        }
    }

    public async Task<bool> IsSelfOfficerAsync(long employeeId, string approverType, long approverRecordId, CancellationToken cancellationToken)
    {
        if (approverRecordId <= 0) return false;

        if (approverType.Trim().Equals("CONTRACTUAL", StringComparison.OrdinalIgnoreCase))
        {
            return employeeId == approverRecordId;
        }

        await using var connection = dataAccess.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            SELECT EXISTS (
                SELECT 1 
                FROM employee.employee_master em
                JOIN official.official_master om ON om.official_id = @OfficialId
                LEFT JOIN login.official_login ol ON ol.official_id = om.official_id
                WHERE em.employee_id = @EmployeeId
                  AND (
                      (NULLIF(em.official_mobile, '') IS NOT NULL AND em.official_mobile = om.phone)
                      OR (NULLIF(em.emp_code, '') IS NOT NULL AND LOWER(em.emp_code) = LOWER(ol.user_id))
                  )
            );
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { EmployeeId = employeeId, OfficialId = approverRecordId }, cancellationToken: cancellationToken));
    }
}
