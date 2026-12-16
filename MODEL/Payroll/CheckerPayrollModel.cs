using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace hrmsAPI.MODEL.Payroll
{
    public class CheckerVarianceRowModel
    {
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
        public long BatchId { get; set; }
        public string BillNo { get; set; } = string.Empty;
        public string BillType { get; set; } = string.Empty;
        public string BatchStatus { get; set; } = string.Empty;
        public decimal PrevMonthNet { get; set; }
        public decimal CurrMonthNet { get; set; }
        public decimal VarianceAmount { get; set; }
        public decimal LopDays { get; set; }
        public decimal PaidDays { get; set; }
        public decimal AdjustmentAmount { get; set; }
        public bool IsOnHold { get; set; }
        public string? HoldReason { get; set; }
        public string AuditStatus { get; set; } = string.Empty;
        public string AdjustmentNotes { get; set; } = string.Empty;
        public string VarianceSummary { get; set; } = string.Empty;
    }

    public class CheckerAuditLedgerRowModel
    {
        public long LogId { get; set; }
        public long BatchId { get; set; }
        public string BillNo { get; set; } = string.Empty;
        public string BillType { get; set; } = string.Empty;
        public int PayYear { get; set; }
        public int PayMonth { get; set; }
        public string BatchStatus { get; set; } = string.Empty;
        public string ActionBy { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string ActionType { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public DateTimeOffset ActionAt { get; set; }
    }

    public class CheckerDashboardModel
    {
        public int PayYear { get; set; }
        public int PayMonth { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;
        public MakerOfficeContextModel Office { get; set; } = new();
        public int PendingQueueCount { get; set; }
        public decimal PendingNetPayable { get; set; }
        public int VerifiedCount { get; set; }
        public decimal VerifiedNetPayable { get; set; }
        public int ReturnedCount { get; set; }
        public int DisbursedCount { get; set; }
        public int TotalSlipsInQueue { get; set; }
        public int VarianceFlaggedCount { get; set; }
        public int LopExceptionCount { get; set; }
        public int HeldOrExpiringCount { get; set; }
        public bool IsAttendanceLocked { get; set; }
        public int AttendanceLockedCount { get; set; }
        public int TotalOfficeStaff { get; set; }
        public List<MakerBatchSummaryModel> Batches { get; set; } = [];
        public List<CheckerVarianceRowModel> VarianceRows { get; set; } = [];
        public List<CheckerAuditLedgerRowModel> RecentLogs { get; set; } = [];
    }

    public class CheckerBatchDetailModel
    {
        public MakerBatchSummaryModel Batch { get; set; } = new();
        public List<MakerSlipModel> Slips { get; set; } = [];
        public List<MakerApprovalLogModel> ApprovalLogs { get; set; } = [];
        public List<CheckerVarianceRowModel> VarianceRows { get; set; } = [];
        public bool CanAct { get; set; }
        public string SeparationGuardrailNote { get; set; } = string.Empty;
    }

    public class CheckerActionRequest
    {
        [MaxLength(500)]
        public string? Remarks { get; set; }
    }
}
