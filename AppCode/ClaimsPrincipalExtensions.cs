using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace HRMSAPI.AppCode;

public sealed record CurrentUserInfo(
    long UserId,
    string UserName,
    long? DepartmentId,
    string RoleCode,
    string LoginUserId,
    long? EmployeeId = null,
    long? OfficialId = null)
{
    public long EffectiveUserId => EmployeeId ?? OfficialId ?? UserId;

    public bool IsDepartmentAdmin =>
        string.Equals(LoginUserId, "DADM01", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(RoleCode, "DADM", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(RoleCode, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(RoleCode, "SUP", StringComparison.OrdinalIgnoreCase);

    public bool IsSuperAdmin =>
        string.Equals(RoleCode, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(RoleCode, "SUP", StringComparison.OrdinalIgnoreCase);

    public bool IsDepartmentOfficeUser =>
        string.Equals(LoginUserId, "OFF001", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(RoleCode, "RPO", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(RoleCode, "OFF001", StringComparison.OrdinalIgnoreCase);
}

public static class ClaimsPrincipalExtensions
{
    public static CurrentUserInfo GetCurrentUserInfo(this ClaimsPrincipal user)
    {
        long? empId = null;
        if (long.TryParse(user.FindFirstValue("employeeId"), out var parsedEmp) && parsedEmp > 0)
        {
            empId = parsedEmp;
        }

        long? offId = null;
        if (long.TryParse(user.FindFirstValue("officialId"), out var parsedOff) && parsedOff > 0)
        {
            offId = parsedOff;
        }

        var idStr = user.FindFirstValue("employeeId")
            ?? user.FindFirstValue("officialId") 
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        long.TryParse(idStr, out var userId);
        if (userId <= 0 && empId.HasValue) userId = empId.Value;
        if (userId <= 0 && offId.HasValue) userId = offId.Value;
        if (userId <= 0) userId = 1;

        var loginUserId = user.FindFirstValue(ClaimTypes.NameIdentifier) 
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub) 
            ?? string.Empty;

        var roleCode = user.FindFirstValue("roleCode") ?? string.Empty;

        var name = user.FindFirstValue("userName") 
            ?? user.FindFirstValue(ClaimTypes.Name) 
            ?? (string.Equals(loginUserId, "DADM01", StringComparison.OrdinalIgnoreCase) 
                ? "Department Administrator" 
                : "Department Office User");

        long? deptId = null;
        if (long.TryParse(user.FindFirstValue("departmentId"), out var parsedDept) && parsedDept > 0)
        {
            deptId = parsedDept;
        }

        return new CurrentUserInfo(userId, name, deptId, roleCode, loginUserId, empId, offId);
    }
}
