using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using hrmsAPI.DAL.Payroll;
using hrmsAPI.MODEL.Payroll;

namespace HRMSAPI.BAL.Payroll
{
    public class DdoPayrollBAL
    {
        private readonly DdoPayrollDAL _dal;

        public DdoPayrollBAL(DdoPayrollDAL dal)
        {
            _dal = dal;
        }

        public Task<DdoDashboardModel> GetDashboardAsync(long officeId, int payYear, int payMonth)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetDashboardAsync(officeId, payYear, payMonth);
        }

        public Task<List<MakerAttendanceRowModel>> GetAttendanceAsync(long officeId, int payYear, int payMonth)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetAttendanceAsync(officeId, payYear, payMonth);
        }

        public async Task<MakerMutationResponse> InitializeAttendanceAsync(long officeId, InitializeDdoAttendanceRequest req)
        {
            ValidatePeriod(req.PayYear, req.PayMonth);
            int inserted = await _dal.InitializeAttendanceAsync(officeId, req.PayYear, req.PayMonth);
            return new MakerMutationResponse
            {
                Success = true,
                Message = inserted > 0
                    ? $"Initialized attendance sheet for {inserted} employee(s)."
                    : "Attendance sheet already initialized for all office employees."
            };
        }

        public async Task<MakerMutationResponse> UpdateAttendanceLopAsync(
            long officeId, long attendanceId, UpdateDdoAttendanceLopRequest req)
        {
            if (attendanceId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid attendance ID." };
            if (req.LopDays < 0 || req.PrevMonthLopDays < 0)
                return new MakerMutationResponse { Success = false, Message = "LOP days cannot be negative." };

            bool ok = await _dal.UpdateAttendanceLopAsync(officeId, attendanceId, req.LopDays, req.PrevMonthLopDays);
            return ok
                ? new MakerMutationResponse { Success = true, Message = "LOP days updated.", Id = attendanceId }
                : new MakerMutationResponse { Success = false, Message = "Only DRAFT attendance sheets can be edited (check LOP <= total days)." };
        }

        public async Task<MakerMutationResponse> LockAttendanceAsync(
            long officeId, InitializeDdoAttendanceRequest req, string lockedBy)
        {
            ValidatePeriod(req.PayYear, req.PayMonth);
            int count = await _dal.LockAttendanceAsync(officeId, req.PayYear, req.PayMonth, lockedBy);
            return count > 0
                ? new MakerMutationResponse { Success = true, Message = $"Locked {count} attendance row(s) for Maker bill generation." }
                : new MakerMutationResponse { Success = false, Message = "No DRAFT attendance rows found to lock." };
        }

        public Task<List<DdoHoldEmployeeOptionModel>> GetHoldEmployeeOptionsAsync(long officeId) =>
            _dal.GetHoldEmployeeOptionsAsync(officeId);

        public Task<List<DdoSalaryHoldRowModel>> GetSalaryHoldsAsync(long officeId, string? status)
        {
            string? normalized = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();
            return _dal.GetSalaryHoldsAsync(officeId, normalized);
        }

        public async Task<MakerMutationResponse> CreateSalaryHoldAsync(
            long officeId, CreateDdoSalaryHoldRequest req, string createdBy)
        {
            if (req == null)
                return new MakerMutationResponse { Success = false, Message = "Hold details are required." };

            ValidatePeriod(req.FromYear, req.FromMonth);
            var holdType = (req.HoldType ?? "STOP_PROCESS").Trim().ToUpperInvariant();
            if (holdType is not ("STOP_PROCESS" or "PAYMENT_HOLD"))
                return new MakerMutationResponse { Success = false, Message = "HoldType must be STOP_PROCESS or PAYMENT_HOLD." };

            if (req.ToYear.HasValue && req.ToMonth.HasValue)
            {
                ValidatePeriod(req.ToYear.Value, req.ToMonth.Value);
                if (req.ToYear.Value * 100 + req.ToMonth.Value < req.FromYear * 100 + req.FromMonth)
                    return new MakerMutationResponse { Success = false, Message = "Effective To period cannot be earlier than Effective From." };
            }

            if (string.IsNullOrWhiteSpace(req.OrderNo))
                return new MakerMutationResponse { Success = false, Message = "Office Order number is required to stop/withhold salary." };

            long holdId = await _dal.CreateSalaryHoldAsync(officeId, req, createdBy);
            return new MakerMutationResponse
            {
                Success = true,
                Message = holdType == "STOP_PROCESS"
                    ? $"Salary processing stopped under Order {req.OrderNo}."
                    : $"Payment hold placed under Order {req.OrderNo}.",
                Id = holdId
            };
        }

        public async Task<MakerMutationResponse> ReleaseSalaryHoldAsync(
            long officeId, long holdId, ReleaseDdoSalaryHoldRequest req, string releasedBy)
        {
            if (holdId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid hold ID." };
            if (req == null || string.IsNullOrWhiteSpace(req.ReleaseOrderNo))
                return new MakerMutationResponse { Success = false, Message = "Release Order number is required." };

            bool ok = await _dal.ReleaseSalaryHoldAsync(officeId, holdId, req, releasedBy);
            return ok
                ? new MakerMutationResponse { Success = true, Message = $"Salary hold released under Order {req.ReleaseOrderNo}. Employee is now eligible for Regular/Supplementary billing.", Id = holdId }
                : new MakerMutationResponse { Success = false, Message = "Active salary hold not found." };
        }

        public Task<List<MakerBatchSummaryModel>> GetBatchesAsync(long officeId, int? payYear, int? payMonth, string? status)
        {
            string? normalized = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();
            return _dal.GetBatchesAsync(officeId, payYear, payMonth, normalized);
        }

        public Task<DdoBatchDetailModel?> GetBatchDetailAsync(long officeId, long batchId, string ddoUserId)
        {
            if (batchId <= 0)
                throw new ArgumentException("Invalid batch ID.");
            return _dal.GetBatchDetailAsync(officeId, batchId, ddoUserId);
        }

        public Task<DdoApproveOtpResponse> RequestApprovalOtpAsync(long officeId, long batchId, string ddoUserId)
        {
            if (batchId <= 0)
                return Task.FromResult(new DdoApproveOtpResponse { Success = false, Message = "Invalid batch ID." });
            return _dal.RequestApprovalOtpAsync(officeId, batchId, ddoUserId);
        }

        public async Task<MakerMutationResponse> ApproveBatchWithOtpAsync(
            long officeId, long batchId, string ddoUserId, DdoApproveBatchRequest req)
        {
            if (batchId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid batch ID." };
            if (req == null || string.IsNullOrWhiteSpace(req.Otp))
                return new MakerMutationResponse { Success = false, Message = "6-digit approval OTP is required." };

            var (ok, message) = await _dal.ApproveBatchWithOtpAsync(officeId, batchId, ddoUserId, req.Otp, req.Remarks);
            return new MakerMutationResponse { Success = ok, Message = message, Id = ok ? batchId : null };
        }

        public Task<List<DdoBankAdviceRowModel>> GetBankAdviceAsync(long officeId, long batchId)
        {
            if (batchId <= 0)
                throw new ArgumentException("Invalid batch ID.");
            return _dal.GetBankAdviceAsync(officeId, batchId);
        }

        public async Task<MakerMutationResponse> ReconcileSlipPaymentAsync(
            long officeId, long slipId, DdoReconcileSlipRequest req, string ddoUserId)
        {
            if (slipId <= 0)
                return new MakerMutationResponse { Success = false, Message = "Invalid slip ID." };
            if (req == null)
                return new MakerMutationResponse { Success = false, Message = "Reconciliation payload is required." };

            var status = (req.PaymentStatus ?? "").Trim().ToUpperInvariant();
            if (status is not ("PAID" or "FAILED"))
                return new MakerMutationResponse { Success = false, Message = "PaymentStatus must be PAID or FAILED." };
            if (status == "PAID" && string.IsNullOrWhiteSpace(req.UtrNo))
                return new MakerMutationResponse { Success = false, Message = "UTR number is required when marking payment PAID." };

            var (ok, message) = await _dal.ReconcileSlipPaymentAsync(officeId, slipId, req, ddoUserId);
            return new MakerMutationResponse { Success = ok, Message = message, Id = ok ? slipId : null };
        }

        public Task<List<DdoStatutoryScheduleRowModel>> GetStatutorySchedulesAsync(long officeId, int payYear, int payMonth)
        {
            ValidatePeriod(payYear, payMonth);
            return _dal.GetStatutorySchedulesAsync(officeId, payYear, payMonth);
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
