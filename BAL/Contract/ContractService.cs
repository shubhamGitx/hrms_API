using HRMSAPI.DAL.Contract;
using HRMSAPI.MODEL.Contract;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace HRMSAPI.BAL.Contract;

public sealed class ContractService(
    IContractRepository repository,
    IWebHostEnvironment environment) : IContractService
{
    public Task<ContractMasterDataDto> GetMasterDataAsync(CancellationToken token) =>
        repository.GetMasterDataAsync(token);

    public Task<PagedResult<ContractListItemDto>> GetContractsAsync(ContractListFilterRequest filter, CancellationToken token) =>
        repository.GetContractsAsync(filter, token);

    public Task<ContractDetailsDto?> GetContractByIdAsync(long contractId, CancellationToken token) =>
        repository.GetContractByIdAsync(contractId, token);

    public async Task<long> CreateContractAsync(ContractCreationDto dto, long userId, string userName, CancellationToken token)
    {
        // 1. Validations
        if (dto.DepartmentId <= 0)
            throw new ArgumentException("Valid department selection is required.");

        if (string.IsNullOrWhiteSpace(dto.ContractNo))
            throw new ArgumentException("Contract Number is mandatory.");

        if (string.IsNullOrWhiteSpace(dto.ContractName))
            throw new ArgumentException("Contract Name / Subject is mandatory.");

        if (dto.ContractTypeId <= 0)
            throw new ArgumentException("Valid contract type must be selected.");

        if (dto.ContractToDate <= dto.ContractFromDate)
            throw new ArgumentException("Contract To Date must be greater than Contract From Date.");

        if (dto.TotalEmployeeStrength <= 0)
            throw new ArgumentException("Total Sanctioned Employee Strength must be greater than zero.");

        // 2. Uniqueness check within department
        var exists = await repository.ContractNoExistsInDepartmentAsync(dto.ContractNo, dto.DepartmentId, null, token);
        if (exists)
            throw new InvalidOperationException($"Contract Number '{dto.ContractNo}' already exists within the specified department.");

        return await repository.CreateContractAsync(dto, userId, userName, token);
    }

    public async Task<bool> ModifyContractAsync(ContractModificationDto dto, long userId, string userName, CancellationToken token)
    {
        var existing = await repository.GetContractByIdAsync(dto.ContractId, token)
            ?? throw new KeyNotFoundException($"Contract with ID {dto.ContractId} was not found.");

        // Allow modification of draft (1) or returned (3), or approved (5) as amendment
        if (existing.ContractStatusId != 1 && existing.ContractStatusId != 3 && existing.ContractStatusId != 5)
        {
            throw new InvalidOperationException($"Contracts in status '{existing.StatusName}' cannot be modified. Only Draft, Returned, or Approved contracts can be edited.");
        }

        if (dto.ContractToDate <= dto.ContractFromDate)
            throw new ArgumentException("Contract To Date must be greater than Contract From Date.");

        if (dto.TotalEmployeeStrength <= 0)
            throw new ArgumentException("Total Sanctioned Employee Strength must be greater than zero.");

        if (dto.TotalEmployeeStrength < existing.EngagedEmployees)
            throw new ArgumentException($"Total Employee Strength cannot be reduced below current engaged employees ({existing.EngagedEmployees}).");

        if (string.IsNullOrWhiteSpace(dto.ModificationRemarks))
            throw new ArgumentException("Modification remarks are mandatory to maintain change audit.");

        return await repository.ModifyContractAsync(dto, userId, userName, token);
    }

    public async Task<bool> SubmitContractAsync(long contractId, ContractSubmitDto dto, long userId, string userName, CancellationToken token)
    {
        var existing = await repository.GetContractByIdAsync(contractId, token)
            ?? throw new KeyNotFoundException($"Contract with ID {contractId} was not found.");

        if (existing.ContractStatusId != 1 && existing.ContractStatusId != 3)
            throw new InvalidOperationException($"Only Draft or Returned contracts can be submitted for verification. Current status is '{existing.StatusName}'.");

        return await repository.SubmitContractAsync(contractId, userId, userName, dto.Remarks, token);
    }

    public async Task<bool> VerifyContractAsync(ContractVerificationRequestDto dto, long userId, string userName, CancellationToken token)
    {
        var existing = await repository.GetContractByIdAsync(dto.ContractId, token)
            ?? throw new KeyNotFoundException($"Contract with ID {dto.ContractId} was not found.");

        if (existing.ContractStatusId != 2)
            throw new InvalidOperationException($"Only contracts in 'Submitted / Pending Verification' status can be verified. Current status is '{existing.StatusName}'.");

        var action = dto.Action.ToUpperInvariant();
        if (action == "FORWARD") action = "VERIFY_FORWARD";
        if (action == "RETURN") action = "RETURN_CORRECTION";
        if (action != "VERIFY_FORWARD" && action != "RETURN_CORRECTION" && action != "REJECT")
            throw new ArgumentException("Invalid action. Must be 'VERIFY_FORWARD', 'RETURN_CORRECTION', or 'REJECT'.");

        if (string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Verification remarks are mandatory.");

        return await repository.VerifyContractAsync(dto.ContractId, action, dto.Remarks, userId, userName, token);
    }

    public async Task<bool> ApproveContractAsync(ContractApprovalRequestDto dto, long userId, string userName, CancellationToken token)
    {
        var existing = await repository.GetContractByIdAsync(dto.ContractId, token)
            ?? throw new KeyNotFoundException($"Contract with ID {dto.ContractId} was not found.");

        if (existing.ContractStatusId != 4)
            throw new InvalidOperationException($"Only contracts in 'Verified / Pending Approval' status can be approved. Current status is '{existing.StatusName}'.");

        var action = dto.Action.ToUpperInvariant();
        if (action != "APPROVE" && action != "REJECT" && action != "RETURN_CLARIFICATION")
            throw new ArgumentException("Invalid action. Must be 'APPROVE', 'REJECT', or 'RETURN_CLARIFICATION'.");

        if (string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Approval remarks are mandatory.");

        return await repository.ApproveContractAsync(dto.ContractId, action, dto.Remarks, userId, userName, token);
    }

    public async Task<long> InitiateRenewalAsync(ContractRenewalInitiateDto dto, long userId, string userName, CancellationToken token)
    {
        var existing = await repository.GetContractByIdAsync(dto.OriginalContractId, token)
            ?? throw new KeyNotFoundException($"Original contract with ID {dto.OriginalContractId} was not found.");

        if (existing.ContractStatusId != 5 && existing.ContractStatusId != 8)
            throw new InvalidOperationException($"Only Active or Expiring Soon contracts can be renewed. Current status is '{existing.StatusName}'.");

        if (dto.NewToDate <= dto.NewFromDate)
            throw new ArgumentException("Renewal Contract To Date must be greater than New From Date.");

        if (dto.NewFromDate <= existing.ContractFromDate)
            throw new ArgumentException("New Contract From Date should not precede the original contract start date.");

        if (dto.RevisedEmployeeStrength <= 0)
            throw new ArgumentException("Revised Employee Strength must be greater than zero.");

        return await repository.InitiateRenewalAsync(dto, userId, userName, token);
    }

    public async Task<bool> VerifyRenewalAsync(ContractRenewalActionDto dto, long userId, string userName, CancellationToken token)
    {
        var action = dto.Action.ToUpperInvariant();
        if (action == "FORWARD") action = "VERIFY_FORWARD";
        if (action != "VERIFY_FORWARD" && action != "REJECT")
            throw new ArgumentException("Action must be 'VERIFY_FORWARD' or 'REJECT'.");

        if (string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Verification remarks are mandatory.");

        return await repository.VerifyRenewalAsync(dto.RenewalId, action, dto.Remarks, userId, userName, token);
    }

    public async Task<long> ApproveRenewalAsync(ContractRenewalActionDto dto, long userId, string userName, CancellationToken token)
    {
        var action = dto.Action.ToUpperInvariant();
        if (action != "APPROVE" && action != "REJECT")
            throw new ArgumentException("Action must be 'APPROVE' or 'REJECT'.");

        if (string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Approval remarks are mandatory.");

        return await repository.ApproveRenewalAsync(dto.RenewalId, action, dto.Remarks, userId, userName, token);
    }

    public async Task<long> InitiateClosureAsync(ContractClosureInitiateDto dto, long userId, string userName, CancellationToken token)
    {
        var existing = await repository.GetContractByIdAsync(dto.ContractId, token)
            ?? throw new KeyNotFoundException($"Contract with ID {dto.ContractId} was not found.");

        if (existing.ContractStatusId != 5 && existing.ContractStatusId != 8 && existing.ContractStatusId != 9)
            throw new InvalidOperationException($"Contracts in status '{existing.StatusName}' cannot be closed. Only Active, Expiring Soon, or Expired contracts can initiate closure.");

        if (string.IsNullOrWhiteSpace(dto.ReasonForClosure))
            throw new ArgumentException("Reason for closure is mandatory.");

        if (string.IsNullOrWhiteSpace(dto.ClosureRemarks))
            throw new ArgumentException("Closure remarks are mandatory.");

        return await repository.InitiateClosureAsync(dto, userId, userName, token);
    }

    public async Task<bool> VerifyClosureAsync(ContractClosureActionDto dto, long userId, string userName, CancellationToken token)
    {
        var action = dto.Action.ToUpperInvariant();
        if (action == "FORWARD") action = "VERIFY_FORWARD";
        if (action != "VERIFY_FORWARD" && action != "REJECT")
            throw new ArgumentException("Action must be 'VERIFY_FORWARD' or 'REJECT'.");

        if (string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Verification remarks are mandatory.");

        return await repository.VerifyClosureAsync(dto.ClosureId, action, dto.Remarks, userId, userName, token);
    }

    public async Task<bool> ApproveClosureAsync(ContractClosureActionDto dto, long userId, string userName, CancellationToken token)
    {
        var action = dto.Action.ToUpperInvariant();
        if (action != "APPROVE" && action != "REJECT")
            throw new ArgumentException("Action must be 'APPROVE' or 'REJECT'.");

        if (string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Approval remarks are mandatory.");

        return await repository.ApproveClosureAsync(dto.ClosureId, action, dto.Remarks, userId, userName, token);
    }

    public Task<ContractExpiryMonitoringResultDto> ProcessContractExpiryAsync(CancellationToken token) =>
        repository.ProcessContractExpiryAsync(token);

    public Task<IReadOnlyList<ContractHistoryItemDto>> GetContractHistoryAsync(long contractId, CancellationToken token) =>
        repository.GetContractHistoryAsync(contractId, token);

    public Task<ContractDashboardStatsDto> GetDashboardStatsAsync(long? departmentId, CancellationToken token) =>
        repository.GetDashboardStatsAsync(departmentId, token);

    public Task<IReadOnlyList<ContractListItemDto>> GetPendingVerificationsAsync(long? departmentId, CancellationToken token) =>
        repository.GetPendingVerificationsAsync(departmentId, token);

    public Task<IReadOnlyList<ContractListItemDto>> GetPendingApprovalsAsync(long? departmentId, CancellationToken token) =>
        repository.GetPendingApprovalsAsync(departmentId, token);

    public Task<IReadOnlyList<ContractRenewalItemDto>> GetPendingRenewalsAsync(long? departmentId, CancellationToken token) =>
        repository.GetPendingRenewalsAsync(departmentId, token);

    public Task<ContractRenewalItemDto?> GetRenewalDetailsByContractIdAsync(long contractId, CancellationToken token) =>
        repository.GetRenewalDetailsByContractIdAsync(contractId, token);

    public Task<IReadOnlyList<ContractClosureItemDto>> GetPendingClosuresAsync(long? departmentId, CancellationToken token) =>
        repository.GetPendingClosuresAsync(departmentId, token);

    public Task<IReadOnlyList<ContractListItemDto>> GetUpcomingExpiryAsync(int daysAhead, long? departmentId, CancellationToken token) =>
        repository.GetUpcomingExpiryAsync(daysAhead, departmentId, token);

    public Task<IReadOnlyList<ContractListItemDto>> GetExpiredContractsAsync(long? departmentId, CancellationToken token) =>
        repository.GetExpiredContractsAsync(departmentId, token);

    public Task<IReadOnlyList<ContractNotificationItemDto>> GetNotificationsAsync(long? departmentId, CancellationToken token) =>
        repository.GetNotificationsAsync(departmentId, token);

    public Task<IReadOnlyList<ContractReportItemDto>> GetReportsAsync(long? departmentId, int? statusId, CancellationToken token) =>
        repository.GetReportsAsync(departmentId, statusId, token);

    public async Task<ContractDocumentDto> UploadContractDocumentAsync(long contractId, string docType, IFormFile file, long userId, CancellationToken token)
    {
        if (file == null || file.Length == 0)
            throw new ArgumentException("No document file was uploaded.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".pdf")
            throw new ArgumentException("Only PDF format documents (.pdf) are permitted for contract upload.");

        if (file.Length > 15 * 1024 * 1024) // 15 MB
            throw new ArgumentException("Uploaded document exceeds the maximum allowable limit of 15 MB.");

        var uploadFolder = Path.Combine(environment.ContentRootPath, "Uploads", "Contracts", contractId.ToString());
        Directory.CreateDirectory(uploadFolder);

        var safeFileName = $"{docType}_{DateTime.UtcNow:yyyyMMddHHmmss}{ext}";
        var fullPath = Path.Combine(uploadFolder, safeFileName);

        await using (var stream = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(stream, token);
        }

        var relativePath = $"/uploads/contracts/{contractId}/{safeFileName}";
        var docId = await repository.SaveDocumentAsync(
            contractId, docType, file.FileName, relativePath, ext, file.Length, file.ContentType, userId, token);

        return new ContractDocumentDto
        {
            DocumentId = docId,
            ContractId = contractId,
            DocumentType = docType,
            FileName = file.FileName,
            FilePath = relativePath,
            FileExtension = ext,
            FileSizeBytes = file.Length,
            MimeType = file.ContentType,
            UploadedDate = DateTime.UtcNow
        };
    }

    public async Task<(byte[] Bytes, string MimeType, string FileName)> DownloadDocumentAsync(long documentId, CancellationToken token)
    {
        var doc = await repository.GetDocumentByIdAsync(documentId, token)
            ?? throw new KeyNotFoundException($"Document record {documentId} was not found.");

        var localPath = Path.Combine(environment.ContentRootPath, doc.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(localPath))
        {
            // Return sample PDF binary if physical file doesn't exist
            var dummyBytes = System.Text.Encoding.UTF8.GetBytes($"%PDF-1.4\n1 0 obj\n<< /Title ({doc.FileName}) >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF");
            return (dummyBytes, "application/pdf", doc.FileName);
        }

        var bytes = await File.ReadAllBytesAsync(localPath, token);
        return (bytes, string.IsNullOrWhiteSpace(doc.MimeType) ? "application/pdf" : doc.MimeType, doc.FileName);
    }

    public Task<IReadOnlyList<ContractTaggedEmployeeDto>> GetTaggedEmployeesAsync(long contractId, CancellationToken token) =>
        repository.GetTaggedEmployeesAsync(contractId, token);

    public Task<IReadOnlyList<AvailableEmployeeForContractDto>> GetAvailableEmployeesForContractAsync(long contractId, long departmentId, CancellationToken token) =>
        repository.GetAvailableEmployeesForContractAsync(contractId, departmentId, token);

    public Task<TagEmployeesResultDto> TagEmployeesToContractAsync(long contractId, TagEmployeesRequestDto dto, long userId, string userName, CancellationToken token) =>
        repository.TagEmployeesToContractAsync(contractId, dto, userId, userName, token);

    public Task<bool> UntagEmployeeFromContractAsync(long contractId, long employeeId, string? reason, long userId, string userName, CancellationToken token) =>
        repository.UntagEmployeeFromContractAsync(contractId, employeeId, reason, userId, userName, token);
}
