using System.ComponentModel.DataAnnotations;

namespace HRMSAPI.MODEL.Workflow;

public sealed class WorkflowMasterDto
{
    public int WorkflowId { get; set; }
    public string WorkflowName { get; set; } = string.Empty;
    public string? WorkflowDescription { get; set; }
    public string ModuleCode { get; set; } = "LEAVE";
    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public string WorkflowStatus { get; set; } = "DRAFT";
    public int VersionNo { get; set; } = 1;
    public bool IsDefault { get; set; } = true;
    public string? Remarks { get; set; }
    public bool IsActive { get; set; } = true;
    public int TotalLevels { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public sealed class CreateWorkflowRequest
{
    [Required(ErrorMessage = "Workflow name is required.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Workflow name must be between 3 and 150 characters.")]
    public string WorkflowName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? WorkflowDescription { get; set; }

    [Required]
    [StringLength(50)]
    public string ModuleCode { get; set; } = "LEAVE";

    public int? DepartmentId { get; set; } = 1;

    [Required]
    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }

    public string WorkflowStatus { get; set; } = "DRAFT";

    public bool IsDefault { get; set; } = true;

    [StringLength(1000)]
    public string? Remarks { get; set; }
}

public sealed class UpdateWorkflowRequest
{
    [Required]
    public int WorkflowId { get; set; }

    [Required(ErrorMessage = "Workflow name is required.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Workflow name must be between 3 and 150 characters.")]
    public string WorkflowName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? WorkflowDescription { get; set; }

    [Required]
    [StringLength(50)]
    public string ModuleCode { get; set; } = "LEAVE";

    public int? DepartmentId { get; set; }

    [Required]
    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }

    public string WorkflowStatus { get; set; } = "DRAFT";

    public bool IsDefault { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }
}

public sealed class WorkflowLevelDto
{
    public int WorkflowLevelId { get; set; }
    public int WorkflowId { get; set; }
    public int LevelNo { get; set; }
    public string? LevelCode { get; set; }
    public string LevelName { get; set; } = string.Empty;
    public string ApproverType { get; set; } = "ROLE"; // ROLE, USER, REPORTING_OFFICER, DESIGNATION
    public int? ApproverRoleId { get; set; }
    public string? ApproverRoleName { get; set; }
    public long? ApproverUserId { get; set; }
    public string? ApproverUserName { get; set; }
    public int? ApproverDesignationId { get; set; }
    public string? ApproverDesignationName { get; set; }
    public int ActionType { get; set; } = 1; // 1: Approve, 2: Reject, 3: Forward, 4: Return
    public bool IsMandatory { get; set; } = true;
    public int? SlaDays { get; set; } = 3;
    public int? EscalationDays { get; set; }
    public bool AllowForward { get; set; } = true;
    public bool AllowReturn { get; set; } = true;
    public bool AllowReject { get; set; } = true;
    public bool AllowApprove { get; set; } = false;
    public int DisplayOrder { get; set; }
    public int LevelStatus { get; set; } = 1;
    public string? Remarks { get; set; }
}

public sealed class WorkflowOfficerMappingDto
{
    public long OfficerMappingId { get; set; }
    public int WorkflowId { get; set; }
    public int WorkflowLevelId { get; set; }
    public string? LevelName { get; set; }
    public long EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public string? EmployeeCode { get; set; }
    public long ApproverUserId { get; set; }
    public string? ApproverUserName { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class SaveOfficerMappingRequest
{
    public int WorkflowId { get; set; }
    public int WorkflowLevelId { get; set; }
    public long EmployeeId { get; set; }
    public long ApproverUserId { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class WorkflowMasterOption
{
    public object Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
}

public sealed class WorkflowMasterDataResponse
{
    public IReadOnlyList<WorkflowMasterOption> Modules { get; set; } = [];
    public IReadOnlyList<WorkflowMasterOption> Departments { get; set; } = [];
    public IReadOnlyList<WorkflowMasterOption> Roles { get; set; } = [];
    public IReadOnlyList<WorkflowMasterOption> Designations { get; set; } = [];
    public IReadOnlyList<WorkflowMasterOption> Officials { get; set; } = [];
}

public sealed class OfficerMappingEmployeeDto
{
    public long EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public long? DesignationId { get; set; }
    public string? DesignationName { get; set; }
    public long? OfficeId { get; set; }
    public string? OfficeName { get; set; }
    public long? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public string? OfficialMobile { get; set; }
    public int ProfileCompletion { get; set; } = 100;
    public bool IsMapped { get; set; }
    public string MappingStatus { get; set; } = "Not Mapped";
    public int? WorkflowId { get; set; }
    public string? WorkflowName { get; set; }
}

public sealed class OfficerMappingEmployeeListResponse
{
    public IReadOnlyList<OfficerMappingEmployeeDto> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
    public IReadOnlyList<WorkflowMasterOption> Departments { get; set; } = [];
    public IReadOnlyList<WorkflowMasterOption> Designations { get; set; } = [];
}

public sealed class OfficerSearchDto
{
    public long RecordId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Mobile { get; set; }
    public string? Designation { get; set; }
    public string? Office { get; set; }
    public string? Department { get; set; }
    public string SourceType { get; set; } = "CONTRACTUAL"; // "CONTRACTUAL" or "GOVERNMENT"
}

public sealed class LevelOfficerAssignmentInput
{
    [Required]
    public int WorkflowLevelId { get; set; }

    [Required]
    [RegularExpression("^(CONTRACTUAL|GOVERNMENT|C|G)$", ErrorMessage = "Employee type must be Contractual or Government Officer.")]
    public string ApproverType { get; set; } = "CONTRACTUAL";

    [Required]
    [Range(1, long.MaxValue, ErrorMessage = "A valid officer must be selected for each level.")]
    public long ApproverRecordId { get; set; }
}

public sealed class SaveEmployeeOfficerMappingRequest
{
    [Required]
    [Range(1, long.MaxValue, ErrorMessage = "Employee ID is required.")]
    public long EmployeeId { get; set; }

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "Workflow ID is required.")]
    public int WorkflowId { get; set; }

    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }

    [Required]
    [MinLength(1, ErrorMessage = "At least one level officer assignment is required.")]
    public List<LevelOfficerAssignmentInput> LevelAssignments { get; set; } = [];
}

public sealed class EmployeeLevelMappingDto
{
    public int WorkflowLevelId { get; set; }
    public int LevelNo { get; set; }
    public string LevelCode { get; set; } = string.Empty;
    public string LevelName { get; set; } = string.Empty;
    public bool IsMandatory { get; set; } = true;
    public string ApproverType { get; set; } = "CONTRACTUAL"; // "CONTRACTUAL" or "GOVERNMENT"
    public long ApproverRecordId { get; set; }
    public string ApproverCode { get; set; } = string.Empty;
    public string ApproverName { get; set; } = string.Empty;
    public string? ApproverMobile { get; set; }
    public string? ApproverDesignation { get; set; }
    public string? ApproverOffice { get; set; }
    public string? ApproverDepartment { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
}

public sealed class EmployeeOfficerMappingDetailDto
{
    public long EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? DesignationName { get; set; }
    public string? OfficeName { get; set; }
    public string? DepartmentName { get; set; }
    public string? OfficialMobile { get; set; }
    public int WorkflowId { get; set; }
    public string WorkflowName { get; set; } = string.Empty;
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public IReadOnlyList<EmployeeLevelMappingDto> Levels { get; set; } = [];
}
