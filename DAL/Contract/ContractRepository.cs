using System.Data;
using HRMSAPI.AppCode;
using HRMSAPI.MODEL.Contract;

namespace HRMSAPI.DAL.Contract;

public sealed class ContractRepository(PostgreSqlDataAccess dataAccess) : IContractRepository
{
    public async Task<ContractMasterDataDto> GetMasterDataAsync(CancellationToken token)
    {
        var dtDepts = await dataAccess.GetDataTableAsync(
            "SELECT department_id, department_code, department_name FROM master.department_master WHERE is_active = true AND lang_code = 1 ORDER BY department_name",
            token);

        var dtTypes = await dataAccess.GetDataTableAsync(
            "SELECT contract_type_id, type_code, contract_type_name AS type_name, description FROM master.contract_type_master WHERE is_active = true AND lang_code = 1 ORDER BY contract_type_id",
            token);

        var dtStatuses = await dataAccess.GetDataTableAsync(
            "SELECT status_id, status_code, status_name, badge_class FROM master.contract_status_master WHERE is_active = true AND lang_code = 1 ORDER BY status_id",
            token);

        var depts = new List<DepartmentMasterDto>(dtDepts.Rows.Count);
        foreach (DataRow r in dtDepts.Rows)
        {
            depts.Add(new DepartmentMasterDto
            {
                DepartmentId = r.GetInt64OrDefault("department_id"),
                DepartmentCode = r.GetStringOrDefault("department_code"),
                DepartmentName = r.GetStringOrDefault("department_name")
            });
        }

        var types = new List<ContractTypeMasterDto>(dtTypes.Rows.Count);
        foreach (DataRow r in dtTypes.Rows)
        {
            types.Add(new ContractTypeMasterDto
            {
                ContractTypeId = r.GetInt64OrDefault("contract_type_id"),
                TypeCode = r.GetStringOrDefault("type_code"),
                TypeName = r.GetStringOrDefault("type_name"),
                Description = r.GetStringOrDefault("description")
            });
        }

        var statuses = new List<ContractStatusMasterDto>(dtStatuses.Rows.Count);
        foreach (DataRow r in dtStatuses.Rows)
        {
            statuses.Add(new ContractStatusMasterDto
            {
                StatusId = r.GetInt32OrDefault("status_id"),
                StatusCode = r.GetStringOrDefault("status_code"),
                StatusName = r.GetStringOrDefault("status_name"),
                BadgeClass = r.GetStringOrDefault("badge_class")
            });
        }

        return new ContractMasterDataDto
        {
            Departments = depts,
            ContractTypes = types,
            Statuses = statuses
        };
    }

    public async Task<PagedResult<ContractListItemDto>> GetContractsAsync(ContractListFilterRequest filter, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_department_id"] = filter.DepartmentId,
            ["p_contract_no"] = string.IsNullOrWhiteSpace(filter.ContractNo) ? null : filter.ContractNo.Trim(),
            ["p_status_id"] = filter.StatusId,
            ["p_from_date"] = filter.FromDate?.Date,
            ["p_to_date"] = filter.ToDate?.Date,
            ["p_search_text"] = string.IsNullOrWhiteSpace(filter.SearchText) ? null : filter.SearchText.Trim(),
            ["p_sort_by"] = string.IsNullOrWhiteSpace(filter.SortBy) ? "contract_id" : filter.SortBy,
            ["p_sort_dir"] = string.IsNullOrWhiteSpace(filter.SortDirection) ? "DESC" : filter.SortDirection.ToUpperInvariant(),
            ["p_page_number"] = filter.PageNumber < 1 ? 1 : filter.PageNumber,
            ["p_page_size"] = filter.PageSize < 1 ? 10 : filter.PageSize
        };

        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM contract.fn_get_contract_list(@p_department_id, @p_contract_no, @p_status_id, @p_from_date::date, @p_to_date::date, @p_search_text, @p_sort_by, @p_sort_dir, @p_page_number, @p_page_size)",
            parameters, token);

        long totalCount = 0;
        var items = new List<ContractListItemDto>(dt.Rows.Count);

        foreach (DataRow r in dt.Rows)
        {
            totalCount = r.GetInt64OrDefault("total_rows");
            items.Add(new ContractListItemDto
            {
                ContractId = r.GetInt64OrDefault("contract_id"),
                ContractNo = r.GetStringOrDefault("contract_no"),
                ContractName = r.GetStringOrDefault("contract_name"),
                DepartmentId = r.GetInt64OrDefault("department_id"),
                DepartmentName = r.GetStringOrDefault("department_name"),
                ContractTypeId = r.GetInt64OrDefault("contract_type_id"),
                ContractTypeName = r.GetStringOrDefault("contract_type_name"),
                OfficeOrganization = r.GetStringOrDefault("office_organization"),
                ContractFromDate = r.GetDateTimeOrDefault("contract_from_date"),
                ContractToDate = r.GetDateTimeOrDefault("contract_to_date"),
                ContractDurationDays = r.GetInt32OrDefault("contract_duration_days"),
                TotalEmployeeStrength = r.GetInt32OrDefault("total_employee_strength"),
                EngagedEmployees = r.GetInt32OrDefault("engaged_employees"),
                VacantPositions = r.GetInt32OrDefault("vacant_positions"),
                ContractAmount = r.GetDecimalOrDefault("contract_amount"),
                ContractStatusId = r.GetInt32OrDefault("contract_status_id"),
                StatusCode = r.GetStringOrDefault("status_code"),
                StatusName = r.GetStringOrDefault("status_name"),
                BadgeClass = r.GetStringOrDefault("badge_class"),
                RenewalCount = r.GetInt32OrDefault("renewal_count"),
                DocumentUrl = r.GetStringOrNull("document_url"),
                CreatedDate = r.GetDateTimeOrDefault("created_date"),
                CreatedByName = r.GetStringOrDefault("created_by_name")
            });
        }

        return new PagedResult<ContractListItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<ContractDetailsDto?> GetContractByIdAsync(long contractId, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(@"
            SELECT c.*, 
                   d.department_name, 
                   t.contract_type_name, 
                   s.status_code, 
                   s.status_name, 
                   s.badge_class,
                   u_cr.full_name AS created_by_name,
                   u_ap.full_name AS approved_by_name
            FROM contract.tbl_contract c
            JOIN master.department_master d ON d.department_id = c.department_id AND d.lang_code = 1
            JOIN master.contract_type_master t ON t.contract_type_id = c.contract_type_id AND t.lang_code = 1
            JOIN master.contract_status_master s ON s.status_id = c.contract_status_id AND s.lang_code = 1
            LEFT JOIN public.mst_user u_cr ON u_cr.user_id = c.created_by
            LEFT JOIN public.mst_user u_ap ON u_ap.user_id = c.approved_by
            WHERE c.contract_id = @contract_id",
            new Dictionary<string, object?> { ["contract_id"] = contractId }, token);

        if (dt.Rows.Count == 0) return null;
        var r = dt.Rows[0];

        var docs = await GetDocumentsAsync(contractId, token);
        var history = await GetContractHistoryAsync(contractId, token);
        var taggedEmployees = await GetTaggedEmployeesAsync(contractId, token);

        return new ContractDetailsDto
        {
            ContractId = r.GetInt64OrDefault("contract_id"),
            DepartmentId = r.GetInt64OrDefault("department_id"),
            DepartmentName = r.GetStringOrDefault("department_name"),
            ContractNo = r.GetStringOrDefault("contract_no"),
            ContractName = r.GetStringOrDefault("contract_name"),
            ContractTypeId = r.GetInt64OrDefault("contract_type_id"),
            ContractTypeName = r.GetStringOrDefault("contract_type_name"),
            OfficeOrganization = r.GetStringOrDefault("office_organization"),
            ContractFromDate = r.GetDateTimeOrDefault("contract_from_date"),
            ContractToDate = r.GetDateTimeOrDefault("contract_to_date"),
            ContractDurationDays = r.GetInt32OrDefault("contract_duration_days"),
            TotalEmployeeStrength = r.GetInt32OrDefault("total_employee_strength"),
            EngagedEmployees = r.GetInt32OrDefault("engaged_employees"),
            VacantPositions = r.GetInt32OrDefault("vacant_positions"),
            ContractAmount = r.GetDecimalOrDefault("contract_amount"),
            ContractDescription = r.GetStringOrNull("contract_description"),
            ContractStatusId = r.GetInt32OrDefault("contract_status_id"),
            StatusCode = r.GetStringOrDefault("status_code"),
            StatusName = r.GetStringOrDefault("status_name"),
            BadgeClass = r.GetStringOrDefault("badge_class"),
            ParentContractId = r.GetInt64OrNull("parent_contract_id"),
            RenewalCount = r.GetInt32OrDefault("renewal_count"),
            DocumentUrl = r.GetStringOrNull("document_url"),
            Remarks = r.GetStringOrNull("remarks"),
            CreatedBy = r.GetInt64OrDefault("created_by"),
            CreatedByName = r.GetStringOrDefault("created_by_name"),
            CreatedDate = r.GetDateTimeOrDefault("created_date"),
            UpdatedBy = r.GetInt64OrNull("updated_by"),
            UpdatedDate = r.GetDateTimeOrNull("updated_date"),
            ApprovedBy = r.GetInt64OrNull("approved_by"),
            ApprovedByName = r.GetStringOrNull("approved_by_name"),
            ApprovedDate = r.GetDateTimeOrNull("approved_date"),
            IsActive = r.GetBooleanOrDefault("is_active", true),
            Documents = docs,
            History = history,
            TaggedEmployees = taggedEmployees
        };
    }

    public async Task<bool> ContractNoExistsInDepartmentAsync(string contractNo, long departmentId, long? excludeContractId, CancellationToken token)
    {
        var sql = "SELECT COUNT(1) FROM contract.tbl_contract WHERE department_id = @department_id AND contract_no = @contract_no";
        var dict = new Dictionary<string, object?>
        {
            ["department_id"] = departmentId,
            ["contract_no"] = contractNo.Trim()
        };
        if (excludeContractId.HasValue)
        {
            sql += " AND contract_id != @exclude_contract_id";
            dict["exclude_contract_id"] = excludeContractId.Value;
        }

        var count = await dataAccess.ExecuteScalarAsync<long>(sql, dict, token);
        return count > 0;
    }

    public async Task<long> CreateContractAsync(ContractCreationDto dto, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_department_id"] = dto.DepartmentId,
            ["p_contract_no"] = dto.ContractNo.Trim(),
            ["p_contract_name"] = dto.ContractName.Trim(),
            ["p_contract_type_id"] = dto.ContractTypeId,
            ["p_office_organization"] = dto.OfficeOrganization?.Trim() ?? string.Empty,
            ["p_contract_from_date"] = dto.ContractFromDate.Date,
            ["p_contract_to_date"] = dto.ContractToDate.Date,
            ["p_total_employee_strength"] = dto.TotalEmployeeStrength,
            ["p_contract_amount"] = dto.ContractAmount,
            ["p_contract_description"] = dto.ContractDescription ?? string.Empty,
            ["p_remarks"] = dto.Remarks ?? string.Empty,
            ["p_document_url"] = dto.DocumentUrl ?? string.Empty,
            ["p_submit_immediately"] = dto.SubmitImmediately,
            ["p_created_by"] = userId,
            ["p_created_by_name"] = userName
        };

        var contractId = await dataAccess.ExecuteScalarAsync<long>(
            "SELECT contract.fn_create_contract(@p_department_id, @p_contract_no, @p_contract_name, @p_contract_type_id, @p_office_organization, @p_contract_from_date::date, @p_contract_to_date::date, @p_total_employee_strength, @p_contract_amount, @p_contract_description, @p_remarks, @p_document_url, @p_submit_immediately, @p_created_by, @p_created_by_name)",
            parameters, token);

        return contractId;
    }

    public async Task<bool> ModifyContractAsync(ContractModificationDto dto, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_contract_id"] = dto.ContractId,
            ["p_contract_name"] = dto.ContractName.Trim(),
            ["p_contract_type_id"] = dto.ContractTypeId,
            ["p_office_organization"] = dto.OfficeOrganization?.Trim() ?? string.Empty,
            ["p_contract_from_date"] = dto.ContractFromDate.Date,
            ["p_contract_to_date"] = dto.ContractToDate.Date,
            ["p_total_employee_strength"] = dto.TotalEmployeeStrength,
            ["p_contract_amount"] = dto.ContractAmount,
            ["p_contract_description"] = dto.ContractDescription ?? string.Empty,
            ["p_remarks"] = dto.Remarks ?? string.Empty,
            ["p_document_url"] = dto.DocumentUrl ?? string.Empty,
            ["p_resubmit"] = dto.Resubmit,
            ["p_modified_by"] = userId,
            ["p_modified_by_name"] = userName,
            ["p_modification_remarks"] = dto.ModificationRemarks.Trim()
        };

        var result = await dataAccess.ExecuteScalarAsync<bool>(
            "SELECT contract.fn_modify_contract(@p_contract_id, @p_contract_name, @p_contract_type_id, @p_office_organization, @p_contract_from_date::date, @p_contract_to_date::date, @p_total_employee_strength, @p_contract_amount, @p_contract_description, @p_remarks, @p_document_url, @p_resubmit, @p_modified_by, @p_modified_by_name, @p_modification_remarks)",
            parameters, token);

        return result;
    }

    public async Task<bool> SubmitContractAsync(long contractId, long userId, string userName, string? remarks, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_contract_id"] = contractId,
            ["p_submitted_by"] = userId,
            ["p_submitted_by_name"] = userName,
            ["p_remarks"] = remarks ?? "Submitted for verification"
        };

        var result = await dataAccess.ExecuteScalarAsync<bool>(
            "SELECT contract.fn_submit_contract(@p_contract_id, @p_submitted_by, @p_submitted_by_name, @p_remarks)",
            parameters, token);

        return result;
    }

    public async Task<bool> VerifyContractAsync(long contractId, string action, string remarks, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_contract_id"] = contractId,
            ["p_action"] = action.ToUpperInvariant(), // 'FORWARD', 'RETURN', 'REJECT'
            ["p_remarks"] = remarks.Trim(),
            ["p_verified_by"] = userId,
            ["p_verified_by_name"] = userName
        };

        var result = await dataAccess.ExecuteScalarAsync<bool>(
            "SELECT contract.fn_verify_contract(@p_contract_id, @p_action, @p_remarks, @p_verified_by, @p_verified_by_name)",
            parameters, token);

        return result;
    }

    public async Task<bool> ApproveContractAsync(long contractId, string action, string remarks, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_contract_id"] = contractId,
            ["p_action"] = action.ToUpperInvariant(), // 'APPROVE', 'REJECT', 'RETURN_CLARIFICATION'
            ["p_remarks"] = remarks.Trim(),
            ["p_approved_by"] = userId,
            ["p_approved_by_name"] = userName
        };

        var result = await dataAccess.ExecuteScalarAsync<bool>(
            "SELECT contract.fn_approve_contract(@p_contract_id, @p_action, @p_remarks, @p_approved_by, @p_approved_by_name)",
            parameters, token);

        return result;
    }

    public async Task<long> InitiateRenewalAsync(ContractRenewalInitiateDto dto, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_original_contract_id"] = dto.OriginalContractId,
            ["p_new_from_date"] = dto.NewFromDate.Date,
            ["p_new_to_date"] = dto.NewToDate.Date,
            ["p_revised_employee_strength"] = dto.RevisedEmployeeStrength,
            ["p_revised_contract_amount"] = dto.RevisedContractAmount,
            ["p_remarks"] = dto.Remarks ?? string.Empty,
            ["p_document_url"] = dto.DocumentUrl ?? string.Empty,
            ["p_requested_by"] = userId,
            ["p_requested_by_name"] = userName
        };

        var renewalId = await dataAccess.ExecuteScalarAsync<long>(
            "SELECT contract.fn_initiate_contract_renewal(@p_original_contract_id, @p_new_from_date::date, @p_new_to_date::date, @p_revised_employee_strength, @p_revised_contract_amount, @p_remarks, @p_document_url, @p_requested_by, @p_requested_by_name)",
            parameters, token);

        return renewalId;
    }

    public async Task<bool> VerifyRenewalAsync(long renewalId, string action, string remarks, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_renewal_id"] = renewalId,
            ["p_action"] = action.ToUpperInvariant(), // 'FORWARD', 'REJECT'
            ["p_remarks"] = remarks.Trim(),
            ["p_verified_by"] = userId,
            ["p_verified_by_name"] = userName
        };

        var result = await dataAccess.ExecuteScalarAsync<bool>(
            "SELECT contract.fn_verify_contract_renewal(@p_renewal_id, @p_action, @p_remarks, @p_verified_by, @p_verified_by_name)",
            parameters, token);

        return result;
    }

    public async Task<long> ApproveRenewalAsync(long renewalId, string action, string remarks, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_renewal_id"] = renewalId,
            ["p_action"] = action.ToUpperInvariant(), // 'APPROVE', 'REJECT'
            ["p_remarks"] = remarks.Trim(),
            ["p_approved_by"] = userId,
            ["p_approved_by_name"] = userName
        };

        var renewedContractId = await dataAccess.ExecuteScalarAsync<long>(
            "SELECT contract.fn_approve_contract_renewal(@p_renewal_id, @p_action, @p_remarks, @p_approved_by, @p_approved_by_name)",
            parameters, token);

        return renewedContractId;
    }

    public async Task<long> InitiateClosureAsync(ContractClosureInitiateDto dto, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_contract_id"] = dto.ContractId,
            ["p_closure_date"] = dto.ClosureDate.Date,
            ["p_reason_for_closure"] = dto.ReasonForClosure.Trim(),
            ["p_closure_remarks"] = dto.ClosureRemarks.Trim(),
            ["p_closure_order_url"] = dto.ClosureOrderUrl ?? string.Empty,
            ["p_final_employee_strength"] = dto.FinalEmployeeStrength,
            ["p_initiated_by"] = userId,
            ["p_initiated_by_name"] = userName
        };

        var closureId = await dataAccess.ExecuteScalarAsync<long>(
            "SELECT contract.fn_initiate_contract_closure(@p_contract_id, @p_closure_date::date, @p_reason_for_closure, @p_closure_remarks, @p_closure_order_url, @p_final_employee_strength, @p_initiated_by, @p_initiated_by_name)",
            parameters, token);

        return closureId;
    }

    public async Task<bool> VerifyClosureAsync(long closureId, string action, string remarks, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_closure_id"] = closureId,
            ["p_action"] = action.ToUpperInvariant(), // 'FORWARD', 'REJECT'
            ["p_remarks"] = remarks.Trim(),
            ["p_verified_by"] = userId,
            ["p_verified_by_name"] = userName
        };

        var result = await dataAccess.ExecuteScalarAsync<bool>(
            "SELECT contract.fn_verify_contract_closure(@p_closure_id, @p_action, @p_remarks, @p_verified_by, @p_verified_by_name)",
            parameters, token);

        return result;
    }

    public async Task<bool> ApproveClosureAsync(long closureId, string action, string remarks, long userId, string userName, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["p_closure_id"] = closureId,
            ["p_action"] = action.ToUpperInvariant(), // 'APPROVE', 'REJECT'
            ["p_remarks"] = remarks.Trim(),
            ["p_approved_by"] = userId,
            ["p_approved_by_name"] = userName
        };

        var result = await dataAccess.ExecuteScalarAsync<bool>(
            "SELECT contract.fn_approve_contract_closure(@p_closure_id, @p_action, @p_remarks, @p_approved_by, @p_approved_by_name)",
            parameters, token);

        return result;
    }

    public async Task<ContractExpiryMonitoringResultDto> ProcessContractExpiryAsync(CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync("SELECT * FROM contract.fn_process_contract_expiry()", token);
        if (dt.Rows.Count == 0) return new ContractExpiryMonitoringResultDto();

        var r = dt.Rows[0];
        return new ContractExpiryMonitoringResultDto
        {
            ExpiredCount = r.GetInt32OrDefault("expired_count"),
            Alerts90Count = r.GetInt32OrDefault("alerts_90_count"),
            Alerts60Count = r.GetInt32OrDefault("alerts_60_count"),
            Alerts30Count = r.GetInt32OrDefault("alerts_30_count"),
            Alerts15Count = r.GetInt32OrDefault("alerts_15_count")
        };
    }

    public async Task<IReadOnlyList<ContractHistoryItemDto>> GetContractHistoryAsync(long contractId, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM contract.fn_get_contract_history(@contract_id)",
            new Dictionary<string, object?> { ["contract_id"] = contractId }, token);

        var list = new List<ContractHistoryItemDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new ContractHistoryItemDto
            {
                HistoryId = r.GetInt64OrDefault("history_id"),
                ContractId = r.GetInt64OrDefault("contract_id"),
                ActionType = r.GetStringOrDefault("action_type"),
                ActionTitle = r.GetStringOrDefault("action_title"),
                ActionDescription = r.GetStringOrDefault("action_description"),
                OldStatus = r.GetStringOrNull("old_status"),
                NewStatus = r.GetStringOrNull("new_status"),
                PerformedBy = r.GetInt64OrDefault("performed_by"),
                PerformedByName = r.GetStringOrDefault("performed_by_name"),
                PerformedDate = r.GetDateTimeOrDefault("performed_date"),
                MetadataJson = r.GetStringOrNull("metadata")
            });
        }
        return list;
    }

    public async Task<ContractDashboardStatsDto> GetDashboardStatsAsync(long? departmentId, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM contract.fn_get_contract_dashboard_stats(@department_id)",
            new Dictionary<string, object?> { ["department_id"] = departmentId }, token);

        if (dt.Rows.Count == 0) return new ContractDashboardStatsDto();
        var r = dt.Rows[0];

        return new ContractDashboardStatsDto
        {
            TotalContracts = r.GetInt64OrDefault("total_contracts"),
            DraftContracts = r.GetInt64OrDefault("draft_contracts"),
            PendingVerification = r.GetInt64OrDefault("pending_verification"),
            PendingApproval = r.GetInt64OrDefault("pending_approval"),
            ActiveContracts = r.GetInt64OrDefault("active_contracts"),
            ExpiringSoon = r.GetInt64OrDefault("expiring_soon"),
            RenewalPending = r.GetInt64OrDefault("renewal_pending"),
            ExpiredContracts = r.GetInt64OrDefault("expired_contracts"),
            ClosedContracts = r.GetInt64OrDefault("closed_contracts"),
            TotalSanctionedStrength = r.GetInt64OrDefault("total_sanctioned_strength"),
            TotalEngagedEmployees = r.GetInt64OrDefault("total_engaged_employees"),
            TotalVacantPositions = r.GetInt64OrDefault("total_vacant_positions")
        };
    }

    public Task<IReadOnlyList<ContractListItemDto>> GetPendingVerificationsAsync(long? departmentId, CancellationToken token)
    {
        var filter = new ContractListFilterRequest
        {
            DepartmentId = departmentId,
            StatusId = 2, // Submitted / Pending Verification
            PageSize = 100
        };
        return GetContractsAsync(filter, token).ContinueWith(t => t.Result.Items, token);
    }

    public Task<IReadOnlyList<ContractListItemDto>> GetPendingApprovalsAsync(long? departmentId, CancellationToken token)
    {
        var filter = new ContractListFilterRequest
        {
            DepartmentId = departmentId,
            StatusId = 4, // Verified / Pending Approval
            PageSize = 100
        };
        return GetContractsAsync(filter, token).ContinueWith(t => t.Result.Items, token);
    }

    public async Task<IReadOnlyList<ContractRenewalItemDto>> GetPendingRenewalsAsync(long? departmentId, CancellationToken token)
    {
        var sql = @"
            SELECT r.*, c.contract_no AS original_contract_no, c.contract_name, d.department_name,
                   u_req.full_name AS requested_by_name,
                   u_ver.full_name AS verified_by_name,
                   u_app.full_name AS approved_by_name
            FROM contract.tbl_contract_renewal r
            JOIN contract.tbl_contract c ON c.contract_id = r.original_contract_id
            JOIN master.department_master d ON d.department_id = c.department_id AND d.lang_code = 1
            LEFT JOIN public.mst_user u_req ON u_req.user_id = r.requested_by
            LEFT JOIN public.mst_user u_ver ON u_ver.user_id = r.verified_by
            LEFT JOIN public.mst_user u_app ON u_app.user_id = r.approved_by
            WHERE (@department_id IS NULL OR c.department_id = @department_id)
            ORDER BY r.requested_date DESC";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["department_id"] = departmentId }, token);
        var list = new List<ContractRenewalItemDto>(dt.Rows.Count);

        foreach (DataRow row in dt.Rows)
        {
            list.Add(new ContractRenewalItemDto
            {
                RenewalId = row.GetInt64OrDefault("renewal_id"),
                OriginalContractId = row.GetInt64OrDefault("original_contract_id"),
                OriginalContractNo = row.GetStringOrDefault("original_contract_no"),
                ContractName = row.GetStringOrDefault("contract_name"),
                DepartmentName = row.GetStringOrDefault("department_name"),
                RenewedContractId = row.GetInt64OrNull("renewed_contract_id"),
                RenewalNumber = row.GetStringOrDefault("renewal_number"),
                PreviousFromDate = row.GetDateTimeOrDefault("previous_from_date"),
                PreviousToDate = row.GetDateTimeOrDefault("previous_to_date"),
                NewFromDate = row.GetDateTimeOrDefault("new_from_date"),
                NewToDate = row.GetDateTimeOrDefault("new_to_date"),
                RevisedEmployeeStrength = row.GetInt32OrDefault("revised_employee_strength"),
                RevisedContractAmount = row.GetDecimalOrDefault("revised_contract_amount"),
                DocumentUrl = row.GetStringOrNull("document_url"),
                Remarks = row.GetStringOrNull("remarks"),
                RenewalStatus = row.GetStringOrDefault("renewal_status"),
                RequestedByName = row.GetStringOrDefault("requested_by_name"),
                RequestedDate = row.GetDateTimeOrDefault("requested_date"),
                VerifiedByName = row.GetStringOrNull("verified_by_name"),
                VerifiedDate = row.GetDateTimeOrNull("verified_date"),
                VerificationRemarks = row.GetStringOrNull("verification_remarks"),
                ApprovedByName = row.GetStringOrNull("approved_by_name"),
                ApprovedDate = row.GetDateTimeOrNull("approved_date"),
                ApprovalRemarks = row.GetStringOrNull("approval_remarks")
            });
        }
        return list;
    }

    public async Task<ContractRenewalItemDto?> GetRenewalDetailsByContractIdAsync(long contractId, CancellationToken token)
    {
        var sql = @"
            SELECT r.*, c.contract_no AS original_contract_no, c.contract_name, d.department_name,
                   u_req.full_name AS requested_by_name,
                   u_ver.full_name AS verified_by_name,
                   u_app.full_name AS approved_by_name
            FROM contract.tbl_contract_renewal r
            JOIN contract.tbl_contract c ON c.contract_id = r.original_contract_id
            JOIN master.department_master d ON d.department_id = c.department_id AND d.lang_code = 1
            LEFT JOIN public.mst_user u_req ON u_req.user_id = r.requested_by
            LEFT JOIN public.mst_user u_ver ON u_ver.user_id = r.verified_by
            LEFT JOIN public.mst_user u_app ON u_app.user_id = r.approved_by
            WHERE r.original_contract_id = @contract_id
            ORDER BY r.requested_date DESC
            LIMIT 1";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["contract_id"] = contractId }, token);
        if (dt.Rows.Count == 0) return null;

        var row = dt.Rows[0];
        return new ContractRenewalItemDto
        {
            RenewalId = row.GetInt64OrDefault("renewal_id"),
            OriginalContractId = row.GetInt64OrDefault("original_contract_id"),
            OriginalContractNo = row.GetStringOrDefault("original_contract_no"),
            ContractName = row.GetStringOrDefault("contract_name"),
            DepartmentName = row.GetStringOrDefault("department_name"),
            RenewedContractId = row.GetInt64OrNull("renewed_contract_id"),
            RenewalNumber = row.GetStringOrDefault("renewal_number"),
            PreviousFromDate = row.GetDateTimeOrDefault("previous_from_date"),
            PreviousToDate = row.GetDateTimeOrDefault("previous_to_date"),
            NewFromDate = row.GetDateTimeOrDefault("new_from_date"),
            NewToDate = row.GetDateTimeOrDefault("new_to_date"),
            RevisedEmployeeStrength = row.GetInt32OrDefault("revised_employee_strength"),
            RevisedContractAmount = row.GetDecimalOrDefault("revised_contract_amount"),
            DocumentUrl = row.GetStringOrNull("document_url"),
            Remarks = row.GetStringOrNull("remarks"),
            RenewalStatus = row.GetStringOrDefault("renewal_status"),
            RequestedByName = row.GetStringOrDefault("requested_by_name"),
            RequestedDate = row.GetDateTimeOrDefault("requested_date"),
            VerifiedByName = row.GetStringOrNull("verified_by_name"),
            VerifiedDate = row.GetDateTimeOrNull("verified_date"),
            VerificationRemarks = row.GetStringOrNull("verification_remarks"),
            ApprovedByName = row.GetStringOrNull("approved_by_name"),
            ApprovedDate = row.GetDateTimeOrNull("approved_date"),
            ApprovalRemarks = row.GetStringOrNull("approval_remarks")
        };
    }

    public async Task<IReadOnlyList<ContractClosureItemDto>> GetPendingClosuresAsync(long? departmentId, CancellationToken token)
    {
        var sql = @"
            SELECT cl.*, c.contract_no, c.contract_name, d.department_name,
                   u_ini.full_name AS initiated_by_name,
                   u_ver.full_name AS verified_by_name,
                   u_app.full_name AS approved_by_name
            FROM contract.tbl_contract_closure cl
            JOIN contract.tbl_contract c ON c.contract_id = cl.contract_id
            JOIN master.department_master d ON d.department_id = c.department_id AND d.lang_code = 1
            LEFT JOIN public.mst_user u_ini ON u_ini.user_id = cl.initiated_by
            LEFT JOIN public.mst_user u_ver ON u_ver.user_id = cl.verified_by
            LEFT JOIN public.mst_user u_app ON u_app.user_id = cl.approved_by
            WHERE (@department_id IS NULL OR c.department_id = @department_id)
            ORDER BY cl.initiated_date DESC";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["department_id"] = departmentId }, token);
        var list = new List<ContractClosureItemDto>(dt.Rows.Count);

        foreach (DataRow row in dt.Rows)
        {
            list.Add(new ContractClosureItemDto
            {
                ClosureId = row.GetInt64OrDefault("closure_id"),
                ContractId = row.GetInt64OrDefault("contract_id"),
                ContractNo = row.GetStringOrDefault("contract_no"),
                ContractName = row.GetStringOrDefault("contract_name"),
                DepartmentName = row.GetStringOrDefault("department_name"),
                ClosureDate = row.GetDateTimeOrDefault("closure_date"),
                ReasonForClosure = row.GetStringOrDefault("reason_for_closure"),
                ClosureRemarks = row.GetStringOrDefault("closure_remarks"),
                ClosureOrderUrl = row.GetStringOrNull("closure_order_url"),
                FinalEmployeeStrength = row.GetInt32OrDefault("final_employee_strength"),
                ClosureStatus = row.GetStringOrDefault("closure_status"),
                InitiatedByName = row.GetStringOrDefault("initiated_by_name"),
                InitiatedDate = row.GetDateTimeOrDefault("initiated_date"),
                VerifiedByName = row.GetStringOrNull("verified_by_name"),
                VerifiedDate = row.GetDateTimeOrNull("verified_date"),
                VerificationRemarks = row.GetStringOrNull("verification_remarks"),
                ApprovedByName = row.GetStringOrNull("approved_by_name"),
                ApprovedDate = row.GetDateTimeOrNull("approved_date"),
                ApprovalRemarks = row.GetStringOrNull("approval_remarks")
            });
        }
        return list;
    }

    public async Task<IReadOnlyList<ContractListItemDto>> GetUpcomingExpiryAsync(int daysAhead, long? departmentId, CancellationToken token)
    {
        var filter = new ContractListFilterRequest
        {
            DepartmentId = departmentId,
            ToDate = DateTime.Today.AddDays(daysAhead),
            PageSize = 100,
            SortBy = "contract_to_date",
            SortDirection = "ASC"
        };
        var res = await GetContractsAsync(filter, token);
        return res.Items.Where(i => i.ContractToDate >= DateTime.Today && (i.ContractStatusId == 5 || i.ContractStatusId == 8)).ToList();
    }

    public async Task<IReadOnlyList<ContractListItemDto>> GetExpiredContractsAsync(long? departmentId, CancellationToken token)
    {
        var filter = new ContractListFilterRequest
        {
            DepartmentId = departmentId,
            StatusId = 9, // Expired
            PageSize = 100,
            SortBy = "contract_to_date",
            SortDirection = "DESC"
        };
        var res = await GetContractsAsync(filter, token);
        return res.Items;
    }

    public async Task<IReadOnlyList<ContractNotificationItemDto>> GetNotificationsAsync(long? departmentId, CancellationToken token)
    {
        var sql = @"
            SELECT n.*, c.contract_no
            FROM contract.tbl_contract_notifications n
            JOIN contract.tbl_contract c ON c.contract_id = n.contract_id
            WHERE (@department_id IS NULL OR n.department_id = @department_id)
            ORDER BY n.generated_date DESC
            LIMIT 50";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["department_id"] = departmentId }, token);
        var list = new List<ContractNotificationItemDto>(dt.Rows.Count);

        foreach (DataRow r in dt.Rows)
        {
            list.Add(new ContractNotificationItemDto
            {
                NotificationId = r.GetInt64OrDefault("notification_id"),
                ContractId = r.GetInt64OrDefault("contract_id"),
                ContractNo = r.GetStringOrDefault("contract_no"),
                DepartmentId = r.GetInt64OrDefault("department_id"),
                AlertStage = r.GetStringOrDefault("alert_stage"),
                DaysRemaining = r.GetInt32OrDefault("days_remaining"),
                Message = r.GetStringOrDefault("message"),
                IsRead = r.GetBooleanOrDefault("is_read"),
                GeneratedDate = r.GetDateTimeOrDefault("generated_date")
            });
        }
        return list;
    }

    public async Task<IReadOnlyList<ContractReportItemDto>> GetReportsAsync(long? departmentId, int? statusId, CancellationToken token)
    {
        var sql = @"
            SELECT c.contract_id, c.contract_no, c.contract_name, d.department_name, t.contract_type_name AS type_name,
                   c.contract_from_date, c.contract_to_date, c.total_employee_strength, c.engaged_employees,
                   c.vacant_positions, c.contract_amount, s.status_name,
                   (c.contract_to_date - CURRENT_DATE) AS days_remaining
            FROM contract.tbl_contract c
            JOIN master.department_master d ON d.department_id = c.department_id AND d.lang_code = 1
            JOIN master.contract_type_master t ON t.contract_type_id = c.contract_type_id AND t.lang_code = 1
            JOIN master.contract_status_master s ON s.status_id = c.contract_status_id AND s.lang_code = 1
            WHERE (CAST(@department_id AS bigint) IS NULL
       OR c.department_id = CAST(@department_id AS bigint))
  AND (CAST(@status_id AS integer) IS NULL
       OR c.contract_status_id = CAST(@status_id AS integer))
            ORDER BY c.department_id, c.contract_from_date DESC";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?>
        {
            ["department_id"] = departmentId,
            ["status_id"] = statusId
        }, token);

        var list = new List<ContractReportItemDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new ContractReportItemDto
            {
                ContractId = r.GetInt64OrDefault("contract_id"),
                ContractNo = r.GetStringOrDefault("contract_no"),
                ContractName = r.GetStringOrDefault("contract_name"),
                DepartmentName = r.GetStringOrDefault("department_name"),
                ContractTypeName = r.GetStringOrDefault("type_name"),
                ContractFromDate = r.GetDateTimeOrDefault("contract_from_date"),
                ContractToDate = r.GetDateTimeOrDefault("contract_to_date"),
                TotalEmployeeStrength = r.GetInt32OrDefault("total_employee_strength"),
                EngagedEmployees = r.GetInt32OrDefault("engaged_employees"),
                VacantPositions = r.GetInt32OrDefault("vacant_positions"),
                ContractAmount = r.GetDecimalOrDefault("contract_amount"),
                StatusName = r.GetStringOrDefault("status_name"),
                DaysRemaining = r.GetInt32OrDefault("days_remaining")
            });
        }
        return list;
    }

    public async Task<long> SaveDocumentAsync(long contractId, string docType, string fileName, string filePath, string ext, long size, string mime, long userId, CancellationToken token)
    {
        var sql = @"
            INSERT INTO contract.tbl_contract_documents (
                contract_id, document_type, file_name, file_path, file_extension, file_size_bytes, mime_type, uploaded_by
            ) VALUES (
                @contract_id, @doc_type, @file_name, @file_path, @file_ext, @file_size, @mime_type, @uploaded_by
            ) RETURNING document_id";

        var parameters = new Dictionary<string, object?>
        {
            ["contract_id"] = contractId,
            ["doc_type"] = docType,
            ["file_name"] = fileName,
            ["file_path"] = filePath,
            ["file_ext"] = ext,
            ["file_size"] = size,
            ["mime_type"] = mime,
            ["uploaded_by"] = userId
        };

        var docId = await dataAccess.ExecuteScalarAsync<long>(sql, parameters, token);
        return docId;
    }

    public async Task<IReadOnlyList<ContractDocumentDto>> GetDocumentsAsync(long contractId, CancellationToken token)
    {
        var sql = @"
            SELECT d.*, u.full_name AS uploaded_by_name
            FROM contract.tbl_contract_documents d
            LEFT JOIN public.mst_user u ON u.user_id = d.uploaded_by
            WHERE d.contract_id = @contract_id
            ORDER BY d.uploaded_date DESC";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["contract_id"] = contractId }, token);
        var list = new List<ContractDocumentDto>(dt.Rows.Count);

        foreach (DataRow r in dt.Rows)
        {
            list.Add(new ContractDocumentDto
            {
                DocumentId = r.GetInt64OrDefault("document_id"),
                ContractId = r.GetInt64OrDefault("contract_id"),
                DocumentType = r.GetStringOrDefault("document_type"),
                FileName = r.GetStringOrDefault("file_name"),
                FilePath = r.GetStringOrDefault("file_path"),
                FileExtension = r.GetStringOrDefault("file_extension"),
                FileSizeBytes = r.GetInt64OrDefault("file_size_bytes"),
                MimeType = r.GetStringOrDefault("mime_type"),
                UploadedByName = r.GetStringOrDefault("uploaded_by_name"),
                UploadedDate = r.GetDateTimeOrDefault("uploaded_date")
            });
        }
        return list;
    }

    public async Task<ContractDocumentDto?> GetDocumentByIdAsync(long documentId, CancellationToken token)
    {
        var sql = @"
            SELECT d.*, u.full_name AS uploaded_by_name
            FROM contract.tbl_contract_documents d
            LEFT JOIN public.mst_user u ON u.user_id = d.uploaded_by
            WHERE d.document_id = @document_id";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["document_id"] = documentId }, token);
        if (dt.Rows.Count == 0) return null;

        var r = dt.Rows[0];
        return new ContractDocumentDto
        {
            DocumentId = r.GetInt64OrDefault("document_id"),
            ContractId = r.GetInt64OrDefault("contract_id"),
            DocumentType = r.GetStringOrDefault("document_type"),
            FileName = r.GetStringOrDefault("file_name"),
            FilePath = r.GetStringOrDefault("file_path"),
            FileExtension = r.GetStringOrDefault("file_extension"),
            FileSizeBytes = r.GetInt64OrDefault("file_size_bytes"),
            MimeType = r.GetStringOrDefault("mime_type"),
            UploadedByName = r.GetStringOrDefault("uploaded_by_name"),
            UploadedDate = r.GetDateTimeOrDefault("uploaded_date")
        };
    }

    public async Task<IReadOnlyList<ContractTaggedEmployeeDto>> GetTaggedEmployeesAsync(long contractId, CancellationToken token)
    {
        const string sql = @"
            SELECT 
                ce.mapping_id,
                ce.contract_id,
                ce.employee_id,
                e.emp_code,
                e.emp_name,
                e.emp_name_hn,
                COALESCE(ce.designation_id, e.designation_id) AS designation_id,
                desig.designation_name,
                e.office_id,
                off.office_name,
                e.official_mobile,
                e.official_email,
                e.joining_date,
                ce.monthly_remuneration,
                ce.appointment_order_no,
                ce.appointment_order_date,
                ce.tagged_by_name,
                ce.tagged_date,
                ce.status,
                ce.remarks
            FROM contract.tbl_contract_employees ce
            JOIN employee.employee_master e ON e.employee_id = ce.employee_id
            LEFT JOIN master.designation_master desig ON desig.designation_id = COALESCE(ce.designation_id, e.designation_id) AND desig.lang_code = 1
            LEFT JOIN master.office_master off ON off.office_id = e.office_id AND off.lang_code = 1
            WHERE ce.contract_id = @contract_id AND ce.status = 'ACTIVE'
            ORDER BY ce.tagged_date DESC, e.emp_name";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["contract_id"] = contractId }, token);
        var list = new List<ContractTaggedEmployeeDto>(dt.Rows.Count);

        foreach (DataRow r in dt.Rows)
        {
            list.Add(new ContractTaggedEmployeeDto
            {
                MappingId = r.GetInt64OrDefault("mapping_id"),
                ContractId = r.GetInt64OrDefault("contract_id"),
                EmployeeId = r.GetInt64OrDefault("employee_id"),
                EmpCode = r.GetStringOrNull("emp_code"),
                EmpName = r.GetStringOrDefault("emp_name"),
                EmpNameHn = r.GetStringOrNull("emp_name_hn"),
                DesignationId = r.GetInt64OrNull("designation_id"),
                DesignationName = r.GetStringOrNull("designation_name"),
                OfficeId = r.GetInt64OrNull("office_id"),
                OfficeName = r.GetStringOrNull("office_name"),
                OfficialMobile = r.GetStringOrNull("official_mobile"),
                OfficialEmail = r.GetStringOrNull("official_email"),
                JoiningDate = r.GetDateTimeOrNull("joining_date"),
                MonthlyRemuneration = r.GetDecimalOrDefault("monthly_remuneration"),
                AppointmentOrderNo = r.GetStringOrNull("appointment_order_no"),
                AppointmentOrderDate = r.GetDateTimeOrNull("appointment_order_date"),
                TaggedByName = r.GetStringOrNull("tagged_by_name"),
                TaggedDate = r.GetDateTimeOrDefault("tagged_date"),
                Status = r.GetStringOrDefault("status", "ACTIVE"),
                Remarks = r.GetStringOrNull("remarks")
            });
        }
        return list;
    }

    public async Task<IReadOnlyList<AvailableEmployeeForContractDto>> GetAvailableEmployeesForContractAsync(long contractId, long departmentId, CancellationToken token)
    {
        const string sql = @"
            SELECT 
                e.employee_id,
                e.emp_code,
                e.emp_name,
                e.emp_name_hn,
                e.contract_no AS current_contract_no,
                e.designation_id,
                desig.designation_name,
                e.office_id,
                off.office_name,
                e.official_mobile,
                e.joining_date
            FROM employee.employee_master e
            LEFT JOIN master.designation_master desig ON desig.designation_id = e.designation_id AND desig.lang_code = 1
            LEFT JOIN master.office_master off ON off.office_id = e.office_id AND off.lang_code = 1
            WHERE e.department_id = @department_id
              AND e.employee_id NOT IN (
                  SELECT employee_id 
                  FROM contract.tbl_contract_employees 
                  WHERE contract_id = @contract_id AND status = 'ACTIVE'
              )
            ORDER BY e.emp_name";

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?>
        {
            ["contract_id"] = contractId,
            ["department_id"] = departmentId
        }, token);

        var list = new List<AvailableEmployeeForContractDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new AvailableEmployeeForContractDto
            {
                EmployeeId = r.GetInt64OrDefault("employee_id"),
                EmpCode = r.GetStringOrNull("emp_code"),
                EmpName = r.GetStringOrDefault("emp_name"),
                EmpNameHn = r.GetStringOrNull("emp_name_hn"),
                CurrentContractNo = r.GetStringOrNull("current_contract_no"),
                DesignationId = r.GetInt64OrNull("designation_id"),
                DesignationName = r.GetStringOrNull("designation_name"),
                OfficeId = r.GetInt64OrNull("office_id"),
                OfficeName = r.GetStringOrNull("office_name"),
                OfficialMobile = r.GetStringOrNull("official_mobile"),
                JoiningDate = r.GetDateTimeOrNull("joining_date")
            });
        }
        return list;
    }

    public async Task<TagEmployeesResultDto> TagEmployeesToContractAsync(
        long contractId, TagEmployeesRequestDto dto, long actorId, string actorName, CancellationToken token)
    {
        if (dto.EmployeeIds == null || dto.EmployeeIds.Count == 0)
        {
            throw new ArgumentException("At least one employee must be selected for tagging.");
        }

        // 1. Fetch Contract Details
        const string contractSql = @"
            SELECT contract_id, contract_no, department_id, contract_type_id, 
                   contract_from_date, contract_to_date, total_employee_strength, 
                   engaged_employees, vacant_positions, contract_status_id
            FROM contract.tbl_contract
            WHERE contract_id = @contract_id";

        var contractDt = await dataAccess.GetDataTableAsync(contractSql, new Dictionary<string, object?> { ["contract_id"] = contractId }, token);
        if (contractDt.Rows.Count == 0)
        {
            throw new InvalidOperationException($"Contract with ID {contractId} not found.");
        }

        var cRow = contractDt.Rows[0];
        var contractNo = cRow.GetStringOrDefault("contract_no");
        var deptId = cRow.GetInt64OrDefault("department_id");
        var statusId = cRow.GetInt32OrDefault("contract_status_id");
        var totalStrength = cRow.GetInt32OrDefault("total_employee_strength");

        // 2. Count current active tagged employees
        const string currentTaggedCountSql = @"
            SELECT COUNT(*) 
            FROM contract.tbl_contract_employees 
            WHERE contract_id = @contract_id AND status = 'ACTIVE'";
        var currentEngaged = await dataAccess.ExecuteScalarAsync<int>(currentTaggedCountSql, 
            new Dictionary<string, object?> { ["contract_id"] = contractId }, token);

        // Filter out employees already active in this contract
        const string existingTaggedSql = @"
            SELECT employee_id 
            FROM contract.tbl_contract_employees 
            WHERE contract_id = @contract_id AND status = 'ACTIVE'";
        var existingDt = await dataAccess.GetDataTableAsync(existingTaggedSql, new Dictionary<string, object?> { ["contract_id"] = contractId }, token);
        var alreadyTaggedSet = new HashSet<long>(existingDt.Rows.Cast<DataRow>().Select(r => Convert.ToInt64(r["employee_id"])));

        var toTagIds = dto.EmployeeIds.Where(id => !alreadyTaggedSet.Contains(id)).Distinct().ToList();
        if (toTagIds.Count == 0)
        {
            throw new InvalidOperationException("All selected employee(s) are already tagged to this contract.");
        }

        if (currentEngaged + toTagIds.Count > totalStrength)
        {
            throw new InvalidOperationException(
                $"Cannot tag {toTagIds.Count} employee(s). Exceeds sanctioned contract strength of {totalStrength}. Currently engaged: {currentEngaged}, Available vacancies: {Math.Max(0, totalStrength - currentEngaged)}.");
        }

        // 3. Verify all employees belong to the same department
        var idListString = string.Join(",", toTagIds);
        var empVerifySql = $@"
            SELECT employee_id, emp_name, department_id 
            FROM employee.employee_master 
            WHERE employee_id IN ({idListString})";

        var empDt = await dataAccess.GetDataTableAsync(empVerifySql, new Dictionary<string, object?>(), token);
        var foundEmpIds = new HashSet<long>();
        foreach (DataRow er in empDt.Rows)
        {
            var empDept = er.GetInt64OrDefault("department_id");
            if (empDept != deptId)
            {
                throw new InvalidOperationException($"Employee #{er["employee_id"]} ({er["emp_name"]}) does not belong to the contract's department.");
            }
            foundEmpIds.Add(Convert.ToInt64(er["employee_id"]));
        }

        var missing = toTagIds.FirstOrDefault(id => !foundEmpIds.Contains(id));
        if (missing != 0)
        {
            throw new InvalidOperationException($"Employee #{missing} not found.");
        }

        // 4. Tag employees in tbl_contract_employees
        const string upsertSql = @"
            INSERT INTO contract.tbl_contract_employees (
                contract_id, employee_id, monthly_remuneration, appointment_order_no,
                appointment_order_date, tagged_by, tagged_by_name, tagged_date, status, remarks
            ) VALUES (
                @contract_id, @employee_id, @salary, @order_no,
                @order_date, @actor_id, @actor_name, CURRENT_TIMESTAMP, 'ACTIVE', @remarks
            )
            ON CONFLICT (contract_id, employee_id) DO UPDATE SET
                monthly_remuneration = EXCLUDED.monthly_remuneration,
                appointment_order_no = EXCLUDED.appointment_order_no,
                appointment_order_date = EXCLUDED.appointment_order_date,
                tagged_by = EXCLUDED.tagged_by,
                tagged_by_name = EXCLUDED.tagged_by_name,
                tagged_date = CURRENT_TIMESTAMP,
                status = 'ACTIVE',
                remarks = EXCLUDED.remarks";

        foreach (var empId in toTagIds)
        {
            await dataAccess.ExecuteNonQueryAsync(upsertSql, new Dictionary<string, object?>
            {
                ["contract_id"] = contractId,
                ["employee_id"] = empId,
                ["salary"] = dto.MonthlyPay ?? 0m,
                ["order_no"] = dto.AppointmentOrderNo,
                ["order_date"] = dto.AppointmentOrderDate.HasValue ? DateOnly.FromDateTime(dto.AppointmentOrderDate.Value) : (object?)null,
                ["actor_id"] = actorId,
                ["actor_name"] = actorName,
                ["remarks"] = dto.Remarks
            }, token);
        }

        // 5. Update contract.tbl_contract engaged count (vacant_positions is GENERATED ALWAYS)
        const string updateContractCountsSql = @"
            UPDATE contract.tbl_contract
            SET 
                engaged_employees = (SELECT COUNT(*) FROM contract.tbl_contract_employees WHERE contract_id = @contract_id AND status = 'ACTIVE'),
                updated_date = CURRENT_TIMESTAMP
            WHERE contract_id = @contract_id
            RETURNING total_employee_strength, engaged_employees, vacant_positions";

        var countDt = await dataAccess.GetDataTableAsync(updateContractCountsSql, new Dictionary<string, object?> { ["contract_id"] = contractId }, token);
        var finalStrength = totalStrength;
        var finalEngaged = currentEngaged + toTagIds.Count;
        var finalVacant = Math.Max(0, totalStrength - finalEngaged);

        if (countDt.Rows.Count > 0)
        {
            finalStrength = countDt.Rows[0].GetInt32OrDefault("total_employee_strength");
            finalEngaged = countDt.Rows[0].GetInt32OrDefault("engaged_employees");
            finalVacant = countDt.Rows[0].GetInt32OrDefault("vacant_positions");
        }

        // 6. Record in tbl_contract_history
        const string histSql = @"
            INSERT INTO contract.tbl_contract_history (
                contract_id, action_type, action_title, action_description, old_status, new_status, performed_by, performed_by_name, performed_date
            ) VALUES (
                @contract_id, 'EMPLOYEES_TAGGED', 'Employees Tagged to Contract', @remarks, 'Active', 'Active', @actor_id, @actor_name, CURRENT_TIMESTAMP
            )";

        var historyRemarks = $"Tagged {toTagIds.Count} employee(s) (IDs: {string.Join(", ", toTagIds)}) to Contract {contractNo}.";
        if (!string.IsNullOrWhiteSpace(dto.Remarks))
        {
            historyRemarks += $" Remarks: {dto.Remarks}";
        }

        await dataAccess.ExecuteNonQueryAsync(histSql, new Dictionary<string, object?>
        {
            ["contract_id"] = contractId,
            ["remarks"] = historyRemarks,
            ["actor_id"] = actorId,
            ["actor_name"] = actorName
        }, token);

        return new TagEmployeesResultDto
        {
            ContractId = contractId,
            ContractNo = contractNo,
            TaggedCount = toTagIds.Count,
            TotalStrength = finalStrength,
            TotalEngaged = finalEngaged,
            VacantPositions = finalVacant,
            TaggedEmployeeIds = toTagIds
        };
    }

    public async Task<bool> UntagEmployeeFromContractAsync(
        long contractId, long employeeId, string? reason, long actorId, string actorName, CancellationToken token)
    {
        const string checkSql = @"
            SELECT ce.mapping_id, c.contract_no, c.contract_status_id, e.emp_name
            FROM contract.tbl_contract_employees ce
            JOIN contract.tbl_contract c ON c.contract_id = ce.contract_id
            JOIN employee.employee_master e ON e.employee_id = ce.employee_id
            WHERE ce.contract_id = @contract_id AND ce.employee_id = @employee_id AND ce.status = 'ACTIVE'";

        var dt = await dataAccess.GetDataTableAsync(checkSql, new Dictionary<string, object?>
        {
            ["contract_id"] = contractId,
            ["employee_id"] = employeeId
        }, token);

        if (dt.Rows.Count == 0) return false;

        var row = dt.Rows[0];
        var contractNo = row.GetStringOrDefault("contract_no");
        var statusId = row.GetInt32OrDefault("contract_status_id");
        var empName = row.GetStringOrDefault("emp_name");

        const string updateSql = @"
            UPDATE contract.tbl_contract_employees
            SET status = 'INACTIVE', remarks = COALESCE(@reason, remarks), tagged_date = CURRENT_TIMESTAMP
            WHERE contract_id = @contract_id AND employee_id = @employee_id";

        await dataAccess.ExecuteNonQueryAsync(updateSql, new Dictionary<string, object?>
        {
            ["contract_id"] = contractId,
            ["employee_id"] = employeeId,
            ["reason"] = string.IsNullOrWhiteSpace(reason) ? "Untagged from contract" : reason
        }, token);

        // Update counts in tbl_contract (vacant_positions is GENERATED ALWAYS)
        const string countSql = @"
            UPDATE contract.tbl_contract
            SET 
                engaged_employees = (SELECT COUNT(*) FROM contract.tbl_contract_employees WHERE contract_id = @contract_id AND status = 'ACTIVE'),
                updated_date = CURRENT_TIMESTAMP
            WHERE contract_id = @contract_id";

        await dataAccess.ExecuteNonQueryAsync(countSql, new Dictionary<string, object?> { ["contract_id"] = contractId }, token);

        // History
        const string histSql = @"
            INSERT INTO contract.tbl_contract_history (
                contract_id, action_type, action_title, action_description, old_status, new_status, performed_by, performed_by_name, performed_date
            ) VALUES (
                @contract_id, 'EMPLOYEE_UNTAGGED', 'Employee Untagged from Contract', @remarks, 'Active', 'Active', @actor_id, @actor_name, CURRENT_TIMESTAMP
            )";

        await dataAccess.ExecuteNonQueryAsync(histSql, new Dictionary<string, object?>
        {
            ["contract_id"] = contractId,
            ["remarks"] = $"Untagged Employee #{employeeId} ({empName}) from Contract {contractNo}. Reason: {reason ?? "N/A"}",
            ["actor_id"] = actorId,
            ["actor_name"] = actorName
        }, token);

        return true;
    }
}
