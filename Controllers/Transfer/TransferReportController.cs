using HRMSAPI.AppCode;
using HRMSAPI.BAL.Transfer;
using HRMSAPI.MODEL.Common;
using HRMSAPI.MODEL.Transfer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMSAPI.Controllers.Transfer;

[ApiController]
[Route("api/transfer-reports")]
[Authorize]
public sealed class TransferReportController(ITransferService transferService) : ControllerBase
{
    [HttpGet("stats")]
    public async Task<ActionResult<ApiResponse<TransferDashboardStatsDto>>> GetDashboardStats(
        [FromQuery] long? departmentId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = departmentId ?? (user.IsSuperAdmin ? null : user.DepartmentId);

        var stats = await transferService.GetDashboardStatsAsync(targetDept, cancellationToken);
        return Ok(ApiResponse<TransferDashboardStatsDto>.Ok(stats));
    }

    [HttpGet("district-summary")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<DistrictTransferSummaryDto>>>> GetDistrictSummary(
        [FromQuery] long? departmentId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = departmentId ?? (user.IsSuperAdmin ? null : user.DepartmentId);

        var report = await transferService.GetDistrictReportAsync(targetDept, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<DistrictTransferSummaryDto>>.Ok(report));
    }

    [HttpGet("posting-history")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EmployeePostingHistoryDto>>>> GetPostingHistory(
        [FromQuery] long? employeeId, [FromQuery] long? departmentId, CancellationToken cancellationToken)
    {
        var user = User.GetCurrentUserInfo();
        var targetDept = departmentId ?? (user.IsSuperAdmin ? null : user.DepartmentId);
        var targetEmp = employeeId ?? (user.IsDepartmentAdmin || user.IsSuperAdmin ? null : (long?)user.EffectiveUserId);

        var history = await transferService.GetPostingHistoryAsync(targetEmp, targetDept, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<EmployeePostingHistoryDto>>.Ok(history));
    }
}
