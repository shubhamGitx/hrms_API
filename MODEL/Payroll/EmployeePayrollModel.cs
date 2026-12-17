using System;
using System.Collections.Generic;

namespace hrmsAPI.MODEL.Payroll
{
    public class EmployeePayslipComponentModel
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

    public class EmployeePayslipModel
    {
        public long SlipId { get; set; }
        public long BatchId { get; set; }
        public string BillNo { get; set; } = string.Empty;
        public string BillType { get; set; } = string.Empty;
        public int PayYear { get; set; }
        public int PayMonth { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;
        public string FinancialYear { get; set; } = string.Empty;
        public string BatchStatus { get; set; } = string.Empty;
        public string OfficeName { get; set; } = string.Empty;
        public string DdoCode { get; set; } = string.Empty;
        public long EmployeeId { get; set; }
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DesignationName { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public DateTime? JoiningDate { get; set; }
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
        public DateTimeOffset? ApprovedOrDisbursedAt { get; set; }
        public List<EmployeePayslipComponentModel> Components { get; set; } = [];
    }
}
