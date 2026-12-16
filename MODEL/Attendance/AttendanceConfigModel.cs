using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace hrmsAPI.MODEL.Attendance
{
    public class OfficeAttendanceConfigModel
    {
        public long ConfigId { get; set; }
        public long OfficeId { get; set; }
        public string OfficeName { get; set; } = string.Empty;
        public string DdoCode { get; set; } = string.Empty;
        public string AttendanceCycleType { get; set; } = "CUTOFF_CYCLE";
        public int AttendanceCutoffDay { get; set; } = 20;
        public int PayrollRunDay { get; set; } = 25;
        public int GraceCutoffDays { get; set; } = 0;
        public bool AutoFillZeroLop { get; set; } = true;
        public string? Remarks { get; set; }
        public bool IsActive { get; set; } = true;
        public string UpdatedBy { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; }
        public int DraftAttendanceCount { get; set; }
        public int DraftPayrollBatchCount { get; set; }
        public bool CanSwitchCycleMode { get; set; }
        public string? ModeSwitchBlockReason { get; set; }
        public string PreviewWindowLabel { get; set; } = string.Empty;
    }

    public class AttendanceConfigAuditLogModel
    {
        public long LogId { get; set; }
        public long OfficeId { get; set; }
        public string OfficeName { get; set; } = string.Empty;
        public string? OldCycleType { get; set; }
        public string NewCycleType { get; set; } = string.Empty;
        public int? OldCutoffDay { get; set; }
        public int NewCutoffDay { get; set; }
        public int PayrollRunDay { get; set; }
        public string? ChangeReason { get; set; }
        public string ChangedBy { get; set; } = string.Empty;
        public DateTimeOffset ChangedAt { get; set; }
    }

    public class AttendanceConfigOverviewModel
    {
        public List<OfficeAttendanceConfigModel> Offices { get; set; } = [];
        public List<AttendanceConfigAuditLogModel> AuditLogs { get; set; } = [];
    }

    public class SaveOfficeAttendanceConfigRequest
    {
        [Range(1, long.MaxValue)]
        public long OfficeId { get; set; }

        [Required]
        [MaxLength(30)]
        public string DdoCode { get; set; } = string.Empty;

        [Required]
        public string AttendanceCycleType { get; set; } = "CUTOFF_CYCLE";

        [Range(15, 28)]
        public int AttendanceCutoffDay { get; set; } = 20;

        [Range(1, 28)]
        public int PayrollRunDay { get; set; } = 25;

        [Range(0, 5)]
        public int GraceCutoffDays { get; set; } = 0;

        public bool AutoFillZeroLop { get; set; } = true;

        [MaxLength(300)]
        public string? Remarks { get; set; }
    }

    public class AttendanceConfigMutationResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
