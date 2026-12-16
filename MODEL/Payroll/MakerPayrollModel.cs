using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace hrmsAPI.MODEL.Payroll
{
    public class MakerOfficeContextModel
    {
        public long OfficeId { get; set; }
        public string OfficeName { get; set; } = string.Empty;
        public string DdoCode { get; set; } = string.Empty;
        public string AttendanceCycleType { get; set; } = "CUTOFF_CYCLE";
        public int AttendanceCutoffDay { get; set; } = 20;
        public int PayrollRunDay { get; set; } = 25;
    }

    public class MakerEligibleEmployeeModel
    {
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
        public long SalaryHeaderId { get; set; }
        public decimal ConfiguredGross { get; set; }
        public decimal ConfiguredDeductions { get; set; }
        public decimal ConfiguredNet { get; set; }
        public int TotalDays { get; set; }
        public decimal LopDays { get; set; }
        public decimal PaidDays { get; set; }
        public string AttendanceStatus { get; set; } = string.Empty;
        public bool IsEligible { get; set; }
        public bool IsOnHold { get; set; }
        public string EligibilityNote { get; set; } = string.Empty;
        public bool HasPendingAdjustment { get; set; }
    }

    public class MakerBatchSummaryModel
    {
        public long BatchId { get; set; }
        public int PayYear { get; set; }
        public int PayMonth { get; set; }
        public string FinancialYear { get; set; } = string.Empty;
        public string BillType { get; set; } = string.Empty;
        public int BillSeq { get; set; }
        public string BillNo { get; set; } = string.Empty;
        public int StaffCount { get; set; }
        public decimal TotalGross { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal TotalNetPayable { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? ReturnRemarks { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? SubmittedAt { get; set; }
    }

    public class MakerDashboardModel
    {
        public int PayYear { get; set; }
        public int PayMonth { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;
        public MakerOfficeContextModel Office { get; set; } = new();
        public int TotalOfficeStaff { get; set; }
        public int AttendanceLockedCount { get; set; }
        public bool IsAttendanceLocked { get; set; }
        public int EligibleCount { get; set; }
        public int ActiveLockedSalaryCount { get; set; }
        public int ExcludedDraftCount { get; set; }
        public int AdjustmentCount { get; set; }
        public int ArrearAdjustmentCount { get; set; }
        public int RecoveryAdjustmentCount { get; set; }
        public int DraftBillCount { get; set; }
        public int ReturnedBillCount { get; set; }
        public int BouncedOrHeldCount { get; set; }
        public MakerBatchSummaryModel? ReturnedNoticeBatch { get; set; }
        public List<MakerBatchSummaryModel> Batches { get; set; } = [];
        public List<MakerEligibleEmployeeModel> Employees { get; set; } = [];
    }

    public class MakerAttendanceRowModel
    {
        public long AttendanceId { get; set; }
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
        public DateTime AttendanceFrom { get; set; }
        public DateTime AttendanceTo { get; set; }
        public int TotalDays { get; set; }
        public decimal LopDays { get; set; }
        public decimal PrevMonthLopDays { get; set; }
        public decimal PaidDays { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? LockedBy { get; set; }
        public DateTimeOffset? LockedAt { get; set; }
    }

    public class MakerAdjustmentComponentModel
    {
        public long ComponentId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ComponentType { get; set; } = string.Empty;
    }

    public class MakerAdjustmentRowModel
    {
        public long AdjustmentId { get; set; }
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public long ComponentId { get; set; }
        public string ComponentCode { get; set; } = string.Empty;
        public string ComponentName { get; set; } = string.Empty;
        public string ComponentType { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string OrderNo { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public long? BatchId { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
    }

    public class CreateMakerAdjustmentModel
    {
        [Range(1, long.MaxValue)]
        public long EmployeeId { get; set; }

        [Range(1, 12)]
        public int PayMonth { get; set; }

        [Range(2020, 2100)]
        public int PayYear { get; set; }

        [Range(1, long.MaxValue)]
        public long ComponentId { get; set; }

        [Range(0.01, double.MaxValue)]
        public decimal Amount { get; set; }

        [Required]
        [MaxLength(60)]
        public string OrderNo { get; set; } = string.Empty;

        [MaxLength(250)]
        public string? Remarks { get; set; }
    }

    public class GenerateMakerBatchRequest
    {
        [Range(2020, 2100)]
        public int PayYear { get; set; }

        [Range(1, 12)]
        public int PayMonth { get; set; }

        [Required]
        public string BillType { get; set; } = "REGULAR";
    }

    public class SubmitMakerBatchRequest
    {
        [MaxLength(500)]
        public string? Remarks { get; set; }
    }

    public class MakerSlipComponentModel
    {
        public long SlipComponentId { get; set; }
        public long SlipId { get; set; }
        public long ComponentId { get; set; }
        public string ComponentCode { get; set; } = string.Empty;
        public string ComponentName { get; set; } = string.Empty;
        public string ComponentType { get; set; } = string.Empty;
        public int CalcPriority { get; set; }
        public decimal ConfiguredAmount { get; set; }
        public decimal CalculatedAmount { get; set; }
        public string? ProrationNote { get; set; }
    }

    public class MakerSlipModel
    {
        public long SlipId { get; set; }
        public long BatchId { get; set; }
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
        public string? BankAccountNo { get; set; }
        public string? IfscCode { get; set; }
        public int TotalDays { get; set; }
        public decimal LopDays { get; set; }
        public decimal PaidDays { get; set; }
        public decimal GrossEarnings { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal NetPayable { get; set; }
        public bool IsOnHold { get; set; }
        public string? HoldReason { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public string? UtrNo { get; set; }
        public DateTime? PaymentDate { get; set; }
        public List<MakerSlipComponentModel> Components { get; set; } = [];
    }

    public class MakerApprovalLogModel
    {
        public long LogId { get; set; }
        public long BatchId { get; set; }
        public string ActionBy { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string ActionType { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public DateTimeOffset ActionAt { get; set; }
    }

    public class MakerBatchDetailModel
    {
        public MakerBatchSummaryModel Batch { get; set; } = new();
        public List<MakerSlipModel> Slips { get; set; } = [];
        public List<MakerApprovalLogModel> ApprovalLogs { get; set; } = [];
    }

    public class MakerMutationResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public long? Id { get; set; }
    }
}
