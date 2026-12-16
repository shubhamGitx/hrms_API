using System.Security.Claims;
using HRMSAPI.BAL.Attendance;
using HRMSAPI.MODEL.Attendance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Attendance;

[ApiController]
[Route("api/attendance")]
[Authorize]
public sealed class AttendanceController(ISelfAttendanceService attendanceService) : ControllerBase
{
    private (long? EmployeeId, long? OfficialId, long? OfficeId, string RoleCode, string UserId) GetClaims()
    {
        long? employeeId = long.TryParse(User.FindFirstValue("employeeId"), out var emp) && emp > 0 ? emp : null;
        long? officialId = long.TryParse(User.FindFirstValue("officialId"), out var off) && off > 0 ? off : null;
        long? officeId = long.TryParse(User.FindFirstValue("officeId"), out var ofc) && ofc > 0 ? ofc : null;
        var roleCode = (User.FindFirstValue("roleCode") ?? string.Empty).Trim().ToUpperInvariant();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? "UNKNOWN";
        return (employeeId, officialId, officeId, roleCode, userId);
    }

    private (long ActorId, string ActorType, bool IsSuperAdmin) ResolveOfficerActor(
        long? employeeId, long? officialId, string roleCode)
    {
        bool isSuperAdmin = roleCode is "SUP" or "SUPERADMIN";
        if (officialId.HasValue && officialId.Value > 0)
        {
            return (officialId.Value, "GOVERNMENT", isSuperAdmin);
        }
        if (employeeId.HasValue && employeeId.Value > 0)
        {
            return (employeeId.Value, "CONTRACTUAL", isSuperAdmin);
        }
        return (0, "GOVERNMENT", isSuperAdmin);
    }

    // ==================== EMPLOYEE ENDPOINTS ====================

    [HttpGet("eligible-dates")]
    public async Task<ActionResult<ApiResponse<EligibleDatesResponseDto>>> GetEligibleDates(
        [FromQuery] int? month,
        [FromQuery] int? year,
        CancellationToken cancellationToken)
    {
        var (employeeId, _, _, _, _) = GetClaims();
        if (!employeeId.HasValue)
        {
            return Unauthorized(ApiResponse.Fail<EligibleDatesResponseDto>("Employee identity claim not found."));
        }

        var response = await attendanceService.GetEligibleDatesAsync(employeeId.Value, month, year, cancellationToken);
        return Ok(response);
    }

    [HttpPost("submit")]
    public async Task<ActionResult<ApiResponse<BulkSubmitAttendanceResultDto>>> SubmitSingle(
        [FromBody] SubmitAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        var (employeeId, _, _, _, userId) = GetClaims();
        if (!employeeId.HasValue)
        {
            return Unauthorized(ApiResponse.Fail<BulkSubmitAttendanceResultDto>("Employee identity claim not found."));
        }

        var response = await attendanceService.SubmitSingleAsync(employeeId.Value, userId, request, cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [HttpPost("bulk-submit")]
    public async Task<ActionResult<ApiResponse<BulkSubmitAttendanceResultDto>>> SubmitBulk(
        [FromBody] BulkSubmitAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        var (employeeId, _, _, _, userId) = GetClaims();
        if (!employeeId.HasValue)
        {
            return Unauthorized(ApiResponse.Fail<BulkSubmitAttendanceResultDto>("Employee identity claim not found."));
        }

        var response = await attendanceService.SubmitBulkAsync(employeeId.Value, userId, request, cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [HttpGet("my-attendance")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AttendanceRecordDto>>>> GetMyAttendance(
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? attendanceStatus,
        [FromQuery] string? submissionStatus,
        CancellationToken cancellationToken)
    {
        var (employeeId, _, _, _, _) = GetClaims();
        if (!employeeId.HasValue)
        {
            return Unauthorized(ApiResponse.Fail<IReadOnlyList<AttendanceRecordDto>>("Employee identity claim not found."));
        }

        var response = await attendanceService.GetMyAttendanceAsync(
            employeeId.Value, month, year, fromDate, toDate, attendanceStatus, submissionStatus, cancellationToken);
        return Ok(response);
    }

    [HttpGet("my-summary")]
    public async Task<ActionResult<ApiResponse<MyAttendanceSummaryDto>>> GetMySummary(
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] string? attendanceStatus,
        CancellationToken cancellationToken)
    {
        var (employeeId, _, _, _, _) = GetClaims();
        if (!employeeId.HasValue)
        {
            return Unauthorized(ApiResponse.Fail<MyAttendanceSummaryDto>("Employee identity claim not found."));
        }

        var response = await attendanceService.GetMySummaryAsync(
            employeeId.Value, month, year, attendanceStatus, cancellationToken);
        return Ok(response);
    }

    // ==================== OFFICER APPROVAL ENDPOINTS ====================

    [HttpGet("officer-dashboard")]
    public async Task<ActionResult<ApiResponse<OfficerDashboardDto>>> GetOfficerDashboard(CancellationToken cancellationToken)
    {
        var (employeeId, officialId, _, roleCode, _) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(employeeId, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.GetOfficerDashboardAsync(actorId, actorType, isSuperAdmin, cancellationToken);
        return Ok(response);
    }

    [HttpGet("mapped-employees")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MappedEmployeeFilterDto>>>> GetMappedEmployees(CancellationToken cancellationToken)
    {
        var (employeeId, officialId, _, roleCode, _) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(employeeId, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.GetMappedEmployeesAsync(actorId, actorType, isSuperAdmin, cancellationToken);
        return Ok(response);
    }

    [HttpGet("pending-approvals")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AttendanceRecordDto>>>> GetPendingApprovals(
        [FromQuery] long? employeeId,
        [FromQuery] DateTime? attendanceDate,
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] string? attendanceStatus,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, _, roleCode, _) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.GetPendingApprovalsAsync(
            actorId, actorType, isSuperAdmin, employeeId, attendanceDate, month, year, attendanceStatus, cancellationToken);
        return Ok(response);
    }

    [HttpGet("employee-attendance")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AttendanceRecordDto>>>> GetEmployeeAttendance(
        [FromQuery] long? employeeId,
        [FromQuery] DateTime? attendanceDate,
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] string? attendanceStatus,
        [FromQuery] string? submissionStatus,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, _, roleCode, _) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.GetEmployeeAttendanceAsync(
            actorId, actorType, isSuperAdmin, employeeId, attendanceDate, month, year, attendanceStatus, submissionStatus, cancellationToken);
        return Ok(response);
    }

    [HttpPut("approve/{attendanceId:long}")]
    public async Task<ActionResult<ApiResponse<BulkApprovalItemResultDto>>> ApproveSingle(
        long attendanceId,
        [FromBody] ApprovalActionRequest? request,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, _, roleCode, userId) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.ApproveSingleAsync(
            attendanceId, actorId, actorType, isSuperAdmin, userId, request?.Remarks, cancellationToken);
        if (!response.Success && response.Message.StartsWith("Unauthorized", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, response);
        }
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [HttpPut("reject/{attendanceId:long}")]
    public async Task<ActionResult<ApiResponse<BulkApprovalItemResultDto>>> RejectSingle(
        long attendanceId,
        [FromBody] ApprovalActionRequest? request,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, _, roleCode, userId) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.RejectSingleAsync(
            attendanceId, actorId, actorType, isSuperAdmin, userId, request?.Remarks, cancellationToken);
        if (!response.Success && response.Message.StartsWith("Unauthorized", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, response);
        }
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [HttpPost("bulk-approve")]
    public async Task<ActionResult<ApiResponse<BulkApprovalResultDto>>> BulkApprove(
        [FromBody] BulkApprovalRequest request,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, _, roleCode, userId) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.BulkApproveAsync(
            request.AttendanceIds, actorId, actorType, isSuperAdmin, userId, request.Remarks, cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [HttpPost("bulk-reject")]
    public async Task<ActionResult<ApiResponse<BulkApprovalResultDto>>> BulkReject(
        [FromBody] BulkApprovalRequest request,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, _, roleCode, userId) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        if (actorId <= 0 && !isSuperAdmin)
        {
            return Forbid();
        }

        var response = await attendanceService.BulkRejectAsync(
            request.AttendanceIds, actorId, actorType, isSuperAdmin, userId, request.Remarks, cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [HttpGet("approval-history/{attendanceId:long}")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AttendanceActionLogDto>>>> GetApprovalHistory(
        long attendanceId,
        CancellationToken cancellationToken)
    {
        var (employeeId, officialId, _, roleCode, _) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(employeeId, officialId, roleCode);

        var response = await attendanceService.GetApprovalHistoryAsync(
            attendanceId, employeeId, actorId > 0 ? actorId : null, actorType, isSuperAdmin, cancellationToken);
        return Ok(response);
    }

    // ==================== ADMIN & REPORT ENDPOINTS ====================

    [HttpGet("policy")]
    public async Task<ActionResult<ApiResponse<AttendancePolicyDto>>> GetPolicy(CancellationToken cancellationToken)
    {
        var (_, _, officeId, _, _) = GetClaims();
        var response = await attendanceService.GetPolicyAsync(officeId, cancellationToken);
        return Ok(response);
    }

    [HttpPut("policy")]
    public async Task<ActionResult<ApiResponse<AttendancePolicyDto>>> UpdatePolicy(
        [FromBody] UpdateAttendancePolicyRequest request,
        CancellationToken cancellationToken)
    {
        var (_, _, _, roleCode, userId) = GetClaims();
        if (roleCode is not ("DADM" or "SUP" or "SUPERADMIN"))
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail<AttendancePolicyDto>("Only Department Admin or Super Admin may update attendance policy."));
        }

        var response = await attendanceService.UpdatePolicyAsync(request, userId, cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [HttpGet("monthly-report")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MonthlyAttendanceReportRowDto>>>> GetMonthlyReport(
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] long? officeId,
        [FromQuery] long? employeeId,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, userOfficeId, roleCode, _) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        bool isAdminOrSuper = isSuperAdmin || roleCode is "DADM" or "SMAKER" or "SCHECKER" or "DDO";

        var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
        int targetMonth = month is >= 1 and <= 12 ? month.Value : istNow.Month;
        int targetYear = year is >= 2000 and <= 2100 ? year.Value : istNow.Year;
        long? effectiveOffice = isSuperAdmin ? officeId : (roleCode == "DADM" ? (officeId ?? userOfficeId) : officeId);

        var response = await attendanceService.GetMonthlyReportAsync(
            targetMonth, targetYear, effectiveOffice, employeeId, actorId, actorType, isAdminOrSuper, cancellationToken);
        return Ok(response);
    }

    [HttpGet("monthly-report/export")]
    public async Task<IActionResult> ExportMonthlyReport(
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] long? officeId,
        [FromQuery] long? employeeId,
        CancellationToken cancellationToken)
    {
        var (empClaim, officialId, userOfficeId, roleCode, _) = GetClaims();
        var (actorId, actorType, isSuperAdmin) = ResolveOfficerActor(empClaim, officialId, roleCode);
        bool isAdminOrSuper = isSuperAdmin || roleCode is "DADM" or "SMAKER" or "SCHECKER" or "DDO";

        var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
        int targetMonth = month is >= 1 and <= 12 ? month.Value : istNow.Month;
        int targetYear = year is >= 2000 and <= 2100 ? year.Value : istNow.Year;
        long? effectiveOffice = isSuperAdmin ? officeId : (roleCode == "DADM" ? (officeId ?? userOfficeId) : officeId);

        var bytes = await attendanceService.ExportMonthlyReportExcelAsync(
            targetMonth, targetYear, effectiveOffice, employeeId, actorId, actorType, isAdminOrSuper, cancellationToken);

        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Monthly_Attendance_Report_{targetYear}_{targetMonth:D2}.xlsx");
    }

    [HttpGet("offices")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<OfficeLookupDto>>>> GetOffices(CancellationToken cancellationToken)
    {
        var (_, _, userOfficeId, roleCode, _) = GetClaims();
        long? scopedOffice = roleCode is "SUP" or "SUPERADMIN" ? null : userOfficeId;
        var response = await attendanceService.GetOfficesAsync(scopedOffice, cancellationToken);
        return Ok(response);
    }
}
