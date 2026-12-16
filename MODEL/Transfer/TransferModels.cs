using System.ComponentModel.DataAnnotations;

namespace HRMSAPI.MODEL.Transfer;

#region Masters & Filtering

public sealed class TransferMasterDataDto
{
    public IReadOnlyList<TransferDepartmentDto> Departments { get; set; } = [];
    public IReadOnlyList<TransferDesignationDto> Designations { get; set; } = [];
    public IReadOnlyList<TransferDistrictDto> Districts { get; set; } = [];
    public IReadOnlyList<TransferBlockDto> Blocks { get; set; } = [];
    public IReadOnlyList<TransferOfficeDto> Offices { get; set; } = [];
    public IReadOnlyList<TransferStatusDto> Statuses { get; set; } = [];
}

public sealed class TransferDepartmentDto
{
    public long DepartmentId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
}

public sealed class TransferDesignationDto
{
    public long DesignationId { get; set; }
    public string DesignationName { get; set; } = string.Empty;
}

public sealed class TransferDistrictDto
{
    public long DistrictId { get; set; }
    public string DistrictName { get; set; } = string.Empty;
}

public sealed class TransferBlockDto
{
    public long BlockId { get; set; }
    public string BlockName { get; set; } = string.Empty;
    public long DistrictId { get; set; }
}

public sealed class TransferOfficeDto
{
    public long OfficeId { get; set; }
    public string OfficeName { get; set; } = string.Empty;
    public long? DepartmentId { get; set; }
}

public sealed class TransferStatusDto
{
    public int StatusId { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string BadgeClass { get; set; } = string.Empty;
}

public sealed class PostVacancyDto
{
    public long VacancyId { get; set; }
    public long DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public long DesignationId { get; set; }
    public string DesignationName { get; set; } = string.Empty;
    public long DistrictId { get; set; }
    public string DistrictName { get; set; } = string.Empty;
    public long BlockId { get; set; }
    public string BlockName { get; set; } = string.Empty;
    public long OfficeId { get; set; }
    public string OfficeName { get; set; } = string.Empty;
    public string PostingLocation { get; set; } = string.Empty;
    public int SanctionedStrength { get; set; }
    public int FilledPositions { get; set; }
    public int ReservedPositions { get; set; }
    public int AvailablePositions { get; set; }
    public string VacancyStatus { get; set; } = "AVAILABLE";
}

public sealed class TransferListFilterRequest
{
    public long? DepartmentId { get; set; }
    public long? DistrictId { get; set; }
    public string? Status { get; set; }
    public string? TransferType { get; set; }
    public string? SearchText { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

#endregion

#region Transfer Request Models

public sealed class SubmitTransferRequestDto
{
    public long? EmployeeId { get; set; } // Set from token if employee
    [Required] public long RequestedDepartmentId { get; set; }
    [Required] public long RequestedDesignationId { get; set; }
    [Required] public long RequestedDistrictId { get; set; }
    public long? RequestedBlockId { get; set; }
    public long? RequestedOfficeId { get; set; }
    public string? RequestedPostingLocation { get; set; }
    public long? RequestedVacancyId { get; set; }
    [Required] public string TransferReason { get; set; } = string.Empty;
    public string? EmployeeRemarks { get; set; }
}

public sealed class AdministrativeTransferDto
{
    [Required] public long EmployeeId { get; set; }
    [Required] public long RequestedDepartmentId { get; set; }
    [Required] public long RequestedDesignationId { get; set; }
    [Required] public long RequestedDistrictId { get; set; }
    public long? RequestedBlockId { get; set; }
    public long? RequestedOfficeId { get; set; }
    public string? RequestedPostingLocation { get; set; }
    public long? RequestedVacancyId { get; set; }
    [Required] public string AdminRemarks { get; set; } = string.Empty;
}

public sealed class EmployeeTransferRequestItemDto
{
    public long TransferRequestId { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public string TransferType { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }
    public string WorkflowStatus { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string BadgeClass { get; set; } = string.Empty;
    public string TransferReason { get; set; } = string.Empty;
    public string? EmployeeRemarks { get; set; }
    public string? AdminRemarks { get; set; }

    public long EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string? OfficialMobile { get; set; }

    public long CurrentDepartmentId { get; set; }
    public string CurrentDepartmentName { get; set; } = string.Empty;
    public long CurrentDesignationId { get; set; }
    public string CurrentDesignationName { get; set; } = string.Empty;
    public long CurrentDistrictId { get; set; }
    public string CurrentDistrictName { get; set; } = string.Empty;
    public long? CurrentBlockId { get; set; }
    public string? CurrentBlockName { get; set; }
    public string? CurrentPostingLocation { get; set; }

    public long RequestedDepartmentId { get; set; }
    public string RequestedDepartmentName { get; set; } = string.Empty;
    public long RequestedDesignationId { get; set; }
    public string RequestedDesignationName { get; set; } = string.Empty;
    public long RequestedDistrictId { get; set; }
    public string RequestedDistrictName { get; set; } = string.Empty;
    public long? RequestedBlockId { get; set; }
    public string? RequestedBlockName { get; set; }
    public string? RequestedPostingLocation { get; set; }
    public long? RequestedVacancyId { get; set; }

    public long? TransferOrderId { get; set; }
    public string? OrderNumber { get; set; }
    public DateTime? OrderDate { get; set; }
    public DateTime? EffectiveDate { get; set; }

    public DateTime? RelievingDate { get; set; }
    public string? RelievingRefNo { get; set; }
    public DateTime? JoiningDate { get; set; }
    public string? JoiningRefNo { get; set; }

    public DateTime CreatedOn { get; set; }
}

public sealed class EmployeeCurrentPostingDto
{
    public long EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string? OfficialMobile { get; set; }
    public string? OfficialEmail { get; set; }
    public long DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public long DesignationId { get; set; }
    public string DesignationName { get; set; } = string.Empty;
    public long OfficeId { get; set; }
    public string OfficeName { get; set; } = string.Empty;
    public long DistrictId { get; set; }
    public string DistrictName { get; set; } = string.Empty;
    public long BlockId { get; set; }
    public string BlockName { get; set; } = string.Empty;
    public string PostingLocation { get; set; } = string.Empty;
    public DateTime? JoiningDate { get; set; }
    public long? ReportingOfficialId { get; set; }
    public string? ReportingOfficialName { get; set; }
    public string RecordStatus { get; set; } = "ACTIVE";
}

#endregion

#region Verification & Approval

public sealed class ProcessVerificationDto
{
    [Required] public long TransferRequestId { get; set; }
    [Required] public string Action { get; set; } = "VERIFY"; // 'VERIFY', 'REJECT', 'RETURN'
    [Required] public string Remarks { get; set; } = string.Empty;
}

public sealed class ProcessApprovalDto
{
    [Required] public long TransferRequestId { get; set; }
    [Required] public string Action { get; set; } = "APPROVE"; // 'APPROVE', 'REJECT'
    [Required] public string Remarks { get; set; } = string.Empty;
}

#endregion

#region Order, Relieving & Joining

public sealed class GenerateTransferOrderDto
{
    [Required] public long TransferRequestId { get; set; }
    [Required] public DateTime EffectiveDate { get; set; }
    public string? OrderDocumentPath { get; set; }
    public string? Remarks { get; set; }
}

public sealed class SubmitRelievingDto
{
    [Required] public long TransferOrderId { get; set; }
    [Required] public DateTime RelievingDate { get; set; }
    [Required] public string RelievingReferenceNumber { get; set; } = string.Empty;
    public string? RelievingDocument { get; set; }
    public string? Remarks { get; set; }
    public string? ChargeHandedOverTo { get; set; }
}

public sealed class SubmitJoiningDto
{
    [Required] public long TransferOrderId { get; set; }
    [Required] public DateTime JoiningDate { get; set; }
    [Required] public string JoiningReferenceNumber { get; set; } = string.Empty;
    public string? JoiningDocument { get; set; }
    public string? Remarks { get; set; }
    public string? ChargeTakenOverFrom { get; set; }
}

#endregion

#region History & Reports

public sealed class EmployeePostingHistoryDto
{
    public long PostingHistoryId { get; set; }
    public long EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string PreviousDepartmentName { get; set; } = string.Empty;
    public string PreviousDesignationName { get; set; } = string.Empty;
    public string PreviousDistrictName { get; set; } = string.Empty;
    public string? PreviousBlockName { get; set; }
    public string? PreviousPostingLocation { get; set; }
    public string NewDepartmentName { get; set; } = string.Empty;
    public string NewDesignationName { get; set; } = string.Empty;
    public string NewDistrictName { get; set; } = string.Empty;
    public string? NewBlockName { get; set; }
    public string? NewPostingLocation { get; set; }
    public long? TransferOrderId { get; set; }
    public string? OrderNumber { get; set; }
    public DateTime RelievingDate { get; set; }
    public DateTime JoiningDate { get; set; }
    public DateTime EffectiveDate { get; set; }
    public DateTime CreatedOn { get; set; }
}

public sealed class TransferTimelineDto
{
    public long TransferRequestId { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public string TransferType { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }
    public string WorkflowStatus { get; set; } = string.Empty;
    public string CurrentDeptName { get; set; } = string.Empty;
    public string CurrentDistName { get; set; } = string.Empty;
    public string TargetDeptName { get; set; } = string.Empty;
    public string TargetDistName { get; set; } = string.Empty;
    public string? OrderNumber { get; set; }
    public DateTime? OrderDate { get; set; }
    public DateTime? RelievingDate { get; set; }
    public DateTime? JoiningDate { get; set; }
    public string TransferReason { get; set; } = string.Empty;
}

public sealed class TransferDashboardStatsDto
{
    public long TotalRequests { get; set; }
    public long PendingVerification { get; set; }
    public long PendingApproval { get; set; }
    public long ApprovedOrdersPending { get; set; }
    public long PendingRelieving { get; set; }
    public long PendingJoining { get; set; }
    public long CompletedTransfers { get; set; }
    public long TotalVacancies { get; set; }
    public long AvailableVacancies { get; set; }
}

public sealed class DistrictTransferSummaryDto
{
    public long DistrictId { get; set; }
    public string DistrictName { get; set; } = string.Empty;
    public int InflowRequests { get; set; }
    public int OutflowRequests { get; set; }
    public int AvailableVacancies { get; set; }
    public int CompletedTransfers { get; set; }
}

#endregion
