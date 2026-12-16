using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace hrmsAPI.MODEL.Payroll
{
    public class DdoSalaryHoldRowModel
    {
        public long HoldId { get; set; }
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
        public string HoldType { get; set; } = string.Empty;
        public string ReasonCategory { get; set; } = string.Empty;
        public int EffectiveFromYm { get; set; }
        public int? EffectiveToYm { get; set; }
        public string OrderNo { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public string? Remarks { get; set; }
        public string Status { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
        public string? ReleasedBy { get; set; }
        public DateTimeOffset? ReleasedAt { get; set; }
        public string? ReleaseOrderNo { get; set; }
        public string? ReleaseRemarks { get; set; }
    }

    public class DdoHoldEmployeeOptionModel
    {
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
    }

    public class CreateDdoSalaryHoldRequest
    {
        [Range(1, long.MaxValue)]
        public long EmployeeId { get; set; }

        [Required]
        public string HoldType { get; set; } = "STOP_PROCESS";

        [Required]
        public string ReasonCategory { get; set; } = "ADMIN_DIRECTION";

        [Range(2020, 2100)]
        public int FromYear { get; set; }

        [Range(1, 12)]
        public int FromMonth { get; set; }

        public int? ToYear { get; set; }
        public int? ToMonth { get; set; }

        [Required]
        [MaxLength(60)]
        public string OrderNo { get; set; } = string.Empty;

        public DateTime? OrderDate { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }
    }

    public class ReleaseDdoSalaryHoldRequest
    {
        [Required]
        [MaxLength(60)]
        public string ReleaseOrderNo { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? ReleaseRemarks { get; set; }
    }

    public class InitializeDdoAttendanceRequest
    {
        [Range(2020, 2100)]
        public int PayYear { get; set; }

        [Range(1, 12)]
        public int PayMonth { get; set; }
    }

    public class UpdateDdoAttendanceLopRequest
    {
        [Range(0, 31)]
        public decimal LopDays { get; set; }

        [Range(0, 31)]
        public decimal PrevMonthLopDays { get; set; }
    }

    public class DdoApproveOtpResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? DevelopmentOtp { get; set; }
        public int ExpiresInSeconds { get; set; } = 300;
    }

    public class DdoApproveBatchRequest
    {
        [Required]
        [RegularExpression("^[0-9]{6}$")]
        public string Otp { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Remarks { get; set; }
    }

    public class DdoBankAdviceRowModel
    {
        public long SlipId { get; set; }
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string? BankAccountNo { get; set; }
        public string? IfscCode { get; set; }
        public decimal NetPayable { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public string? UtrNo { get; set; }
        public DateTime? PaymentDate { get; set; }
    }

    public class DdoReconcileSlipRequest
    {
        [Required]
        public string PaymentStatus { get; set; } = "PAID";

        [MaxLength(40)]
        public string? UtrNo { get; set; }

        public DateTime? PaymentDate { get; set; }

        [MaxLength(250)]
        public string? Remarks { get; set; }
    }

    public class DdoStatutoryScheduleRowModel
    {
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
        public decimal GrossEarnings { get; set; }
        public decimal EpfEmp { get; set; }
        public decimal EsicEmp { get; set; }
        public decimal BiharPt { get; set; }
        public decimal TdsAmount { get; set; }
        public decimal OtherDeductions { get; set; }
        public decimal NetPayable { get; set; }
    }

    public class DdoBatchDetailModel
    {
        public MakerBatchSummaryModel Batch { get; set; } = new();
        public List<MakerSlipModel> Slips { get; set; } = [];
        public List<MakerApprovalLogModel> ApprovalLogs { get; set; } = [];
        public bool CanApprove { get; set; }
        public string SeparationGuardrailNote { get; set; } = string.Empty;
    }

    public class DdoDashboardModel
    {
        public int PayYear { get; set; }
        public int PayMonth { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;
        public MakerOfficeContextModel Office { get; set; } = new();
        public int TotalOfficeStaff { get; set; }
        public int AttendanceInitializedCount { get; set; }
        public int AttendanceLockedCount { get; set; }
        public int AttendanceDraftCount { get; set; }
        public bool IsAttendanceLocked { get; set; }
        public int AwaitingApprovalCount { get; set; }
        public decimal AwaitingApprovalNet { get; set; }
        public int ApprovedOrDisbursedCount { get; set; }
        public decimal TotalDisbursedNet { get; set; }
        public int ActiveHoldsCount { get; set; }
        public int StopProcessCount { get; set; }
        public int PaymentHoldCount { get; set; }
        public int BouncedSlipsCount { get; set; }
        public List<MakerBatchSummaryModel> Batches { get; set; } = [];
        public List<DdoSalaryHoldRowModel> Holds { get; set; } = [];
        public List<CheckerAuditLedgerRowModel> RecentLogs { get; set; } = [];
    }
}
