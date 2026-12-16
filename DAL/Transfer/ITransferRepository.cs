using HRMSAPI.MODEL.Contract;
using HRMSAPI.MODEL.Transfer;

namespace HRMSAPI.DAL.Transfer;

public interface ITransferRepository
{
    Task<TransferMasterDataDto> GetMasterDataAsync(short langCode, CancellationToken token);
    Task<IReadOnlyList<PostVacancyDto>> GetVacanciesAsync(long? departmentId, long? designationId, long? districtId, long? blockId, CancellationToken token);
    Task<EmployeeCurrentPostingDto?> GetEmployeeCurrentPostingAsync(long employeeId, CancellationToken token);
    Task<(bool Success, string Message, long RequestId, string RequestNumber)> SubmitTransferRequestAsync(long employeeId, SubmitTransferRequestDto dto, long createdBy, CancellationToken token);
    Task<(bool Success, string Message, long RequestId, string RequestNumber)> InitiateAdministrativeTransferAsync(AdministrativeTransferDto dto, long createdBy, CancellationToken token);
    Task<PagedResult<EmployeeTransferRequestItemDto>> GetTransferRequestsAsync(TransferListFilterRequest filter, CancellationToken token);
    Task<EmployeeTransferRequestItemDto?> GetTransferRequestByIdAsync(long id, CancellationToken token);
    Task<(bool Success, string Message, string NewStatus)> VerifyTransferRequestAsync(long requestId, long verifierId, string verifierName, string action, string remarks, CancellationToken token);
    Task<(bool Success, string Message, string NewStatus)> ApproveTransferRequestAsync(long requestId, long approverId, string approverName, string action, string remarks, CancellationToken token);
    Task<(bool Success, string Message, long OrderId, string OrderNumber)> GenerateTransferOrderAsync(long requestId, DateTime effectiveDate, string? docPath, string? remarks, long generatedBy, CancellationToken token);
    Task<(bool Success, string Message, long RelievingId)> SubmitRelievingAsync(SubmitRelievingDto dto, long recordedBy, CancellationToken token);
    Task<(bool Success, string Message, long JoiningId)> SubmitJoiningAsync(SubmitJoiningDto dto, long recordedBy, CancellationToken token);
    Task<IReadOnlyList<TransferTimelineDto>> GetEmployeeTransferHistoryAsync(long employeeId, CancellationToken token);
    Task<IReadOnlyList<EmployeePostingHistoryDto>> GetPostingHistoryAsync(long? employeeId, long? departmentId, CancellationToken token);
    Task<TransferDashboardStatsDto> GetDashboardStatsAsync(long? departmentId, CancellationToken token);
    Task<IReadOnlyList<DistrictTransferSummaryDto>> GetDistrictReportAsync(long? departmentId, CancellationToken token);
}
