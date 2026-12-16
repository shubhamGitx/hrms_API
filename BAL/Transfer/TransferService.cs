using HRMSAPI.DAL.Transfer;
using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;

namespace HRMSAPI.BAL.Transfer;

public sealed class TransferService(ITransferRepository repository) : ITransferService
{
    public Task<TransferMasterDataDto> GetMasterDataAsync(short langCode, CancellationToken token) =>
        repository.GetMasterDataAsync(langCode, token);

    public Task<IReadOnlyList<PostVacancyDto>> GetVacanciesAsync(long? departmentId, long? designationId, long? districtId, long? blockId, CancellationToken token) =>
        repository.GetVacanciesAsync(departmentId, designationId, districtId, blockId, token);

    public Task<EmployeeCurrentPostingDto?> GetEmployeeCurrentPostingAsync(long employeeId, CancellationToken token) =>
        repository.GetEmployeeCurrentPostingAsync(employeeId, token);

    public async Task<(bool Success, string Message, long RequestId, string RequestNumber)> SubmitTransferRequestAsync(
        long employeeId, SubmitTransferRequestDto dto, long createdBy, CancellationToken token)
    {
        var cur = await repository.GetEmployeeCurrentPostingAsync(employeeId, token);
        if (cur == null || cur.EmployeeId <= 0)
        {
            return (false, "Employee current posting record not found.", 0, string.Empty);
        }

        // Intra-department transfer rule: same department only
        if (dto.RequestedDepartmentId > 0 && dto.RequestedDepartmentId != cur.DepartmentId)
        {
            return (false, "Inter-department transfer is not permitted. Transfer can only take place within the same department to a different place.", 0, string.Empty);
        }
        dto.RequestedDepartmentId = cur.DepartmentId;
        if (dto.RequestedDesignationId <= 0)
        {
            dto.RequestedDesignationId = cur.DesignationId;
        }

        if (dto.RequestedDistrictId <= 0)
        {
            return (false, "Target destination district must be specified.", 0, string.Empty);
        }

        // Validate different place
        if (dto.RequestedDistrictId == cur.DistrictId &&
            (dto.RequestedBlockId ?? 0) == cur.BlockId &&
            (dto.RequestedOfficeId ?? 0) == cur.OfficeId &&
            string.Equals(dto.RequestedPostingLocation?.Trim(), cur.PostingLocation?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Target destination is identical to current posting. Transfer must be to a different place within the department.", 0, string.Empty);
        }

        if (string.IsNullOrWhiteSpace(dto.TransferReason))
        {
            return (false, "Valid transfer reason is required.", 0, string.Empty);
        }

        return await repository.SubmitTransferRequestAsync(employeeId, dto, createdBy, token);
    }

    public async Task<(bool Success, string Message, long RequestId, string RequestNumber)> InitiateAdministrativeTransferAsync(
        AdministrativeTransferDto dto, long createdBy, CancellationToken token)
    {
        if (dto.EmployeeId <= 0)
        {
            return (false, "Target employee ID must be specified.", 0, string.Empty);
        }

        var empCur = await repository.GetEmployeeCurrentPostingAsync(dto.EmployeeId, token);
        if (empCur == null || empCur.EmployeeId <= 0)
        {
            return (false, "Target employee current posting record not found.", 0, string.Empty);
        }

        // Intra-department transfer rule
        if (dto.RequestedDepartmentId > 0 && dto.RequestedDepartmentId != empCur.DepartmentId)
        {
            return (false, "Inter-department administrative transfer is not permitted. Redeployment must be within the employee's parent department.", 0, string.Empty);
        }
        dto.RequestedDepartmentId = empCur.DepartmentId;
        if (dto.RequestedDesignationId <= 0)
        {
            dto.RequestedDesignationId = empCur.DesignationId;
        }

        if (dto.RequestedDistrictId <= 0)
        {
            return (false, "Target destination district must be specified.", 0, string.Empty);
        }

        // Validate different place
        if (dto.RequestedDistrictId == empCur.DistrictId &&
            (dto.RequestedBlockId ?? 0) == empCur.BlockId &&
            (dto.RequestedOfficeId ?? 0) == empCur.OfficeId &&
            string.Equals(dto.RequestedPostingLocation?.Trim(), empCur.PostingLocation?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Target redeployment location is identical to current posting. Transfer must be to a different place within the department.", 0, string.Empty);
        }

        if (string.IsNullOrWhiteSpace(dto.AdminRemarks))
        {
            return (false, "Administrative remarks/justification are mandatory for official transfers.", 0, string.Empty);
        }

        return await repository.InitiateAdministrativeTransferAsync(dto, createdBy, token);
    }

    public Task<PagedResult<EmployeeTransferRequestItemDto>> GetTransferRequestsAsync(TransferListFilterRequest filter, CancellationToken token) =>
        repository.GetTransferRequestsAsync(filter, token);

    public Task<EmployeeTransferRequestItemDto?> GetTransferRequestByIdAsync(long id, CancellationToken token) =>
        repository.GetTransferRequestByIdAsync(id, token);

    public async Task<(bool Success, string Message, string NewStatus)> VerifyTransferRequestAsync(
        ProcessVerificationDto dto, long verifierId, string verifierName, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(dto.Remarks))
        {
            return (false, "Verification remarks are required.", string.Empty);
        }

        var normalizedAction = dto.Action?.Trim().ToUpperInvariant() switch
        {
            "VERIFY" or "VERIFIED" => "VERIFY",
            "REJECT" or "REJECTED" => "REJECT",
            "RETURN" or "RETURNED" => "RETURN",
            _ => "VERIFY"
        };

        return await repository.VerifyTransferRequestAsync(dto.TransferRequestId, verifierId, verifierName, normalizedAction, dto.Remarks, token);
    }

    public async Task<(bool Success, string Message, string NewStatus)> ApproveTransferRequestAsync(
        ProcessApprovalDto dto, long approverId, string approverName, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(dto.Remarks))
        {
            return (false, "Approval remarks are required.", string.Empty);
        }

        var normalizedAction = dto.Action?.Trim().ToUpperInvariant() switch
        {
            "APPROVE" or "APPROVED" => "APPROVE",
            "REJECT" or "REJECTED" => "REJECT",
            _ => "APPROVE"
        };

        return await repository.ApproveTransferRequestAsync(dto.TransferRequestId, approverId, approverName, normalizedAction, dto.Remarks, token);
    }

    public async Task<(bool Success, string Message, long OrderId, string OrderNumber)> GenerateTransferOrderAsync(
        GenerateTransferOrderDto dto, long generatedBy, CancellationToken token)
    {
        if (dto.EffectiveDate < DateTime.Today.AddDays(-30))
        {
            return (false, "Effective date cannot be more than 30 days in the past.", 0, string.Empty);
        }

        return await repository.GenerateTransferOrderAsync(dto.TransferRequestId, dto.EffectiveDate, dto.OrderDocumentPath, dto.Remarks, generatedBy, token);
    }

    public async Task<(bool Success, string Message, long RelievingId)> SubmitRelievingAsync(
        SubmitRelievingDto dto, long recordedBy, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(dto.RelievingReferenceNumber))
        {
            return (false, "Relieving reference order number is required.", 0);
        }

        return await repository.SubmitRelievingAsync(dto, recordedBy, token);
    }

    public async Task<(bool Success, string Message, long JoiningId)> SubmitJoiningAsync(
        SubmitJoiningDto dto, long recordedBy, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(dto.JoiningReferenceNumber))
        {
            return (false, "Joining report reference number is required.", 0);
        }

        return await repository.SubmitJoiningAsync(dto, recordedBy, token);
    }

    public Task<IReadOnlyList<TransferTimelineDto>> GetEmployeeTransferHistoryAsync(long employeeId, CancellationToken token) =>
        repository.GetEmployeeTransferHistoryAsync(employeeId, token);

    public Task<IReadOnlyList<EmployeePostingHistoryDto>> GetPostingHistoryAsync(long? employeeId, long? departmentId, CancellationToken token) =>
        repository.GetPostingHistoryAsync(employeeId, departmentId, token);

    public Task<TransferDashboardStatsDto> GetDashboardStatsAsync(long? departmentId, CancellationToken token) =>
        repository.GetDashboardStatsAsync(departmentId, token);

    public Task<IReadOnlyList<DistrictTransferSummaryDto>> GetDistrictReportAsync(long? departmentId, CancellationToken token) =>
        repository.GetDistrictReportAsync(departmentId, token);
}
