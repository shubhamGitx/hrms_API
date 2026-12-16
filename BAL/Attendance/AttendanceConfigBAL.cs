using System.Threading.Tasks;
using hrmsAPI.DAL.Attendance;
using hrmsAPI.MODEL.Attendance;

namespace HRMSAPI.BAL.Attendance
{
    public class AttendanceConfigBAL
    {
        private readonly AttendanceConfigDAL _dal;

        public AttendanceConfigBAL(AttendanceConfigDAL dal)
        {
            _dal = dal;
        }

        public Task<AttendanceConfigOverviewModel> GetOverviewAsync(long? scopedOfficeId) =>
            _dal.GetOverviewAsync(scopedOfficeId);

        public async Task<AttendanceConfigMutationResponse> SaveConfigAsync(
            SaveOfficeAttendanceConfigRequest req, string changedBy)
        {
            if (req == null)
                return new AttendanceConfigMutationResponse { Success = false, Message = "Configuration payload is required." };

            if (req.OfficeId <= 0)
                return new AttendanceConfigMutationResponse { Success = false, Message = "Valid office ID is required." };

            if (string.IsNullOrWhiteSpace(req.DdoCode))
                return new AttendanceConfigMutationResponse { Success = false, Message = "DDO Code is required." };

            var mode = (req.AttendanceCycleType ?? "").Trim().ToUpperInvariant();
            if (mode is not ("CUTOFF_CYCLE" or "CALENDAR_CARRY_FWD"))
                return new AttendanceConfigMutationResponse { Success = false, Message = "Mode must be CUTOFF_CYCLE or CALENDAR_CARRY_FWD." };

            if (req.AttendanceCutoffDay < 15 || req.AttendanceCutoffDay > 28)
                return new AttendanceConfigMutationResponse { Success = false, Message = "Cutoff day must be between 15 and 28." };

            if (req.PayrollRunDay < 1 || req.PayrollRunDay > 28)
                return new AttendanceConfigMutationResponse { Success = false, Message = "Payroll run day must be between 1 and 28." };

            var (ok, message) = await _dal.SaveConfigAsync(req, changedBy);
            return new AttendanceConfigMutationResponse { Success = ok, Message = message };
        }
    }
}
