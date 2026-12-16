using System.Data;
using HRMSAPI.AppCode;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;

namespace HRMSAPI.DAL.Transfer;

public sealed class TransferRepository(PostgreSqlDataAccess dataAccess) : ITransferRepository
{
    public async Task<TransferMasterDataDto> GetMasterDataAsync(short langCode, CancellationToken token)
    {
        var dtDepts = await dataAccess.GetDataTableAsync(
            "SELECT department_id, department_code, department_name FROM master.department_master WHERE is_active = true AND lang_code = @lang ORDER BY department_name",
            new Dictionary<string, object?> { ["lang"] = langCode }, token);

        var dtDesgs = await dataAccess.GetDataTableAsync(
            "SELECT designation_id, designation_name FROM master.designation_master WHERE lang_code = @lang ORDER BY designation_name",
            new Dictionary<string, object?> { ["lang"] = langCode }, token);

        var dtDists = await dataAccess.GetDataTableAsync(
            "SELECT district_id, district_name FROM master.district_master WHERE lang_code = @lang ORDER BY district_name",
            new Dictionary<string, object?> { ["lang"] = langCode }, token);

        var dtBlocks = await dataAccess.GetDataTableAsync(
            "SELECT block_id, block_name, district_id FROM master.block_master WHERE lang_code = @lang ORDER BY block_name",
            new Dictionary<string, object?> { ["lang"] = langCode }, token);

        var dtOffices = await dataAccess.GetDataTableAsync(
            "SELECT office_id, office_name, department_id FROM master.office_master WHERE lang_code = @lang ORDER BY office_name",
            new Dictionary<string, object?> { ["lang"] = langCode }, token);

        var dtStatuses = await dataAccess.GetDataTableAsync(
            "SELECT status_id, status_code, status_name, badge_class FROM transfer.transfer_status_master WHERE is_active = true AND lang_code = @lang ORDER BY status_id",
            new Dictionary<string, object?> { ["lang"] = langCode }, token);

        var depts = new List<TransferDepartmentDto>(dtDepts.Rows.Count);
        foreach (DataRow r in dtDepts.Rows)
        {
            depts.Add(new TransferDepartmentDto
            {
                DepartmentId = r.GetInt64OrDefault("department_id"),
                DepartmentCode = r.GetStringOrDefault("department_code"),
                DepartmentName = r.GetStringOrDefault("department_name")
            });
        }

        var desgs = new List<TransferDesignationDto>(dtDesgs.Rows.Count);
        foreach (DataRow r in dtDesgs.Rows)
        {
            desgs.Add(new TransferDesignationDto
            {
                DesignationId = r.GetInt64OrDefault("designation_id"),
                DesignationName = r.GetStringOrDefault("designation_name")
            });
        }

        var dists = new List<TransferDistrictDto>(dtDists.Rows.Count);
        foreach (DataRow r in dtDists.Rows)
        {
            dists.Add(new TransferDistrictDto
            {
                DistrictId = r.GetInt64OrDefault("district_id"),
                DistrictName = r.GetStringOrDefault("district_name")
            });
        }

        var blocks = new List<TransferBlockDto>(dtBlocks.Rows.Count);
        foreach (DataRow r in dtBlocks.Rows)
        {
            blocks.Add(new TransferBlockDto
            {
                BlockId = r.GetInt64OrDefault("block_id"),
                BlockName = r.GetStringOrDefault("block_name"),
                DistrictId = r.GetInt64OrDefault("district_id")
            });
        }

        var offices = new List<TransferOfficeDto>(dtOffices.Rows.Count);
        foreach (DataRow r in dtOffices.Rows)
        {
            offices.Add(new TransferOfficeDto
            {
                OfficeId = r.GetInt64OrDefault("office_id"),
                OfficeName = r.GetStringOrDefault("office_name"),
                DepartmentId = r.GetInt64OrNull("department_id")
            });
        }

        var statuses = new List<TransferStatusDto>(dtStatuses.Rows.Count);
        foreach (DataRow r in dtStatuses.Rows)
        {
            statuses.Add(new TransferStatusDto
            {
                StatusId = r.GetInt32OrDefault("status_id"),
                StatusCode = r.GetStringOrDefault("status_code"),
                StatusName = r.GetStringOrDefault("status_name"),
                BadgeClass = r.GetStringOrDefault("badge_class")
            });
        }

        return new TransferMasterDataDto
        {
            Departments = depts,
            Designations = desgs,
            Districts = dists,
            Blocks = blocks,
            Offices = offices,
            Statuses = statuses
        };
    }

    public async Task<IReadOnlyList<PostVacancyDto>> GetVacanciesAsync(long? departmentId, long? designationId, long? districtId, long? blockId, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_get_available_vacancies(@dept, @desg, @dist, @blk)",
            new Dictionary<string, object?>
            {
                ["dept"] = departmentId,
                ["desg"] = designationId,
                ["dist"] = districtId,
                ["blk"] = blockId
            }, token);

        var list = new List<PostVacancyDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new PostVacancyDto
            {
                VacancyId = r.GetInt64OrDefault("vacancy_id"),
                DepartmentId = r.GetInt64OrDefault("department_id"),
                DepartmentName = r.GetStringOrDefault("department_name"),
                DesignationId = r.GetInt64OrDefault("designation_id"),
                DesignationName = r.GetStringOrDefault("designation_name"),
                DistrictId = r.GetInt64OrDefault("district_id"),
                DistrictName = r.GetStringOrDefault("district_name"),
                BlockId = r.GetInt64OrDefault("block_id"),
                BlockName = r.GetStringOrDefault("block_name"),
                OfficeId = r.GetInt64OrDefault("office_id"),
                OfficeName = r.GetStringOrDefault("office_name"),
                PostingLocation = r.GetStringOrDefault("posting_location"),
                SanctionedStrength = r.GetInt32OrDefault("sanctioned_strength"),
                FilledPositions = r.GetInt32OrDefault("filled_positions"),
                ReservedPositions = r.GetInt32OrDefault("reserved_positions"),
                AvailablePositions = r.GetInt32OrDefault("available_positions"),
                VacancyStatus = r.GetStringOrDefault("vacancy_status")
            });
        }
        return list;
    }

    public async Task<EmployeeCurrentPostingDto?> GetEmployeeCurrentPostingAsync(long employeeId, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_get_employee_current_posting(@emp_id)",
            new Dictionary<string, object?> { ["emp_id"] = employeeId }, token);

        if (dt.Rows.Count == 0) return null;
        var r = dt.Rows[0];
        return new EmployeeCurrentPostingDto
        {
            EmployeeId = r.GetInt64OrDefault("employee_id"),
            EmployeeName = r.GetStringOrDefault("emp_name"),
            EmployeeCode = r.GetStringOrDefault("emp_code"),
            OfficialMobile = r.GetStringOrNull("official_mobile"),
            OfficialEmail = r.GetStringOrNull("official_email"),
            DepartmentId = r.GetInt64OrDefault("department_id"),
            DepartmentName = r.GetStringOrDefault("department_name"),
            DesignationId = r.GetInt64OrDefault("designation_id"),
            DesignationName = r.GetStringOrDefault("designation_name"),
            OfficeId = r.GetInt64OrDefault("office_id"),
            OfficeName = r.GetStringOrDefault("office_name"),
            DistrictId = r.GetInt64OrDefault("district_id"),
            DistrictName = r.GetStringOrDefault("district_name"),
            BlockId = r.GetInt64OrDefault("block_id"),
            BlockName = r.GetStringOrDefault("block_name"),
            PostingLocation = r.GetStringOrDefault("posting_location"),
            JoiningDate = r["joining_date"] is DBNull ? null : Convert.ToDateTime(r["joining_date"]),
            ReportingOfficialId = r.GetInt64OrNull("reporting_official_id"),
            ReportingOfficialName = r.GetStringOrNull("reporting_official_name"),
            RecordStatus = r.GetStringOrDefault("record_status")
        };
    }

    public async Task<(bool Success, string Message, long RequestId, string RequestNumber)> SubmitTransferRequestAsync(
        long employeeId, SubmitTransferRequestDto dto, long createdBy, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_submit_employee_transfer_request(@emp, @req_dept, @req_desg, @req_dist, @req_blk, @req_off, @req_loc, @req_vac, @reason, @remarks, @created_by)",
            new Dictionary<string, object?>
            {
                ["emp"] = employeeId,
                ["req_dept"] = dto.RequestedDepartmentId,
                ["req_desg"] = dto.RequestedDesignationId,
                ["req_dist"] = dto.RequestedDistrictId,
                ["req_blk"] = dto.RequestedBlockId,
                ["req_off"] = dto.RequestedOfficeId,
                ["req_loc"] = dto.RequestedPostingLocation,
                ["req_vac"] = dto.RequestedVacancyId,
                ["reason"] = dto.TransferReason,
                ["remarks"] = dto.EmployeeRemarks,
                ["created_by"] = createdBy
            }, token);

        if (dt.Rows.Count == 0) return (false, "No response returned from database function.", 0, string.Empty);
        var r = dt.Rows[0];
        return (
            Convert.ToBoolean(r["success"]),
            r.GetStringOrDefault("message"),
            r.GetInt64OrDefault("transfer_request_id"),
            r.GetStringOrDefault("request_number")
        );
    }

    public async Task<(bool Success, string Message, long RequestId, string RequestNumber)> InitiateAdministrativeTransferAsync(
        AdministrativeTransferDto dto, long createdBy, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_initiate_administrative_transfer(@emp, @req_dept, @req_desg, @req_dist, @req_blk, @req_off, @req_loc, @req_vac, @remarks, @created_by)",
            new Dictionary<string, object?>
            {
                ["emp"] = dto.EmployeeId,
                ["req_dept"] = dto.RequestedDepartmentId,
                ["req_desg"] = dto.RequestedDesignationId,
                ["req_dist"] = dto.RequestedDistrictId,
                ["req_blk"] = dto.RequestedBlockId,
                ["req_off"] = dto.RequestedOfficeId,
                ["req_loc"] = dto.RequestedPostingLocation,
                ["req_vac"] = dto.RequestedVacancyId,
                ["remarks"] = dto.AdminRemarks,
                ["created_by"] = createdBy
            }, token);

        if (dt.Rows.Count == 0) return (false, "No response returned from database function.", 0, string.Empty);
        var r = dt.Rows[0];
        return (
            Convert.ToBoolean(r["success"]),
            r.GetStringOrDefault("message"),
            r.GetInt64OrDefault("transfer_request_id"),
            r.GetStringOrDefault("request_number")
        );
    }

    public async Task<PagedResult<EmployeeTransferRequestItemDto>> GetTransferRequestsAsync(TransferListFilterRequest filter, CancellationToken token)
    {
        var conditions = new List<string>();
        var parameters = new Dictionary<string, object?>();

        if (filter.DepartmentId.HasValue && filter.DepartmentId > 0)
        {
            conditions.Add("(current_department_id = @dept OR requested_department_id = @dept)");
            parameters["dept"] = filter.DepartmentId.Value;
        }

        if (filter.DistrictId.HasValue && filter.DistrictId > 0)
        {
            conditions.Add("(current_district_id = @dist OR requested_district_id = @dist)");
            parameters["dist"] = filter.DistrictId.Value;
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            conditions.Add("workflow_status = @status");
            parameters["status"] = filter.Status.Trim();
        }

        if (!string.IsNullOrWhiteSpace(filter.TransferType))
        {
            conditions.Add("transfer_type = @trf_type");
            parameters["trf_type"] = filter.TransferType.Trim();
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            conditions.Add("(request_number ILIKE @search OR emp_name ILIKE @search OR emp_code ILIKE @search OR current_district_name ILIKE @search OR requested_district_name ILIKE @search)");
            parameters["search"] = $"%{filter.SearchText.Trim()}%";
        }

        if (filter.FromDate.HasValue)
        {
            conditions.Add("request_date >= @from_date");
            parameters["from_date"] = filter.FromDate.Value.Date;
        }

        if (filter.ToDate.HasValue)
        {
            conditions.Add("request_date <= @to_date");
            parameters["to_date"] = filter.ToDate.Value.Date;
        }

        var whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : string.Empty;

        // Count total
        var countSql = $"SELECT COUNT(*) FROM transfer.vw_active_transfer_requests {whereClause}";
        var totalCount = await dataAccess.ExecuteScalarAsync<long>(countSql, parameters, token);

        // Fetch page
        var page = filter.PageNumber <= 0 ? 1 : filter.PageNumber;
        var size = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var offset = (page - 1) * size;
        parameters["limit"] = size;
        parameters["offset"] = offset;

        var dataSql = $"SELECT * FROM transfer.vw_active_transfer_requests {whereClause} ORDER BY request_date DESC, transfer_request_id DESC LIMIT @limit OFFSET @offset";
        var dt = await dataAccess.GetDataTableAsync(dataSql, parameters, token);

        var items = new List<EmployeeTransferRequestItemDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            items.Add(MapRequestRow(r));
        }

        return new PagedResult<EmployeeTransferRequestItemDto>
        {
            Items = items,
            TotalCount = (int)totalCount,
            PageNumber = page,
            PageSize = size
        };
    }

    public async Task<EmployeeTransferRequestItemDto?> GetTransferRequestByIdAsync(long id, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.vw_active_transfer_requests WHERE transfer_request_id = @id",
            new Dictionary<string, object?> { ["id"] = id }, token);

        if (dt.Rows.Count == 0) return null;
        return MapRequestRow(dt.Rows[0]);
    }

    public async Task<(bool Success, string Message, string NewStatus)> VerifyTransferRequestAsync(
        long requestId, long verifierId, string verifierName, string action, string remarks, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_verify_transfer_request(@id, @v_id, @v_name, @action, @remarks)",
            new Dictionary<string, object?>
            {
                ["id"] = requestId,
                ["v_id"] = verifierId,
                ["v_name"] = verifierName,
                ["action"] = action,
                ["remarks"] = remarks
            }, token);

        if (dt.Rows.Count == 0) return (false, "No response returned from database function.", string.Empty);
        var r = dt.Rows[0];
        return (
            Convert.ToBoolean(r["success"]),
            r.GetStringOrDefault("message"),
            r.GetStringOrDefault("new_status")
        );
    }

    public async Task<(bool Success, string Message, string NewStatus)> ApproveTransferRequestAsync(
        long requestId, long approverId, string approverName, string action, string remarks, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_approve_transfer_request(@id, @a_id, @a_name, @action, @remarks)",
            new Dictionary<string, object?>
            {
                ["id"] = requestId,
                ["a_id"] = approverId,
                ["a_name"] = approverName,
                ["action"] = action,
                ["remarks"] = remarks
            }, token);

        if (dt.Rows.Count == 0) return (false, "No response returned from database function.", string.Empty);
        var r = dt.Rows[0];
        return (
            Convert.ToBoolean(r["success"]),
            r.GetStringOrDefault("message"),
            r.GetStringOrDefault("new_status")
        );
    }

    public async Task<(bool Success, string Message, long OrderId, string OrderNumber)> GenerateTransferOrderAsync(
        long requestId, DateTime effectiveDate, string? docPath, string? remarks, long generatedBy, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_generate_transfer_order(@id, @eff_date::date, @doc, @remarks, @gen_by)",
            new Dictionary<string, object?>
            {
                ["id"] = requestId,
                ["eff_date"] = effectiveDate.Date,
                ["doc"] = docPath,
                ["remarks"] = remarks,
                ["gen_by"] = generatedBy
            }, token);

        if (dt.Rows.Count == 0) return (false, "No response returned from database function.", 0, string.Empty);
        var r = dt.Rows[0];
        return (
            Convert.ToBoolean(r["success"]),
            r.GetStringOrDefault("message"),
            r.GetInt64OrDefault("transfer_order_id"),
            r.GetStringOrDefault("order_number")
        );
    }

    public async Task<(bool Success, string Message, long RelievingId)> SubmitRelievingAsync(
        SubmitRelievingDto dto, long recordedBy, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_submit_relieving_details(@order_id, @rel_date::date, @ref_no, @doc, @remarks, @charge_to, @rec_by)",
            new Dictionary<string, object?>
            {
                ["order_id"] = dto.TransferOrderId,
                ["rel_date"] = dto.RelievingDate.Date,
                ["ref_no"] = dto.RelievingReferenceNumber,
                ["doc"] = dto.RelievingDocument,
                ["remarks"] = dto.Remarks,
                ["charge_to"] = dto.ChargeHandedOverTo,
                ["rec_by"] = recordedBy
            }, token);

        if (dt.Rows.Count == 0) return (false, "No response returned from database function.", 0);
        var r = dt.Rows[0];
        return (
            Convert.ToBoolean(r["success"]),
            r.GetStringOrDefault("message"),
            r.GetInt64OrDefault("relieving_id")
        );
    }

    public async Task<(bool Success, string Message, long JoiningId)> SubmitJoiningAsync(
        SubmitJoiningDto dto, long recordedBy, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_submit_joining_details(@order_id, @join_date::date, @ref_no, @doc, @remarks, @charge_from, @rec_by)",
            new Dictionary<string, object?>
            {
                ["order_id"] = dto.TransferOrderId,
                ["join_date"] = dto.JoiningDate.Date,
                ["ref_no"] = dto.JoiningReferenceNumber,
                ["doc"] = dto.JoiningDocument,
                ["remarks"] = dto.Remarks,
                ["charge_from"] = dto.ChargeTakenOverFrom,
                ["rec_by"] = recordedBy
            }, token);

        if (dt.Rows.Count == 0) return (false, "No response returned from database function.", 0);
        var r = dt.Rows[0];
        return (
            Convert.ToBoolean(r["success"]),
            r.GetStringOrDefault("message"),
            r.GetInt64OrDefault("joining_id")
        );
    }

    public async Task<IReadOnlyList<TransferTimelineDto>> GetEmployeeTransferHistoryAsync(long employeeId, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_get_employee_transfer_history(@emp)",
            new Dictionary<string, object?> { ["emp"] = employeeId }, token);

        var list = new List<TransferTimelineDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new TransferTimelineDto
            {
                TransferRequestId = r.GetInt64OrDefault("transfer_request_id"),
                RequestNumber = r.GetStringOrDefault("request_number"),
                TransferType = r.GetStringOrDefault("transfer_type"),
                RequestDate = Convert.ToDateTime(r["request_date"]),
                WorkflowStatus = r.GetStringOrDefault("workflow_status"),
                CurrentDeptName = r.GetStringOrDefault("current_dept_name"),
                CurrentDistName = r.GetStringOrDefault("current_dist_name"),
                TargetDeptName = r.GetStringOrDefault("target_dept_name"),
                TargetDistName = r.GetStringOrDefault("target_dist_name"),
                OrderNumber = r.GetStringOrNull("order_number"),
                OrderDate = r["order_date"] is DBNull ? null : Convert.ToDateTime(r["order_date"]),
                RelievingDate = r["relieving_date"] is DBNull ? null : Convert.ToDateTime(r["relieving_date"]),
                JoiningDate = r["joining_date"] is DBNull ? null : Convert.ToDateTime(r["joining_date"]),
                TransferReason = r.GetStringOrDefault("transfer_reason")
            });
        }
        return list;
    }

    public async Task<IReadOnlyList<EmployeePostingHistoryDto>> GetPostingHistoryAsync(long? employeeId, long? departmentId, CancellationToken token)
    {
        var sql = """
            SELECT h.*, e.emp_name,
                   d1.department_name AS prev_dept_name, desg1.designation_name AS prev_desg_name, dist1.district_name AS prev_dist_name, blk1.block_name AS prev_blk_name,
                   d2.department_name AS new_dept_name, desg2.designation_name AS new_desg_name, dist2.district_name AS new_dist_name, blk2.block_name AS new_blk_name,
                   o.order_number
            FROM transfer.employee_posting_history h
            JOIN employee.employee_master e ON e.employee_id = h.employee_id
            LEFT JOIN master.department_master d1 ON d1.department_id = h.previous_department_id AND d1.lang_code = 1
            LEFT JOIN master.designation_master desg1 ON desg1.designation_id = h.previous_designation_id AND desg1.lang_code = 1
            LEFT JOIN master.district_master dist1 ON dist1.district_id = h.previous_district_id AND dist1.lang_code = 1
            LEFT JOIN master.block_master blk1 ON blk1.block_id = h.previous_block_id AND blk1.lang_code = 1
            LEFT JOIN master.department_master d2 ON d2.department_id = h.new_department_id AND d2.lang_code = 1
            LEFT JOIN master.designation_master desg2 ON desg2.designation_id = h.new_designation_id AND desg2.lang_code = 1
            LEFT JOIN master.district_master dist2 ON dist2.district_id = h.new_district_id AND dist2.lang_code = 1
            LEFT JOIN master.block_master blk2 ON blk2.block_id = h.new_block_id AND blk2.lang_code = 1
            LEFT JOIN transfer.transfer_order o ON o.transfer_order_id = h.transfer_order_id
            WHERE (@emp_id IS NULL OR h.employee_id = @emp_id)
              AND (@dept_id IS NULL OR h.new_department_id = @dept_id)
            ORDER BY h.joining_date DESC, h.posting_history_id DESC
            """;

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?>
        {
            ["emp_id"] = employeeId,
            ["dept_id"] = departmentId
        }, token);

        var list = new List<EmployeePostingHistoryDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new EmployeePostingHistoryDto
            {
                PostingHistoryId = r.GetInt64OrDefault("posting_history_id"),
                EmployeeId = r.GetInt64OrDefault("employee_id"),
                EmployeeName = r.GetStringOrDefault("emp_name"),
                PreviousDepartmentName = r.GetStringOrDefault("prev_dept_name"),
                PreviousDesignationName = r.GetStringOrDefault("prev_desg_name"),
                PreviousDistrictName = r.GetStringOrDefault("prev_dist_name"),
                PreviousBlockName = r.GetStringOrNull("prev_blk_name"),
                PreviousPostingLocation = r.GetStringOrNull("previous_posting_location"),
                NewDepartmentName = r.GetStringOrDefault("new_dept_name"),
                NewDesignationName = r.GetStringOrDefault("new_desg_name"),
                NewDistrictName = r.GetStringOrDefault("new_dist_name"),
                NewBlockName = r.GetStringOrNull("new_blk_name"),
                NewPostingLocation = r.GetStringOrNull("new_posting_location"),
                TransferOrderId = r.GetInt64OrNull("transfer_order_id"),
                OrderNumber = r.GetStringOrNull("order_number"),
                RelievingDate = Convert.ToDateTime(r["relieving_date"]),
                JoiningDate = Convert.ToDateTime(r["joining_date"]),
                EffectiveDate = Convert.ToDateTime(r["effective_date"]),
                CreatedOn = Convert.ToDateTime(r["created_on"])
            });
        }
        return list;
    }

    public async Task<TransferDashboardStatsDto> GetDashboardStatsAsync(long? departmentId, CancellationToken token)
    {
        var dt = await dataAccess.GetDataTableAsync(
            "SELECT * FROM transfer.fn_get_transfer_dashboard_stats(@dept)",
            new Dictionary<string, object?> { ["dept"] = departmentId }, token);

        if (dt.Rows.Count == 0) return new TransferDashboardStatsDto();
        var r = dt.Rows[0];
        return new TransferDashboardStatsDto
        {
            TotalRequests = r.GetInt64OrDefault("total_requests"),
            PendingVerification = r.GetInt64OrDefault("pending_verification"),
            PendingApproval = r.GetInt64OrDefault("pending_approval"),
            ApprovedOrdersPending = r.GetInt64OrDefault("approved_orders_pending"),
            PendingRelieving = r.GetInt64OrDefault("pending_relieving"),
            PendingJoining = r.GetInt64OrDefault("pending_joining"),
            CompletedTransfers = r.GetInt64OrDefault("completed_transfers"),
            TotalVacancies = r.GetInt64OrDefault("total_vacancies"),
            AvailableVacancies = r.GetInt64OrDefault("available_vacancies")
        };
    }

    public async Task<IReadOnlyList<DistrictTransferSummaryDto>> GetDistrictReportAsync(long? departmentId, CancellationToken token)
    {
        var sql = """
            SELECT dist.district_id, dist.district_name,
                   COUNT(r_in.transfer_request_id) AS inflow_count,
                   COUNT(r_out.transfer_request_id) AS outflow_count,
                   COALESCE(SUM(v.available_positions), 0)::int AS vacancies_available,
                   COUNT(r_comp.transfer_request_id) AS completed_count
            FROM master.district_master dist
            LEFT JOIN transfer.employee_transfer_request r_in 
                ON r_in.requested_district_id = dist.district_id 
                AND (@dept IS NULL OR r_in.requested_department_id = @dept)
            LEFT JOIN transfer.employee_transfer_request r_out 
                ON r_out.current_district_id = dist.district_id 
                AND (@dept IS NULL OR r_out.current_department_id = @dept)
            LEFT JOIN transfer.post_vacancy v 
                ON v.district_id = dist.district_id AND v.is_active = true 
                AND (@dept IS NULL OR v.department_id = @dept)
            LEFT JOIN transfer.employee_transfer_request r_comp 
                ON (r_comp.requested_district_id = dist.district_id OR r_comp.current_district_id = dist.district_id) 
                AND r_comp.workflow_status = 'COMPLETED'
                AND (@dept IS NULL OR r_comp.requested_department_id = @dept)
            WHERE dist.lang_code = 1
            GROUP BY dist.district_id, dist.district_name
            ORDER BY dist.district_name
            """;

        var dt = await dataAccess.GetDataTableAsync(sql, new Dictionary<string, object?> { ["dept"] = departmentId }, token);
        var list = new List<DistrictTransferSummaryDto>(dt.Rows.Count);
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new DistrictTransferSummaryDto
            {
                DistrictId = r.GetInt64OrDefault("district_id"),
                DistrictName = r.GetStringOrDefault("district_name"),
                InflowRequests = r.GetInt32OrDefault("inflow_count"),
                OutflowRequests = r.GetInt32OrDefault("outflow_count"),
                AvailableVacancies = r.GetInt32OrDefault("vacancies_available"),
                CompletedTransfers = r.GetInt32OrDefault("completed_count")
            });
        }
        return list;
    }

    private static EmployeeTransferRequestItemDto MapRequestRow(DataRow r)
    {
        return new EmployeeTransferRequestItemDto
        {
            TransferRequestId = r.GetInt64OrDefault("transfer_request_id"),
            RequestNumber = r.GetStringOrDefault("request_number"),
            TransferType = r.GetStringOrDefault("transfer_type"),
            RequestDate = Convert.ToDateTime(r["request_date"]),
            WorkflowStatus = r.GetStringOrDefault("workflow_status"),
            StatusName = r.GetStringOrDefault("status_name"),
            BadgeClass = r.GetStringOrDefault("badge_class"),
            TransferReason = r.GetStringOrDefault("transfer_reason"),
            EmployeeRemarks = r.GetStringOrNull("employee_remarks"),
            AdminRemarks = r.GetStringOrNull("admin_remarks"),
            EmployeeId = r.GetInt64OrDefault("employee_id"),
            EmployeeName = r.GetStringOrDefault("emp_name"),
            EmployeeCode = r.GetStringOrDefault("emp_code"),
            OfficialMobile = r.GetStringOrNull("official_mobile"),
            CurrentDepartmentId = r.GetInt64OrDefault("current_department_id"),
            CurrentDepartmentName = r.GetStringOrDefault("current_department_name"),
            CurrentDesignationId = r.GetInt64OrDefault("current_designation_id"),
            CurrentDesignationName = r.GetStringOrDefault("current_designation_name"),
            CurrentDistrictId = r.GetInt64OrDefault("current_district_id"),
            CurrentDistrictName = r.GetStringOrDefault("current_district_name"),
            CurrentBlockId = r.GetInt64OrNull("current_block_id"),
            CurrentBlockName = r.GetStringOrNull("current_block_name"),
            CurrentPostingLocation = r.GetStringOrNull("current_posting_location"),
            RequestedDepartmentId = r.GetInt64OrDefault("requested_department_id"),
            RequestedDepartmentName = r.GetStringOrDefault("requested_department_name"),
            RequestedDesignationId = r.GetInt64OrDefault("requested_designation_id"),
            RequestedDesignationName = r.GetStringOrDefault("requested_designation_name"),
            RequestedDistrictId = r.GetInt64OrDefault("requested_district_id"),
            RequestedDistrictName = r.GetStringOrDefault("requested_district_name"),
            RequestedBlockId = r.GetInt64OrNull("requested_block_id"),
            RequestedBlockName = r.GetStringOrNull("requested_block_name"),
            RequestedPostingLocation = r.GetStringOrNull("requested_posting_location"),
            RequestedVacancyId = r.GetInt64OrNull("requested_vacancy_id"),
            TransferOrderId = r.GetInt64OrNull("transfer_order_id"),
            OrderNumber = r.GetStringOrNull("order_number"),
            OrderDate = r["order_date"] is DBNull ? null : Convert.ToDateTime(r["order_date"]),
            EffectiveDate = r["effective_date"] is DBNull ? null : Convert.ToDateTime(r["effective_date"]),
            RelievingDate = r["relieving_date"] is DBNull ? null : Convert.ToDateTime(r["relieving_date"]),
            RelievingRefNo = r.GetStringOrNull("relieving_reference_number"),
            JoiningDate = r["joining_date"] is DBNull ? null : Convert.ToDateTime(r["joining_date"]),
            JoiningRefNo = r.GetStringOrNull("joining_reference_number"),
            CreatedOn = Convert.ToDateTime(r["created_on"])
        };
    }
}
