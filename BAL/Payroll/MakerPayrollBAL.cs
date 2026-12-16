using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using hrmsAPI.DAL.Payroll;
using hrmsAPI.MODEL.Payroll;

namespace HRMSAPI.BAL.Payroll
{
    public class MakerPayrollBAL
    {
        private readonly MakerPayrollDAL _dal;

        public MakerPayrollBAL(MakerPayrollDAL dal)
        {
            _dal = dal;
        }

        public Task<MakerDashboardModel> GetDashboardAsync(long officeId, int payYear, int payMonth)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetDashboardAsync(officeId, payYear, payMonth);
        }

        public Task<List<MakerAttendanceRowModel>> GetAttendanceAsync(long officeId, int payYear, int payMonth)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetAttendanceAsync(officeId, payYear, payMonth);
        }

        public Task<List<MakerAdjustmentComponentModel>> GetAdjustmentComponentsAsync() =>
            _dal.GetAdjustmentComponentsAsync();

        public Task<List<MakerAdjustmentRowModel>> GetAdjustmentsAsync(long officeId, int payYear, int payMonth)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetAdjustmentsAsync(officeId, payYear, payMonth);
        }

        public async Task<MakerMutationResponse> CreateAdjustmentAsync(long officeId, CreateMakerAdjustmentModel model, string createdBy)
        {
            if (model == null)
                return new MakerMutationResponse { Success = false, Message = "Adjustment payload is required." };

            ValidatePeriod(model.PayYear, model.PayMonth);
            if (model.EmployeeId <= 0 || model.ComponentId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Employee and pay component are required." };
            if (model.Amount <= 0)
                return new MakerMutationResponse { Success = false, Message = "Adjustment amount must be greater than zero." };
            if (string.IsNullOrWhiteSpace(model.OrderNo))
                return new MakerMutationResponse { Success = false, Message = "Sanction order number is required." };

            long id = await _dal.CreateAdjustmentAsync(officeId, model, createdBy);
            return new MakerMutationResponse
            {
                Success = true,
                Message = "Monthly adjustment saved successfully.",
                Id = id
            };
        }

        public async Task<MakerMutationResponse> DeleteAdjustmentAsync(long officeId, long adjustmentId)
        {
            if (adjustmentId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid adjustment ID." };

            int rows = await _dal.DeleteAdjustmentAsync(officeId, adjustmentId);
            if (rows == 0)
                return new MakerMutationResponse { Success = false, Message = "Adjustment not found or already linked to a bill." };

            return new MakerMutationResponse { Success = true, Message = "Monthly adjustment removed." };
        }

        public Task<List<MakerBatchSummaryModel>> GetBatchesAsync(long officeId, int? payYear, int? payMonth, string? status)
        {
            string? normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();
            return _dal.GetBatchesAsync(officeId, payYear, payMonth, normalizedStatus);
        }

        public async Task<MakerBatchDetailModel?> GetBatchDetailAsync(long officeId, long batchId)
        {
            if (batchId <= 0)
                throw new ArgumentException("Invalid batch ID.");

            return await _dal.GetBatchDetailAsync(officeId, batchId);
        }

        public async Task<MakerMutationResponse> GenerateDraftBillAsync(long officeId, GenerateMakerBatchRequest request, string createdBy)
        {
            if (request == null)
                return new MakerMutationResponse { Success = false, Message = "Bill request is required." };

            ValidatePeriod(request.PayYear, request.PayMonth);
            var billType = (request.BillType ?? "REGULAR").Trim().ToUpperInvariant();
            if (billType is not ("REGULAR" or "SUPPLEMENTARY" or "ARREAR"))
                return new MakerMutationResponse { Success = false, Message = "Bill type must be REGULAR, SUPPLEMENTARY, or ARREAR." };

            var (batchId, billNo, staffCount) = await _dal.GenerateDraftBillAsync(officeId, request.PayYear, request.PayMonth, billType, createdBy);
            return new MakerMutationResponse
            {
                Success = true,
                Message = $"Draft bill {billNo} generated for {staffCount} staff.",
                Id = batchId
            };
        }

        public async Task<MakerMutationResponse> RecalculateBatchAsync(long officeId, long batchId, string actionBy)
        {
            if (batchId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid batch ID." };

            bool ok = await _dal.RecalculateBatchAsync(officeId, batchId, actionBy);
            return ok
                ? new MakerMutationResponse { Success = true, Message = "Draft bill recalculated from latest locked salary and adjustments.", Id = batchId }
                : new MakerMutationResponse { Success = false, Message = "Only DRAFT or RETURNED bills can be recalculated." };
        }

        public async Task<MakerMutationResponse> SubmitBatchToCheckerAsync(long officeId, long batchId, string actionBy, string? remarks)
        {
            if (batchId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid batch ID." };

            bool ok = await _dal.SubmitBatchToCheckerAsync(officeId, batchId, actionBy, remarks);
            return ok
                ? new MakerMutationResponse { Success = true, Message = "Bill submitted to Checker for verification.", Id = batchId }
                : new MakerMutationResponse { Success = false, Message = "Only DRAFT or RETURNED bills can be submitted." };
        }

        public async Task<MakerMutationResponse> DeleteDraftBatchAsync(long officeId, long batchId)
        {
            if (batchId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid batch ID." };

            bool ok = await _dal.DeleteDraftBatchAsync(officeId, batchId);
            return ok
                ? new MakerMutationResponse { Success = true, Message = "Draft bill deleted and adjustments released.", Id = batchId }
                : new MakerMutationResponse { Success = false, Message = "Only DRAFT bills can be deleted." };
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
