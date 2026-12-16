using System;
using System.Collections.Generic;
using HRMSAPI.MODEL.Leave;

namespace HRMSAPI.MODEL.TaskModule;

public sealed class TaskLeaveListItemDto
{
    public long LeaveId { get; set; }
    public string ApplicationNo { get; set; } = string.Empty;
    public long EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? DesignationName { get; set; }
    public string? DepartmentName { get; set; }
    public string? OfficeName { get; set; }
    public long LeaveTypeId { get; set; }
    public string LeaveTypeCode { get; set; } = string.Empty;
    public string? LeaveReason { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal TotalDays { get; set; }
    public bool IsHalfDay { get; set; }
    public bool StationLeaveRequired { get; set; }
    public DateTime AppliedDate { get; set; }
    public int? WorkflowId { get; set; }
    public string? WorkflowName { get; set; }
    public int? CurrentWorkflowLevelId { get; set; }
    public int CurrentLevelNo { get; set; } = 1;
    public string CurrentLevelName { get; set; } = "Level 1";
    public long? CurrentApproverId { get; set; }
    public string? CurrentApproverType { get; set; }
    public string LeaveStatus { get; set; } = "PENDING";
    public string? LatestRemarks { get; set; }
    public bool AllowForward { get; set; } = true;
    public bool AllowReject { get; set; } = true;
    public bool AllowApprove { get; set; } = false;
    public bool IsFinalLevel { get; set; } = false;
    public int? NextLevelNo { get; set; }
    public string? NextLevelName { get; set; }
}

public sealed class WorkflowActionHistoryDto
{
    public long ActionId { get; set; }
    public long WorkflowInstanceRef { get; set; }
    public int WorkflowId { get; set; }
    public int? LevelId { get; set; }
    public int? LevelNo { get; set; }
    public string? LevelName { get; set; }
    public long ActionBy { get; set; }
    public string? ActionByName { get; set; }
    public string? ActionByDesignation { get; set; }
    public string? ActionByType { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public string? ActionRemarks { get; set; }
    public int? NextToLevelId { get; set; }
    public long? NextToUserId { get; set; }
    public string? NextToUserName { get; set; }
    public DateTime ActionDate { get; set; }
}

public sealed class TaskLeaveDetailDto
{
    public TaskLeaveListItemDto Leave { get; set; } = new();
    public IReadOnlyList<WorkflowActionHistoryDto> AuditHistory { get; set; } = Array.Empty<WorkflowActionHistoryDto>();
    public decimal AvailableBalance { get; set; }
    public decimal PendingBalance { get; set; }
    public decimal ConsumedBalance { get; set; }
}

public sealed class TaskLeaveActionRequest
{
    public long LeaveId { get; set; }
    public string Action { get; set; } = string.Empty; // FORWARD, APPROVE, REJECT
    public string? Remarks { get; set; }
}

public sealed class TaskLeaveActionResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public long LeaveId { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public int? NextLevelNo { get; set; }
    public string? NextLevelName { get; set; }
    public string? NextApproverName { get; set; }
}

public sealed class TaskLeavePagedResponse
{
    public IReadOnlyList<TaskLeaveListItemDto> Items { get; set; } = Array.Empty<TaskLeaveListItemDto>();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
}
