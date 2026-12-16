using HRMSAPI.MODEL.Attendance;
using HRMSAPI.MODEL.Common;

namespace HRMSAPI.BAL.Attendance;

public interface ISelfAttendanceService
{
    Task<ApiResponse<AttendancePolicyDto>> GetPolicyAsync(long? officeId, CancellationToken cancellationToken = default);
    Task<ApiResponse<AttendancePolicyDto>> UpdatePolicyAsync(UpdateAttendancePolicyRequest request, string updatedBy, CancellationToken cancellationToken = default);

    Task<ApiResponse<EligibleDatesResponseDto>> GetEligibleDatesAsync(long employeeId, int? month, int? year, CancellationToken cancellationToken = default);
    Task<ApiResponse<BulkSubmitAttendanceResultDto>> SubmitSingleAsync(long employeeId, string performedByUserId, SubmitAttendanceRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<BulkSubmitAttendanceResultDto>> SubmitBulkAsync(long employeeId, string performedByUserId, BulkSubmitAttendanceRequest request, CancellationToken cancellationToken = default);

    Task<ApiResponse<IReadOnlyList<AttendanceRecordDto>>> GetMyAttendanceAsync(long employeeId, int? month, int? year, DateTime? fromDate, DateTime? toDate, string? attendanceStatus, string? submissionStatus, CancellationToken cancellationToken = default);
    Task<ApiResponse<MyAttendanceSummaryDto>> GetMySummaryAsync(long employeeId, int? month, int? year, string? attendanceStatus, CancellationToken cancellationToken = default);

    Task<ApiResponse<OfficerDashboardDto>> GetOfficerDashboardAsync(long actorId, string actorType, bool isSuperAdmin, CancellationToken cancellationToken = default);
    Task<ApiResponse<IReadOnlyList<AttendanceRecordDto>>> GetPendingApprovalsAsync(long actorId, string actorType, bool isSuperAdmin, long? employeeId, DateTime? attendanceDate, int? month, int? year, string? attendanceStatus, CancellationToken cancellationToken = default);
    Task<ApiResponse<IReadOnlyList<AttendanceRecordDto>>> GetEmployeeAttendanceAsync(long actorId, string actorType, bool isSuperAdmin, long? employeeId, DateTime? attendanceDate, int? month, int? year, string? attendanceStatus, string? submissionStatus, CancellationToken cancellationToken = default);
    Task<ApiResponse<IReadOnlyList<MappedEmployeeFilterDto>>> GetMappedEmployeesAsync(long actorId, string actorType, bool isSuperAdmin, CancellationToken cancellationToken = default);

    Task<ApiResponse<BulkApprovalItemResultDto>> ApproveSingleAsync(long attendanceId, long actorId, string actorType, bool isSuperAdmin, string performedByUserId, string? remarks, CancellationToken cancellationToken = default);
    Task<ApiResponse<BulkApprovalItemResultDto>> RejectSingleAsync(long attendanceId, long actorId, string actorType, bool isSuperAdmin, string performedByUserId, string? remarks, CancellationToken cancellationToken = default);
    Task<ApiResponse<BulkApprovalResultDto>> BulkApproveAsync(List<long> attendanceIds, long actorId, string actorType, bool isSuperAdmin, string performedByUserId, string? remarks, CancellationToken cancellationToken = default);
    Task<ApiResponse<BulkApprovalResultDto>> BulkRejectAsync(List<long> attendanceIds, long actorId, string actorType, bool isSuperAdmin, string performedByUserId, string? remarks, CancellationToken cancellationToken = default);

    Task<ApiResponse<IReadOnlyList<AttendanceActionLogDto>>> GetApprovalHistoryAsync(long attendanceId, long? employeeIdScope, long? actorId, string? actorType, bool isSuperAdmin, CancellationToken cancellationToken = default);
    Task<ApiResponse<IReadOnlyList<MonthlyAttendanceReportRowDto>>> GetMonthlyReportAsync(int month, int year, long? officeId, long? employeeId, long actorId, string actorType, bool isAdminOrSuper, CancellationToken cancellationToken = default);
    Task<byte[]> ExportMonthlyReportExcelAsync(int month, int year, long? officeId, long? employeeId, long actorId, string actorType, bool isAdminOrSuper, CancellationToken cancellationToken = default);
    Task<ApiResponse<IReadOnlyList<OfficeLookupDto>>> GetOfficesAsync(long? scopedOfficeId, CancellationToken cancellationToken = default);
}
