using System.ComponentModel.DataAnnotations;

namespace HRMSAPI.MODEL.Contract;

#region Masters & Filtering

public sealed class ContractMasterDataDto
{
    public IReadOnlyList<DepartmentMasterDto> Departments { get; set; } = [];
    public IReadOnlyList<ContractTypeMasterDto> ContractTypes { get; set; } = [];
    public IReadOnlyList<ContractStatusMasterDto> Statuses { get; set; } = [];
}

public sealed class DepartmentMasterDto
{
    public long DepartmentId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
}

public sealed class ContractTypeMasterDto
{
    public long ContractTypeId { get; set; }
    public string TypeCode { get; set; } = string.Empty;
    public string TypeName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class ContractStatusMasterDto
{
    public int StatusId { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string BadgeClass { get; set; } = string.Empty;
}

public sealed class ContractListFilterRequest
{
    public long? DepartmentId { get; set; }
    public string? ContractNo { get; set; }
    public int? StatusId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? SearchText { get; set; }
    public string SortBy { get; set; } = "contract_id";
    public string SortDirection { get; set; } = "DESC";
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; set; } = [];
    public long TotalCount { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
}

#endregion

#region Contract CRUD DTOs

public sealed class ContractListItemDto
{
    public long ContractId { get; set; }
    public string ContractNo { get; set; } = string.Empty;
    public string ContractName { get; set; } = string.Empty;
    public long DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public long ContractTypeId { get; set; }
    public string ContractTypeName { get; set; } = string.Empty;
    public string OfficeOrganization { get; set; } = string.Empty;
    public DateTime ContractFromDate { get; set; }
    public DateTime ContractToDate { get; set; }
    public int ContractDurationDays { get; set; }
    public int TotalEmployeeStrength { get; set; }
    public int EngagedEmployees { get; set; }
    public int VacantPositions { get; set; }
    public decimal ContractAmount { get; set; }
    public int ContractStatusId { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string BadgeClass { get; set; } = string.Empty;
    public int RenewalCount { get; set; }
    public string? DocumentUrl { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
}

public sealed class ContractDetailsDto
{
    public long ContractId { get; set; }
    public long DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string ContractNo { get; set; } = string.Empty;
    public string ContractName { get; set; } = string.Empty;
    public long ContractTypeId { get; set; }
    public string ContractTypeName { get; set; } = string.Empty;
    public string OfficeOrganization { get; set; } = string.Empty;
    public DateTime ContractFromDate { get; set; }
    public DateTime ContractToDate { get; set; }
    public int ContractDurationDays { get; set; }
    public int TotalEmployeeStrength { get; set; }
    public int EngagedEmployees { get; set; }
    public int VacantPositions { get; set; }
    public decimal ContractAmount { get; set; }
    public string? ContractDescription { get; set; }
    public int ContractStatusId { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string BadgeClass { get; set; } = string.Empty;
    public long? ParentContractId { get; set; }
    public int RenewalCount { get; set; }
    public string? DocumentUrl { get; set; }
    public string? Remarks { get; set; }
    public long CreatedBy { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public long? ApprovedBy { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedDate { get; set; }
    public bool IsActive { get; set; }

    public IReadOnlyList<ContractDocumentDto> Documents { get; set; } = [];
    public IReadOnlyList<ContractHistoryItemDto> History { get; set; } = [];
    public IReadOnlyList<ContractTaggedEmployeeDto> TaggedEmployees { get; set; } = [];
}

public sealed class ContractCreationDto
{
    [Required] public long DepartmentId { get; set; }
    [Required, StringLength(100)] public string ContractNo { get; set; } = string.Empty;
    [Required, StringLength(255)] public string ContractName { get; set; } = string.Empty;
    [Required] public long ContractTypeId { get; set; }
    public string? OfficeOrganization { get; set; }
    [Required] public DateTime ContractFromDate { get; set; }
    [Required] public DateTime ContractToDate { get; set; }
    [Required, Range(1, 100000)] public int TotalEmployeeStrength { get; set; }
    public decimal ContractAmount { get; set; }
    public string? ContractDescription { get; set; }
    public string? Remarks { get; set; }
    public string? DocumentUrl { get; set; }
    public bool SubmitImmediately { get; set; } = false;
}

public sealed class ContractModificationDto
{
    [Required] public long ContractId { get; set; }
    [Required, StringLength(255)] public string ContractName { get; set; } = string.Empty;
    [Required] public long ContractTypeId { get; set; }
    public string? OfficeOrganization { get; set; }
    [Required] public DateTime ContractFromDate { get; set; }
    [Required] public DateTime ContractToDate { get; set; }
    [Required, Range(1, 100000)] public int TotalEmployeeStrength { get; set; }
    public decimal ContractAmount { get; set; }
    public string? ContractDescription { get; set; }
    public string? Remarks { get; set; }
    public string? DocumentUrl { get; set; }
    public bool Resubmit { get; set; } = false;
    [Required] public string ModificationRemarks { get; set; } = string.Empty;
}

public sealed class ContractSubmitDto
{
    public string? Remarks { get; set; }
}

public sealed class ContractDocumentDto
{
    public long DocumentId { get; set; }
    public long ContractId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string FileExtension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string MimeType { get; set; } = string.Empty;
    public string UploadedByName { get; set; } = string.Empty;
    public DateTime UploadedDate { get; set; }
}

#endregion

#region Verification & Approval DTOs

public sealed class ContractVerificationRequestDto
{
    [Required] public long ContractId { get; set; }
    [Required] public string Action { get; set; } = string.Empty; // 'FORWARD', 'RETURN', 'REJECT'
    [Required] public string Remarks { get; set; } = string.Empty;
}

public sealed class ContractApprovalRequestDto
{
    [Required] public long ContractId { get; set; }
    [Required] public string Action { get; set; } = string.Empty; // 'APPROVE', 'REJECT', 'RETURN_CLARIFICATION'
    [Required] public string Remarks { get; set; } = string.Empty;
}

#endregion

#region Renewal DTOs

public sealed class ContractRenewalInitiateDto
{
    [Required] public long OriginalContractId { get; set; }
    [Required] public DateTime NewFromDate { get; set; }
    [Required] public DateTime NewToDate { get; set; }
    [Required, Range(1, 100000)] public int RevisedEmployeeStrength { get; set; }
    public decimal RevisedContractAmount { get; set; }
    public string? Remarks { get; set; }
    public string? DocumentUrl { get; set; }
}

public sealed class ContractRenewalActionDto
{
    [Required] public long RenewalId { get; set; }
    [Required] public string Action { get; set; } = string.Empty; // 'FORWARD', 'REJECT' for verifier; 'APPROVE', 'REJECT' for approver
    [Required] public string Remarks { get; set; } = string.Empty;
}

public sealed class ContractRenewalItemDto
{
    public long RenewalId { get; set; }
    public long OriginalContractId { get; set; }
    public string OriginalContractNo { get; set; } = string.Empty;
    public string ContractName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public long? RenewedContractId { get; set; }
    public string RenewalNumber { get; set; } = string.Empty;
    public DateTime PreviousFromDate { get; set; }
    public DateTime PreviousToDate { get; set; }
    public DateTime NewFromDate { get; set; }
    public DateTime NewToDate { get; set; }
    public int RevisedEmployeeStrength { get; set; }
    public decimal RevisedContractAmount { get; set; }
    public string? DocumentUrl { get; set; }
    public string? Remarks { get; set; }
    public string RenewalStatus { get; set; } = string.Empty;
    public string RequestedByName { get; set; } = string.Empty;
    public DateTime RequestedDate { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? VerifiedDate { get; set; }
    public string? VerificationRemarks { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedDate { get; set; }
    public string? ApprovalRemarks { get; set; }
}

#endregion

#region Closure DTOs

public sealed class ContractClosureInitiateDto
{
    [Required] public long ContractId { get; set; }
    [Required] public DateTime ClosureDate { get; set; }
    [Required] public string ReasonForClosure { get; set; } = string.Empty;
    [Required] public string ClosureRemarks { get; set; } = string.Empty;
    public string? ClosureOrderUrl { get; set; }
    public int FinalEmployeeStrength { get; set; } = 0;
}

public sealed class ContractClosureActionDto
{
    [Required] public long ClosureId { get; set; }
    [Required] public string Action { get; set; } = string.Empty; // 'FORWARD', 'REJECT' / 'APPROVE', 'REJECT'
    [Required] public string Remarks { get; set; } = string.Empty;
}

public sealed class ContractClosureItemDto
{
    public long ClosureId { get; set; }
    public long ContractId { get; set; }
    public string ContractNo { get; set; } = string.Empty;
    public string ContractName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public DateTime ClosureDate { get; set; }
    public string ReasonForClosure { get; set; } = string.Empty;
    public string ClosureRemarks { get; set; } = string.Empty;
    public string? ClosureOrderUrl { get; set; }
    public int FinalEmployeeStrength { get; set; }
    public string ClosureStatus { get; set; } = string.Empty;
    public string InitiatedByName { get; set; } = string.Empty;
    public DateTime InitiatedDate { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? VerifiedDate { get; set; }
    public string? VerificationRemarks { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedDate { get; set; }
    public string? ApprovalRemarks { get; set; }
}

#endregion

#region History & Notifications & Dashboard & Reports

public sealed class ContractHistoryItemDto
{
    public long HistoryId { get; set; }
    public long ContractId { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string ActionTitle { get; set; } = string.Empty;
    public string ActionDescription { get; set; } = string.Empty;
    public string? OldStatus { get; set; }
    public string? NewStatus { get; set; }
    public long PerformedBy { get; set; }
    public string PerformedByName { get; set; } = string.Empty;
    public DateTime PerformedDate { get; set; }
    public string? MetadataJson { get; set; }
}

public sealed class ContractNotificationItemDto
{
    public long NotificationId { get; set; }
    public long ContractId { get; set; }
    public string ContractNo { get; set; } = string.Empty;
    public long DepartmentId { get; set; }
    public string AlertStage { get; set; } = string.Empty;
    public int DaysRemaining { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime GeneratedDate { get; set; }
}

public sealed class ContractDashboardStatsDto
{
    public long TotalContracts { get; set; }
    public long DraftContracts { get; set; }
    public long PendingVerification { get; set; }
    public long PendingApproval { get; set; }
    public long ActiveContracts { get; set; }
    public long ExpiringSoon { get; set; }
    public long RenewalPending { get; set; }
    public long ExpiredContracts { get; set; }
    public long ClosedContracts { get; set; }
    public long TotalSanctionedStrength { get; set; }
    public long TotalEngagedEmployees { get; set; }
    public long TotalVacantPositions { get; set; }
}

public sealed class ContractExpiryMonitoringResultDto
{
    public int ExpiredCount { get; set; }
    public int Alerts90Count { get; set; }
    public int Alerts60Count { get; set; }
    public int Alerts30Count { get; set; }
    public int Alerts15Count { get; set; }
}

public sealed class ContractReportItemDto
{
    public long ContractId { get; set; }
    public string ContractNo { get; set; } = string.Empty;
    public string ContractName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string ContractTypeName { get; set; } = string.Empty;
    public DateTime ContractFromDate { get; set; }
    public DateTime ContractToDate { get; set; }
    public int TotalEmployeeStrength { get; set; }
    public int EngagedEmployees { get; set; }
    public int VacantPositions { get; set; }
    public decimal ContractAmount { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public int DaysRemaining { get; set; }
}

#endregion

#region Employee Tagging DTOs

public sealed class TagEmployeesRequestDto
{
    [Required]
    public List<long> EmployeeIds { get; set; } = [];

    public decimal? MonthlyPay { get; set; }
    public string? AppointmentOrderNo { get; set; }
    public DateTime? AppointmentOrderDate { get; set; }
    public string? Remarks { get; set; }
}

public sealed class TagEmployeesResultDto
{
    public long ContractId { get; set; }
    public string ContractNo { get; set; } = string.Empty;
    public int TaggedCount { get; set; }
    public int TotalStrength { get; set; }
    public int TotalEngaged { get; set; }
    public int VacantPositions { get; set; }
    public List<long> TaggedEmployeeIds { get; set; } = [];
}

public sealed class ContractTaggedEmployeeDto
{
    public long MappingId { get; set; }
    public long ContractId { get; set; }
    public long EmployeeId { get; set; }
    public string? EmpCode { get; set; }
    public string EmpName { get; set; } = string.Empty;
    public string? EmpNameHn { get; set; }
    public long? DesignationId { get; set; }
    public string? DesignationName { get; set; }
    public long? OfficeId { get; set; }
    public string? OfficeName { get; set; }
    public string? OfficialMobile { get; set; }
    public string? OfficialEmail { get; set; }
    public DateTime? JoiningDate { get; set; }
    public decimal MonthlyRemuneration { get; set; }
    public string? AppointmentOrderNo { get; set; }
    public DateTime? AppointmentOrderDate { get; set; }
    public string? TaggedByName { get; set; }
    public DateTime TaggedDate { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public string? Remarks { get; set; }
}

public sealed class AvailableEmployeeForContractDto
{
    public long EmployeeId { get; set; }
    public string? EmpCode { get; set; }
    public string EmpName { get; set; } = string.Empty;
    public string? EmpNameHn { get; set; }
    public string? CurrentContractNo { get; set; }
    public long? DesignationId { get; set; }
    public string? DesignationName { get; set; }
    public long? OfficeId { get; set; }
    public string? OfficeName { get; set; }
    public string? OfficialMobile { get; set; }
    public DateTime? JoiningDate { get; set; }
}

public sealed class UntagEmployeeRequestDto
{
    public string? Reason { get; set; }
}

#endregion
