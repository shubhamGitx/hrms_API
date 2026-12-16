using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using hrmsAPI.DAL.Payroll;
using hrmsAPI.MODEL.Payroll;

namespace HRMSAPI.BAL.Payroll
{
    public class CheckerPayrollBAL
    {
        private readonly CheckerPayrollDAL _dal;

        public CheckerPayrollBAL(CheckerPayrollDAL dal)
        {
            _dal = dal;
        }

        public Task<CheckerDashboardModel> GetDashboardAsync(long officeId, int payYear, int payMonth)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetDashboardAsync(officeId, payYear, payMonth);
        }

        public Task<List<MakerBatchSummaryModel>> GetBatchesAsync(long officeId, int? payYear, int? payMonth, string? status)
        {
            string? normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();
            return _dal.GetBatchesAsync(officeId, payYear, payMonth, normalizedStatus);
        }

        public Task<CheckerBatchDetailModel?> GetBatchDetailAsync(long officeId, long batchId, string checkerUserId)
        {
            if (batchId <= 0)
                throw new ArgumentException("Invalid batch ID.");

            return _dal.GetBatchDetailAsync(officeId, batchId, checkerUserId);
        }

        public Task<List<CheckerVarianceRowModel>> GetVarianceRowsAsync(long officeId, int payYear, int payMonth, long? batchId)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetVarianceRowsAsync(officeId, payYear, payMonth, batchId);
        }

        public Task<List<CheckerAuditLedgerRowModel>> GetAuditLogsAsync(long officeId, int? payYear, int? payMonth) =>
            _dal.GetAuditLogsAsync(officeId, payYear, payMonth);

        public async Task<MakerMutationResponse> VerifyBatchAsync(long officeId, long batchId, string actionBy, string? remarks)
        {
            if (batchId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid batch ID." };

            var (ok, message) = await _dal.VerifyBatchAsync(officeId, batchId, actionBy, remarks);
            return new MakerMutationResponse { Success = ok, Message = message, Id = ok ? batchId : null };
        }

        public async Task<MakerMutationResponse> ReturnBatchAsync(long officeId, long batchId, string actionBy, string? remarks)
        {
            if (batchId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid batch ID." };

            if (string.IsNullOrWhiteSpace(remarks) || remarks.Trim().Length < 5)
                return new MakerMutationResponse { Success = false, Message = "Please enter clear return remarks (at least 5 characters) before returning to Maker." };

            var (ok, message) = await _dal.ReturnBatchAsync(officeId, batchId, actionBy, remarks);
            return new MakerMutationResponse { Success = ok, Message = message, Id = ok ? batchId : null };
        }

        private static void ValidatePeriod(int payYear, int payMonth)
        {
            if (payYear < 2020 || payYear > 2100)
                throw new ArgumentException("Pay year must be between 2020 and 2100.");
            if (payMonth < 1 || payMonth > 12)
                throw new ArgumentException("Pay month must be between 1 and 12.");
        }
    }
}
