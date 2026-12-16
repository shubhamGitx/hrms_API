using HRMSAPI.MODEL.Attendance;

namespace HRMSAPI.DAL.Attendance;

public interface ISelfAttendanceRepository
{
    Task<AttendancePolicyDto> GetEffectivePolicyAsync(long? officeId, CancellationToken cancellationToken = default);
    Task<AttendancePolicyDto> UpdatePolicyAsync(UpdateAttendancePolicyRequest request, string updatedBy, CancellationToken cancellationToken = default);

    Task<EligibleDatesResponseDto> GetEligibleDatesAsync(long employeeId, int? month, int? year, CancellationToken cancellationToken = default);
    Task<BulkSubmitAttendanceResultDto> SubmitAttendanceAsync(long employeeId, string performedByUserId, List<DateTime> dates, string attendanceStatus, string? employeeRemarks, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AttendanceRecordDto>> GetMyAttendanceAsync(long employeeId, int? month, int? year, DateTime? fromDate, DateTime? toDate, string? attendanceStatus, string? submissionStatus, CancellationToken cancellationToken = default);
    Task<MyAttendanceSummaryDto> GetMySummaryAsync(long employeeId, int month, int year, string? attendanceStatus, CancellationToken cancellationToken = default);

    Task<OfficerDashboardDto> GetOfficerDashboardAsync(long actorId, string actorType, bool isSuperAdmin, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceRecordDto>> GetPendingApprovalsAsync(long actorId, string actorType, bool isSuperAdmin, long? employeeId, DateTime? attendanceDate, int? month, int? year, string? attendanceStatus, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceRecordDto>> GetEmployeeAttendanceForOfficerAsync(long actorId, string actorType, bool isSuperAdmin, long? employeeId, DateTime? attendanceDate, int? month, int? year, string? attendanceStatus, string? submissionStatus, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MappedEmployeeFilterDto>> GetMappedEmployeesForOfficerAsync(long actorId, string actorType, bool isSuperAdmin, CancellationToken cancellationToken = default);

    Task<BulkApprovalItemResultDto> ProcessSingleDecisionAsync(long attendanceId, long actorId, string actorType, bool isSuperAdmin, string performedByUserId, bool approve, string? remarks, CancellationToken cancellationToken = default);
    Task<BulkApprovalResultDto> ProcessBulkDecisionAsync(List<long> attendanceIds, long actorId, string actorType, bool isSuperAdmin, string performedByUserId, bool approve, string? remarks, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AttendanceActionLogDto>> GetApprovalHistoryAsync(long attendanceId, long? employeeIdScope, long? actorId, string? actorType, bool isSuperAdmin, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonthlyAttendanceReportRowDto>> GetMonthlyReportAsync(int month, int year, long? officeId, long? employeeId, long actorId, string actorType, bool isAdminOrSuper, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OfficeLookupDto>> GetOfficesAsync(long? scopedOfficeId, CancellationToken cancellationToken = default);
}
