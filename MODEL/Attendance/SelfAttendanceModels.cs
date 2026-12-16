using System.ComponentModel.DataAnnotations;

namespace HRMSAPI.MODEL.Attendance;

public sealed class SubmitAttendanceRequest
{
    [Required]
    public DateTime AttendanceDate { get; set; }

    [Required]
    [MaxLength(30)]
    public string AttendanceStatus { get; set; } = "PRESENT";

    [MaxLength(500)]
    public string? EmployeeRemarks { get; set; }
}

public sealed class BulkSubmitAttendanceRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "At least one attendance date is required.")]
    public List<DateTime> AttendanceDates { get; set; } = [];

    [Required]
    [MaxLength(30)]
    public string AttendanceStatus { get; set; } = "PRESENT";

    [MaxLength(500)]
    public string? EmployeeRemarks { get; set; }
}

public sealed class AttendanceRecordDto
{
    public long AttendanceId { get; set; }
    public long EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DesignationName { get; set; } = string.Empty;
    public string OfficeName { get; set; } = string.Empty;
    public DateTime AttendanceDate { get; set; }
    public string AttendanceStatus { get; set; } = string.Empty;
    public string SubmissionStatus { get; set; } = string.Empty;
    public long ReportingOfficerId { get; set; }
    public string ReportingOfficerType { get; set; } = string.Empty;
    public string ReportingOfficerName { get; set; } = string.Empty;
    public string? EmployeeRemarks { get; set; }
    public string? OfficerRemarks { get; set; }
    public DateTimeOffset SubmittedOn { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedOn { get; set; }
    public int ResubmissionCount { get; set; }
}

public sealed class BulkSubmitAttendanceResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int SubmittedCount { get; set; }
    public DateTime? FailedDate { get; set; }
    public List<AttendanceRecordDto> AttendanceRecords { get; set; } = [];
}

public sealed class MyAttendanceSummaryDto
{
    public int Month { get; set; }
    public int Year { get; set; }
    public int TotalPresent { get; set; }
    public int TotalAbsent { get; set; }
    public int TotalHalfDay { get; set; }
    public int TotalOnDuty { get; set; }
    public int TotalLeave { get; set; }
    public int TotalHolidays { get; set; }
    public int TotalWeeklyOffs { get; set; }
    public int TotalApproved { get; set; }
    public int TotalPending { get; set; }
    public int TotalRejected { get; set; }
    public int TotalSubmitted { get; set; }
    public List<AttendanceRecordDto> RecentRecords { get; set; } = [];
}

public sealed class EligibleDateInfoDto
{
    public DateTime Date { get; set; }
    public bool IsEligible { get; set; }
    public bool IsHoliday { get; set; }
    public string? HolidayName { get; set; }
    public bool IsWeeklyOff { get; set; }
    public bool HasLeave { get; set; }
    public string? LeaveStatus { get; set; }
    public string? LeaveTypeCode { get; set; }
    public bool IsHalfDayLeave { get; set; }
    public string? ExistingAttendanceStatus { get; set; }
    public string? ExistingSubmissionStatus { get; set; }
    public string? IneligibleReason { get; set; }
}

public sealed class EligibleDatesResponseDto
{
    public DateTime Today { get; set; }
    public DateTime MinAllowedDate { get; set; }
    public int MaxBackdatedDays { get; set; }
    public bool SelfSubmissionEnabled { get; set; }
    public List<string> AllowedStatuses { get; set; } = [];
    public string TimezoneId { get; set; } = "Asia/Kolkata";
    public bool HasReportingOfficer { get; set; }
    public string? ReportingOfficerName { get; set; }
    public List<EligibleDateInfoDto> Dates { get; set; } = [];
}

public sealed class OfficerDashboardDto
{
    public int TotalPending { get; set; }
    public int TotalApproved { get; set; }
    public int TotalRejected { get; set; }
    public int TotalEmployeesUnderOfficer { get; set; }
    public List<AttendanceRecordDto> RecentSubmissions { get; set; } = [];
}

public sealed class ApprovalActionRequest
{
    [MaxLength(500)]
    public string? Remarks { get; set; }
}

public sealed class BulkApprovalRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "At least one attendance record must be selected.")]
    public List<long> AttendanceIds { get; set; } = [];

    [MaxLength(500)]
    public string? Remarks { get; set; }
}

public sealed class BulkApprovalItemResultDto
{
    public long AttendanceId { get; set; }
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? NewSubmissionStatus { get; set; }
}

public sealed class BulkApprovalResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int ProcessedCount { get; set; }
    public int SkippedCount { get; set; }
    public List<BulkApprovalItemResultDto> Results { get; set; } = [];
}

public sealed class AttendanceActionLogDto
{
    public long ActionId { get; set; }
    public long AttendanceId { get; set; }
    public long EmployeeId { get; set; }
    public string ActionPerformedBy { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string? PreviousAttendanceStatus { get; set; }
    public string? NewAttendanceStatus { get; set; }
    public string? PreviousSubmissionStatus { get; set; }
    public string? NewSubmissionStatus { get; set; }
    public string? Remarks { get; set; }
    public DateTimeOffset ActionTimestamp { get; set; }
}

public sealed class AttendancePolicyDto
{
    public long PolicyId { get; set; }
    public long? OfficeId { get; set; }
    public int MaxBackdatedDays { get; set; } = 7;
    public bool AllowFutureDates { get; set; } = false;
    public string AllowedStatuses { get; set; } = "PRESENT,ABSENT,HALF_DAY,ON_DUTY";
    public bool SelfSubmissionEnabled { get; set; } = true;
    public bool OfficerApprovalRequired { get; set; } = true;
    public bool AllowOnHolidays { get; set; } = false;
    public bool AllowOnWeeklyOffs { get; set; } = false;
    public bool BlockOnPendingLeave { get; set; } = true;
    public string TimezoneId { get; set; } = "Asia/Kolkata";
    public string UpdatedBy { get; set; } = "SYSTEM";
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class UpdateAttendancePolicyRequest
{
    [Range(0, 365)]
    public int MaxBackdatedDays { get; set; } = 7;

    public bool AllowFutureDates { get; set; } = false;

    [Required]
    [MaxLength(200)]
    public string AllowedStatuses { get; set; } = "PRESENT,ABSENT,HALF_DAY,ON_DUTY";

    public bool SelfSubmissionEnabled { get; set; } = true;
    public bool OfficerApprovalRequired { get; set; } = true;
    public bool AllowOnHolidays { get; set; } = false;
    public bool AllowOnWeeklyOffs { get; set; } = false;
    public bool BlockOnPendingLeave { get; set; } = true;

    [Required]
    [MaxLength(100)]
    public string TimezoneId { get; set; } = "Asia/Kolkata";
}

public sealed class MonthlyAttendanceReportRowDto
{
    public long EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DesignationName { get; set; } = string.Empty;
    public long OfficeId { get; set; }
    public string OfficeName { get; set; } = string.Empty;
    public int TotalPresent { get; set; }
    public int TotalAbsent { get; set; }
    public int TotalHalfDay { get; set; }
    public int TotalOnDuty { get; set; }
    public int TotalLeave { get; set; }
    public int TotalHolidays { get; set; }
    public int TotalWeeklyOffs { get; set; }
    public int PendingAttendance { get; set; }
    public int RejectedAttendance { get; set; }
    public int ApprovedAttendance { get; set; }
}

public sealed class MappedEmployeeFilterDto
{
    public long EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
}

public sealed class OfficeLookupDto
{
    public long OfficeId { get; set; }
    public string OfficeName { get; set; } = string.Empty;
}
