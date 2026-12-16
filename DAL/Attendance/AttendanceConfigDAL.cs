using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Dapper;
using hrmsAPI.MODEL.Attendance;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace hrmsAPI.DAL.Attendance
{
    public class AttendanceConfigDAL
    {
        private readonly string _connectionString;

        public AttendanceConfigDAL(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("HrmsDatabase")
                ?? throw new InvalidOperationException("Connection string 'HrmsDatabase' is not configured.");
        }

        public async Task<AttendanceConfigOverviewModel> GetOverviewAsync(long? scopedOfficeId)
        {
            using var con = new NpgsqlConnection(_connectionString);
            const string officeSql = """
                SELECT
                    COALESCE(cfg.config_id, 0) AS "ConfigId",
                    om.office_id AS "OfficeId",
                    om.office_name AS "OfficeName",
                    COALESCE(cfg.ddo_code, 'PATDDO00' || om.office_id::text) AS "DdoCode",
                    COALESCE(cfg.attendance_cycle_type, 'CUTOFF_CYCLE') AS "AttendanceCycleType",
                    COALESCE(cfg.attendance_cutoff_day, 20) AS "AttendanceCutoffDay",
                    COALESCE(cfg.payroll_run_day, 25) AS "PayrollRunDay",
                    COALESCE(cfg.grace_cutoff_days, 0) AS "GraceCutoffDays",
                    COALESCE(cfg.auto_fill_zero_lop, TRUE) AS "AutoFillZeroLop",
                    cfg.remarks AS "Remarks",
                    COALESCE(cfg.is_active, TRUE) AS "IsActive",
                    COALESCE(cfg.updated_by, 'SYSTEM') AS "UpdatedBy",
                    COALESCE(cfg.updated_at, CURRENT_TIMESTAMP) AS "UpdatedAt",
                    COALESCE(da.draft_att_cnt, 0) AS "DraftAttendanceCount",
                    COALESCE(db.draft_batch_cnt, 0) AS "DraftPayrollBatchCount"
                FROM master.office_master om
                LEFT JOIN attendance.office_attendance_config cfg
                    ON cfg.office_id = om.office_id
                LEFT JOIN LATERAL (
                    SELECT COUNT(*)::int AS draft_att_cnt
                    FROM payroll.t_monthly_attendance ma
                    WHERE ma.office_id = om.office_id AND ma.status = 'DRAFT'
                ) da ON TRUE
                LEFT JOIN LATERAL (
                    SELECT COUNT(*)::int AS draft_batch_cnt
                    FROM payroll.t_payroll_batches pb
                    WHERE pb.office_id = om.office_id AND pb.status = 'DRAFT'
                ) db ON TRUE
                WHERE om.lang_code = 1
                  AND (@scopedOfficeId IS NULL OR om.office_id = @scopedOfficeId)
                ORDER BY om.office_id;
                """;

            var offices = (await con.QueryAsync<OfficeAttendanceConfigModel>(officeSql, new { scopedOfficeId })).AsList();
            var refNow = DateTime.Now;
            foreach (var o in offices)
            {
                o.CanSwitchCycleMode = o.DraftAttendanceCount == 0 && o.DraftPayrollBatchCount == 0;
                if (!o.CanSwitchCycleMode)
                {
                    o.ModeSwitchBlockReason =
                        $"Mode switching blocked: {o.DraftAttendanceCount} DRAFT attendance row(s) and {o.DraftPayrollBatchCount} DRAFT payroll batch(es) exist.";
                }
                o.PreviewWindowLabel = BuildPreviewWindow(refNow.Year, refNow.Month, o.AttendanceCycleType, o.AttendanceCutoffDay);
            }

            const string logsSql = """
                SELECT
                    l.log_id AS "LogId",
                    l.office_id AS "OfficeId",
                    COALESCE(om.office_name, 'Office #' || l.office_id::text) AS "OfficeName",
                    l.old_cycle_type AS "OldCycleType",
                    l.new_cycle_type AS "NewCycleType",
                    l.old_cutoff_day AS "OldCutoffDay",
                    l.new_cutoff_day AS "NewCutoffDay",
                    l.payroll_run_day AS "PayrollRunDay",
                    l.change_reason AS "ChangeReason",
                    l.changed_by AS "ChangedBy",
                    l.changed_at AS "ChangedAt"
                FROM attendance.office_attendance_config_logs l
                LEFT JOIN master.office_master om
                    ON om.office_id = l.office_id AND om.lang_code = 1
                WHERE (@scopedOfficeId IS NULL OR l.office_id = @scopedOfficeId)
                ORDER BY l.changed_at DESC, l.log_id DESC
                LIMIT 30;
                """;

            var logs = (await con.QueryAsync<AttendanceConfigAuditLogModel>(logsSql, new { scopedOfficeId })).AsList();

            return new AttendanceConfigOverviewModel
            {
                Offices = offices,
                AuditLogs = logs
            };
        }

        public async Task<(bool Ok, string Message)> SaveConfigAsync(
            SaveOfficeAttendanceConfigRequest req, string changedBy)
        {
            string newCycle = req.AttendanceCycleType.Trim().ToUpperInvariant();
            using var con = new NpgsqlConnection(_connectionString);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            var existing = await con.QueryFirstOrDefaultAsync<(string? CycleType, int? CutoffDay)?>(
                """
                SELECT attendance_cycle_type AS "CycleType", attendance_cutoff_day AS "CutoffDay"
                FROM attendance.office_attendance_config
                WHERE office_id = @officeId
                FOR UPDATE;
                """,
                new { officeId = req.OfficeId }, tx);

            bool modeOrCutoffChanged = existing == null
                || !string.Equals(existing.Value.CycleType, newCycle, StringComparison.OrdinalIgnoreCase)
                || (newCycle == "CUTOFF_CYCLE" && existing.Value.CutoffDay != req.AttendanceCutoffDay);

            if (existing != null && !string.Equals(existing.Value.CycleType, newCycle, StringComparison.OrdinalIgnoreCase))
            {
                int draftAtt = await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*)::int FROM payroll.t_monthly_attendance WHERE office_id = @officeId AND status = 'DRAFT';",
                    new { officeId = req.OfficeId }, tx);
                int draftBatch = await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*)::int FROM payroll.t_payroll_batches WHERE office_id = @officeId AND status = 'DRAFT';",
                    new { officeId = req.OfficeId }, tx);

                if (draftAtt > 0 || draftBatch > 0)
                {
                    await tx.RollbackAsync();
                    return (false,
                        $"Cannot switch Attendance Cycle Mode while {draftAtt} DRAFT attendance row(s) or {draftBatch} DRAFT payroll batch(es) exist for this office. Lock/clear drafts first.");
                }
            }

            await con.ExecuteAsync(
                """
                INSERT INTO attendance.office_attendance_config (
                    office_id, ddo_code, attendance_cycle_type, attendance_cutoff_day,
                    payroll_run_day, grace_cutoff_days, auto_fill_zero_lop, remarks,
                    is_active, updated_by, updated_at
                )
                VALUES (
                    @officeId, @ddoCode, @cycleType, @cutoffDay,
                    @runDay, @graceDays, @autoFillZeroLop, @remarks,
                    TRUE, @changedBy, CURRENT_TIMESTAMP
                )
                ON CONFLICT (office_id) DO UPDATE
                SET ddo_code              = EXCLUDED.ddo_code,
                    attendance_cycle_type = EXCLUDED.attendance_cycle_type,
                    attendance_cutoff_day = EXCLUDED.attendance_cutoff_day,
                    payroll_run_day       = EXCLUDED.payroll_run_day,
                    grace_cutoff_days     = EXCLUDED.grace_cutoff_days,
                    auto_fill_zero_lop    = EXCLUDED.auto_fill_zero_lop,
                    remarks               = EXCLUDED.remarks,
                    is_active             = TRUE,
                    updated_by            = EXCLUDED.updated_by,
                    updated_at            = CURRENT_TIMESTAMP;
                """,
                new
                {
                    officeId = req.OfficeId,
                    ddoCode = req.DdoCode.Trim().ToUpperInvariant(),
                    cycleType = newCycle,
                    cutoffDay = req.AttendanceCutoffDay,
                    runDay = req.PayrollRunDay,
                    graceDays = req.GraceCutoffDays,
                    autoFillZeroLop = req.AutoFillZeroLop,
                    remarks = string.IsNullOrWhiteSpace(req.Remarks) ? null : req.Remarks.Trim(),
                    changedBy
                }, tx);

            // Synchronize payroll.m_office_payroll_config so payroll execution tables stay aligned
            await con.ExecuteAsync(
                """
                INSERT INTO payroll.m_office_payroll_config (
                    office_id, ddo_code, attendance_cycle_type, attendance_cutoff_day, payroll_run_day, is_active
                )
                VALUES (@officeId, @ddoCode, @cycleType, @cutoffDay, @runDay, TRUE)
                ON CONFLICT (office_id) DO UPDATE
                SET ddo_code              = EXCLUDED.ddo_code,
                    attendance_cycle_type = EXCLUDED.attendance_cycle_type,
                    attendance_cutoff_day = EXCLUDED.attendance_cutoff_day,
                    payroll_run_day       = EXCLUDED.payroll_run_day,
                    is_active             = TRUE;
                """,
                new
                {
                    officeId = req.OfficeId,
                    ddoCode = req.DdoCode.Trim().ToUpperInvariant(),
                    cycleType = newCycle,
                    cutoffDay = req.AttendanceCutoffDay,
                    runDay = req.PayrollRunDay
                }, tx);

            if (modeOrCutoffChanged || !string.IsNullOrWhiteSpace(req.Remarks))
            {
                await con.ExecuteAsync(
                    """
                    INSERT INTO attendance.office_attendance_config_logs (
                        office_id, old_cycle_type, new_cycle_type, old_cutoff_day,
                        new_cutoff_day, payroll_run_day, change_reason, changed_by
                    )
                    VALUES (
                        @officeId, @oldCycle, @newCycle, @oldCutoff,
                        @newCutoff, @runDay, @reason, @changedBy
                    );
                    """,
                    new
                    {
                        officeId = req.OfficeId,
                        oldCycle = existing?.CycleType,
                        newCycle,
                        oldCutoff = existing?.CutoffDay,
                        newCutoff = req.AttendanceCutoffDay,
                        runDay = req.PayrollRunDay,
                        reason = string.IsNullOrWhiteSpace(req.Remarks) ? "Updated attendance cycle settings" : req.Remarks.Trim(),
                        changedBy
                    }, tx);
            }

            await tx.CommitAsync();
            return (true, $"Attendance configuration saved for office #{req.OfficeId} ({newCycle}).");
        }

        private static string BuildPreviewWindow(int year, int month, string cycleType, int cutoffDay)
        {
            if (string.Equals(cycleType, "CUTOFF_CYCLE", StringComparison.OrdinalIgnoreCase))
            {
                var prevMonth = new DateTime(year, month, 1).AddMonths(-1);
                var from = new DateTime(prevMonth.Year, prevMonth.Month, Math.Min(cutoffDay + 1, DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month)));
                var to = new DateTime(year, month, Math.Min(cutoffDay, DateTime.DaysInMonth(year, month)));
                return $"{from.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} → {to.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} (Fixed 30-day rolling window)";
            }
            var mStart = new DateTime(year, month, 1);
            var mEnd = new DateTime(year, month, DateTime.DaysInMonth(year, month));
            return $"{mStart.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} → {mEnd.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} (Late absences carry forward to next month prev_month_lop_days)";
        }
    }
}
