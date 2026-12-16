using HRMSAPI.MODEL.Contract;

namespace HRMSAPI.DAL.Contract;

public interface IContractRepository
{
    Task<ContractMasterDataDto> GetMasterDataAsync(CancellationToken token);
    Task<PagedResult<ContractListItemDto>> GetContractsAsync(ContractListFilterRequest filter, CancellationToken token);
    Task<ContractDetailsDto?> GetContractByIdAsync(long contractId, CancellationToken token);
    Task<bool> ContractNoExistsInDepartmentAsync(string contractNo, long departmentId, long? excludeContractId, CancellationToken token);
    Task<long> CreateContractAsync(ContractCreationDto dto, long userId, string userName, CancellationToken token);
    Task<bool> ModifyContractAsync(ContractModificationDto dto, long userId, string userName, CancellationToken token);
    Task<bool> SubmitContractAsync(long contractId, long userId, string userName, string? remarks, CancellationToken token);
    Task<bool> VerifyContractAsync(long contractId, string action, string remarks, long userId, string userName, CancellationToken token);
    Task<bool> ApproveContractAsync(long contractId, string action, string remarks, long userId, string userName, CancellationToken token);
    Task<long> InitiateRenewalAsync(ContractRenewalInitiateDto dto, long userId, string userName, CancellationToken token);
    Task<bool> VerifyRenewalAsync(long renewalId, string action, string remarks, long userId, string userName, CancellationToken token);
    Task<long> ApproveRenewalAsync(long renewalId, string action, string remarks, long userId, string userName, CancellationToken token);
    Task<long> InitiateClosureAsync(ContractClosureInitiateDto dto, long userId, string userName, CancellationToken token);
    Task<bool> VerifyClosureAsync(long closureId, string action, string remarks, long userId, string userName, CancellationToken token);
    Task<bool> ApproveClosureAsync(long closureId, string action, string remarks, long userId, string userName, CancellationToken token);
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
    Task<long> SaveDocumentAsync(long contractId, string docType, string fileName, string filePath, string ext, long size, string mime, long userId, CancellationToken token);
    Task<IReadOnlyList<ContractDocumentDto>> GetDocumentsAsync(long contractId, CancellationToken token);
    Task<ContractDocumentDto?> GetDocumentByIdAsync(long documentId, CancellationToken token);
    Task<IReadOnlyList<ContractTaggedEmployeeDto>> GetTaggedEmployeesAsync(long contractId, CancellationToken token);
    Task<IReadOnlyList<AvailableEmployeeForContractDto>> GetAvailableEmployeesForContractAsync(long contractId, long departmentId, CancellationToken token);
    Task<TagEmployeesResultDto> TagEmployeesToContractAsync(long contractId, TagEmployeesRequestDto dto, long actorId, string actorName, CancellationToken token);
    Task<bool> UntagEmployeeFromContractAsync(long contractId, long employeeId, string? reason, long actorId, string actorName, CancellationToken token);
}
