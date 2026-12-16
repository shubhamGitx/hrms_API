using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Dapper;
using hrmsAPI.MODEL.Payroll;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace hrmsAPI.DAL.Payroll
{
    public class PayMatrixDAL
    {
        private readonly string _connectionString;

        public PayMatrixDAL(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("HrmsDatabase")
                ?? throw new InvalidOperationException("Connection string 'HrmsDatabase' is not configured.");
        }

        public async Task<PayMatrixListResponse> GetPayMatrixList(PayMatrixFilterModel model)
        {
            var response = new PayMatrixListResponse
            {
                PageNumber = model.PageNumber,
                PageSize = model.PageSize
            };

            var parameters = new
            {
                p_search = model.Search,
                p_level_code = model.LevelCode,
                p_is_active = model.IsActive,
                p_effective_scope = model.EffectiveScope ?? "ALL",
                p_page_size = model.PageSize,
                p_offset = (model.PageNumber - 1) * model.PageSize
            };

            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();

            response.TotalRecords = await con.QueryFirstAsync<int>(
                @"SELECT payroll.fn_count_pay_matrix(
                    @p_search,
                    @p_level_code,
                    @p_is_active,
                    @p_effective_scope
                );",
                parameters);

            response.Data = (await con.QueryAsync<GetPayMatrixModel>(
                @"SELECT * FROM payroll.fn_get_pay_matrix(
                    @p_search,
                    @p_level_code,
                    @p_is_active,
                    @p_effective_scope,
                    @p_page_size,
                    @p_offset
                );",
                parameters)).AsList();

            return response;
        }

        public async Task<GetPayMatrixModel?> GetPayMatrixById(long payMatrixId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            return await con.QueryFirstOrDefaultAsync<GetPayMatrixModel>(
                @"SELECT * FROM payroll.fn_get_pay_matrix_by_id(@p_pay_matrix_id);",
                new { p_pay_matrix_id = payMatrixId });
        }

        public async Task<PayMatrixSummaryModel> GetPayMatrixSummary()
        {
            using var con = new NpgsqlConnection(_connectionString);
            return await con.QueryFirstAsync<PayMatrixSummaryModel>(
                @"SELECT * FROM payroll.fn_get_pay_matrix_summary();");
        }

        public async Task<long> RevisePayMatrix(PostPayMatrixModel model)
        {
            using var con = new NpgsqlConnection(_connectionString);
            var parameters = new DynamicParameters();
            parameters.Add("p_level_code", model.LevelCode, DbType.String);
            parameters.Add("p_cell_no", model.CellNo, DbType.Int32);
            parameters.Add("p_sanctioned_amount", model.SanctionedAmount, DbType.Decimal);
            parameters.Add("p_effective_from", model.EffectiveFrom.Date, DbType.Date);
            parameters.Add("p_order_no", model.OrderNo, DbType.String);
            parameters.Add("p_is_active", model.IsActive, DbType.Boolean);

            return await con.QueryFirstAsync<long>(
                @"SELECT payroll.fn_revise_pay_matrix(
                    @p_level_code,
                    @p_cell_no,
                    @p_sanctioned_amount,
                    @p_effective_from,
                    @p_order_no,
                    @p_is_active
                );",
                parameters);
        }

        public async Task<int> UpdatePayMatrix(long payMatrixId, UpdatePayMatrixModel model)
        {
            using var con = new NpgsqlConnection(_connectionString);
            var parameters = new DynamicParameters();
            parameters.Add("p_pay_matrix_id", payMatrixId, DbType.Int64);
            parameters.Add("p_sanctioned_amount", model.SanctionedAmount, DbType.Decimal);
            parameters.Add("p_effective_from", model.EffectiveFrom.Date, DbType.Date);
            parameters.Add("p_effective_to", model.EffectiveTo.HasValue ? model.EffectiveTo.Value.Date : null, DbType.Date);
            parameters.Add("p_order_no", model.OrderNo, DbType.String);
            parameters.Add("p_is_active", model.IsActive, DbType.Boolean);

            return await con.QueryFirstAsync<int>(
                @"SELECT payroll.fn_update_pay_matrix(
                    @p_pay_matrix_id,
                    @p_sanctioned_amount,
                    @p_effective_from,
                    @p_effective_to,
                    @p_order_no,
                    @p_is_active
                );",
                parameters);
        }

        public async Task<int> ChangePayMatrixStatus(long payMatrixId, bool isActive)
        {
            using var con = new NpgsqlConnection(_connectionString);
            return await con.QueryFirstAsync<int>(
                @"SELECT payroll.fn_change_pay_matrix_status(@p_pay_matrix_id, @p_is_active);",
                new { p_pay_matrix_id = payMatrixId, p_is_active = isActive });
        }

        public async Task<List<PayLevelLookupModel>> GetPayLevelLookup()
        {
            using var con = new NpgsqlConnection(_connectionString);
            return (await con.QueryAsync<PayLevelLookupModel>(
                @"SELECT * FROM payroll.fn_get_pay_level_lookup();")).AsList();
        }

        public async Task<int> GetNextCellNo(string levelCode)
        {
            using var con = new NpgsqlConnection(_connectionString);
            return await con.QueryFirstAsync<int>(
                @"SELECT payroll.fn_get_next_pay_matrix_cell(@p_level_code);",
                new { p_level_code = levelCode });
        }
    }
}
