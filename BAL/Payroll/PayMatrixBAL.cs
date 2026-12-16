using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using hrmsAPI.DAL.Payroll;
using hrmsAPI.MODEL.Payroll;

namespace HRMSAPI.BAL.Payroll
{
    public class PayMatrixBAL
    {
        private readonly PayMatrixDAL _dal;

        public PayMatrixBAL(PayMatrixDAL dal)
        {
            _dal = dal;
        }

        public async Task<PayMatrixListResponse> GetPayMatrixList(PayMatrixFilterModel model)
        {
            if (model == null)
                throw new ArgumentException("Invalid request.");

            if (model.PageNumber <= 0)
                model.PageNumber = 1;

            if (model.PageSize <= 0)
                model.PageSize = 50;

            if (model.PageSize > 200)
                model.PageSize = 200;

            model.Search = string.IsNullOrWhiteSpace(model.Search) ? null : model.Search.Trim();
            model.LevelCode = string.IsNullOrWhiteSpace(model.LevelCode) ? null : model.LevelCode.Trim().ToUpperInvariant();
            model.EffectiveScope = string.IsNullOrWhiteSpace(model.EffectiveScope)
                ? "ALL"
                : model.EffectiveScope.Trim().ToUpperInvariant();

            if (model.EffectiveScope is not ("ALL" or "CURRENT" or "CLOSED" or "UPCOMING"))
                throw new ArgumentException("Invalid effective scope filter.");

            return await _dal.GetPayMatrixList(model);
        }

        public async Task<GetPayMatrixModel?> GetPayMatrixById(long payMatrixId)
        {
            if (payMatrixId <= 0)
                throw new ArgumentException("Invalid pay matrix ID.");

            return await _dal.GetPayMatrixById(payMatrixId);
        }

        public async Task<PayMatrixSummaryModel> GetPayMatrixSummary() =>
            await _dal.GetPayMatrixSummary();

        public async Task<PayMatrixResponseModel> RevisePayMatrix(PostPayMatrixModel model)
        {
            if (model == null)
                return new PayMatrixResponseModel { Success = false, Message = "Request payload is required." };

            if (string.IsNullOrWhiteSpace(model.LevelCode))
                return new PayMatrixResponseModel { Success = false, Message = "Pay level code is required." };

            if (model.CellNo <= 0)
                return new PayMatrixResponseModel { Success = false, Message = "Cell number must be greater than zero." };

            if (model.SanctionedAmount <= 0)
                return new PayMatrixResponseModel { Success = false, Message = "Sanctioned amount must be greater than zero." };

            if (string.IsNullOrWhiteSpace(model.OrderNo))
                return new PayMatrixResponseModel { Success = false, Message = "Sanction order number is required." };

            model.LevelCode = model.LevelCode.Trim().ToUpperInvariant();
            model.OrderNo = model.OrderNo.Trim();
            model.SanctionedAmount = Math.Round(model.SanctionedAmount, 2, MidpointRounding.AwayFromZero);

            long payMatrixId = await _dal.RevisePayMatrix(model);
            return new PayMatrixResponseModel
            {
                Success = true,
                Message = $"Pay matrix cell {model.LevelCode}-C{model.CellNo} saved successfully.",
                PayMatrixId = payMatrixId
            };
        }

        public async Task<PayMatrixResponseModel> UpdatePayMatrix(long payMatrixId, UpdatePayMatrixModel model)
        {
            if (payMatrixId <= 0)
                return new PayMatrixResponseModel { Success = false, Message = "Invalid pay matrix ID." };

            if (model == null)
                return new PayMatrixResponseModel { Success = false, Message = "Request payload is required." };

            if (model.SanctionedAmount <= 0)
                return new PayMatrixResponseModel { Success = false, Message = "Sanctioned amount must be greater than zero." };

            if (model.EffectiveTo.HasValue && model.EffectiveTo.Value.Date < model.EffectiveFrom.Date)
                return new PayMatrixResponseModel { Success = false, Message = "Effective to date cannot be earlier than effective from date." };

            if (string.IsNullOrWhiteSpace(model.OrderNo))
                return new PayMatrixResponseModel { Success = false, Message = "Sanction order number is required." };

            var existing = await _dal.GetPayMatrixById(payMatrixId);
            if (existing == null)
                return new PayMatrixResponseModel { Success = false, Message = "Pay matrix entry not found." };

            model.OrderNo = model.OrderNo.Trim();
            model.SanctionedAmount = Math.Round(model.SanctionedAmount, 2, MidpointRounding.AwayFromZero);

            await _dal.UpdatePayMatrix(payMatrixId, model);
            return new PayMatrixResponseModel
            {
                Success = true,
                Message = $"Pay matrix cell {existing.LevelCode}-C{existing.CellNo} updated successfully.",
                PayMatrixId = payMatrixId
            };
        }

        public async Task<PayMatrixResponseModel> ChangePayMatrixStatus(long payMatrixId, bool isActive)
        {
            if (payMatrixId <= 0)
                return new PayMatrixResponseModel { Success = false, Message = "Invalid pay matrix ID." };

            int rows = await _dal.ChangePayMatrixStatus(payMatrixId, isActive);
            if (rows == 0)
                return new PayMatrixResponseModel { Success = false, Message = "Pay matrix entry not found." };

            return new PayMatrixResponseModel
            {
                Success = true,
                Message = isActive ? "Pay matrix cell activated successfully." : "Pay matrix cell deactivated successfully.",
                PayMatrixId = payMatrixId
            };
        }

        public async Task<List<PayLevelLookupModel>> GetPayLevelLookup() =>
            await _dal.GetPayLevelLookup();

        public async Task<NextPayMatrixCellModel> GetNextCellNo(string levelCode)
        {
            if (string.IsNullOrWhiteSpace(levelCode))
                throw new ArgumentException("Pay level code is required.");

            var normalized = levelCode.Trim().ToUpperInvariant();
            var nextCell = await _dal.GetNextCellNo(normalized);
            return new NextPayMatrixCellModel
            {
                LevelCode = normalized,
                NextCellNo = nextCell
            };
        }
    }
}
