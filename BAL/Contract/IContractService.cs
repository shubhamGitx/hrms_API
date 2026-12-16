using HRMSAPI.MODEL.Common;
using HRMSAPI.MODEL.Contract;
using Microsoft.AspNetCore.Http;

namespace HRMSAPI.BAL.Contract;

public interface IContractService
{
    Task<ContractMasterDataDto> GetMasterDataAsync(CancellationToken token);
    Task<PagedResult<ContractListItemDto>> GetContractsAsync(ContractListFilterRequest filter, CancellationToken token);
    Task<ContractDetailsDto?> GetContractByIdAsync(long contractId, CancellationToken token);
    Task<long> CreateContractAsync(ContractCreationDto dto, long userId, string userName, CancellationToken token);
    Task<bool> ModifyContractAsync(ContractModificationDto dto, long userId, string userName, CancellationToken token);
    Task<bool> SubmitContractAsync(long contractId, ContractSubmitDto dto, long userId, string userName, CancellationToken token);
    Task<bool> VerifyContractAsync(ContractVerificationRequestDto dto, long userId, string userName, CancellationToken token);
    Task<bool> ApproveContractAsync(ContractApprovalRequestDto dto, long userId, string userName, CancellationToken token);
    Task<long> InitiateRenewalAsync(ContractRenewalInitiateDto dto, long userId, string userName, CancellationToken token);
    Task<bool> VerifyRenewalAsync(ContractRenewalActionDto dto, long userId, string userName, CancellationToken token);
    Task<long> ApproveRenewalAsync(ContractRenewalActionDto dto, long userId, string userName, CancellationToken token);
    Task<long> InitiateClosureAsync(ContractClosureInitiateDto dto, long userId, string userName, CancellationToken token);
    Task<bool> VerifyClosureAsync(ContractClosureActionDto dto, long userId, string userName, CancellationToken token);
    Task<bool> ApproveClosureAsync(ContractClosureActionDto dto, long userId, string userName, CancellationToken token);
    Task<ContractExpiryMonitoringResultDto> ProcessContractExpiryAsync(CancellationToken token);
    Task<IReadOnlyList<ContractHistoryItemDto>> GetContractHistoryAsync(long contractId, CancellationToken token);
    Task<ContractDashboardStatsDto> GetDashboardStatsAsync(long? departmentId, CancellationToken token);
    Task<IReadOnlyList<ContractListItemDto>> GetPendingVerificationsAsync(long? departmentId, CancellationToken token);
    Task<IReadOnlyList<ContractListItemDto>> GetPendingApprovalsAsync(long? departmentId, CancellationToken token);
    Task<IReadOnlyList<ContractRenewalItemDto>> GetPendingRenewalsAsync(long? departmentId, CancellationToken token);
    Task<ContractRenewalItemDto?> GetRenewalDetailsByContractIdAsync(long contractId, CancellationToken token);
    Task<IReadOnlyList<ContractClosureItemDto>> GetPendingClosuresAsync(long? departmentId, CancellationToken token);
    Task<IReadOnlyList<ContractListItemDto>> GetUpcomingExpiryAsync(int daysAhead, long? departmentId, CancellationToken token);
    Task<IReadOnlyList<ContractListItemDto>> GetExpiredContractsAsync(long? departmentId, CancellationToken token);
    Task<IReadOnlyList<ContractNotificationItemDto>> GetNotificationsAsync(long? departmentId, CancellationToken token);
    Task<IReadOnlyList<ContractReportItemDto>> GetReportsAsync(long? departmentId, int? statusId, CancellationToken token);
    Task<ContractDocumentDto> UploadContractDocumentAsync(long contractId, string docType, IFormFile file, long userId, CancellationToken token);
    Task<(byte[] Bytes, string MimeType, string FileName)> DownloadDocumentAsync(long documentId, CancellationToken token);
    Task<IReadOnlyList<ContractTaggedEmployeeDto>> GetTaggedEmployeesAsync(long contractId, CancellationToken token);
    Task<IReadOnlyList<AvailableEmployeeForContractDto>> GetAvailableEmployeesForContractAsync(long contractId, long departmentId, CancellationToken token);
    Task<TagEmployeesResultDto> TagEmployeesToContractAsync(long contractId, TagEmployeesRequestDto dto, long actorId, string actorName, CancellationToken token);
    Task<bool> UntagEmployeeFromContractAsync(long contractId, long employeeId, string? reason, long actorId, string actorName, CancellationToken token);
}
