using hrmsAPI.DAL.Attendance;
using hrmsAPI.DAL.Payroll;
using HRMSAPI.AppCode;
using HRMSAPI.BAL.Account;
using HRMSAPI.BAL.Attendance;
using HRMSAPI.BAL.Contract;
using HRMSAPI.BAL.Dashboard;
using HRMSAPI.BAL.Employee;
using HRMSAPI.BAL.Leave;
using HRMSAPI.BAL.Login;
using HRMSAPI.BAL.Navigation;
using HRMSAPI.BAL.Office;
using HRMSAPI.BAL.Payroll;
using HRMSAPI.BAL.TaskModule;
using HRMSAPI.BAL.Transfer;
using HRMSAPI.BAL.Workflow;
using HRMSAPI.DAL.Account;
using HRMSAPI.DAL.Attendance;
using HRMSAPI.DAL.Contract;
using HRMSAPI.DAL.Dashboard;
using HRMSAPI.DAL.Employee;
using HRMSAPI.DAL.Leave;
using HRMSAPI.DAL.Login;
using HRMSAPI.DAL.Navigation;
using HRMSAPI.DAL.Office;
using HRMSAPI.DAL.TaskModule;
using HRMSAPI.DAL.Transfer;
using HRMSAPI.DAL.Workflow;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using System.Text.Json.Serialization;
using HRMSAPI.BAL.Contract;
using HRMSAPI.DAL.Leave;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(
    Path.Combine(builder.Environment.ContentRootPath, ".data-protection-keys")));

// Add services to the container.
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "HRMS API", Version = "v1" });
    c.CustomSchemaIds(type => type.FullName?.Replace("+", "."));
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddCors(options => options.AddPolicy("AngularDevelopment", policy =>
    policy.WithOrigins("http://localhost:4200", "http://127.0.0.1:4200")
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSection["Key"] ?? throw new InvalidOperationException("JWT key is not configured.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSection["Issuer"],
        ValidAudience = jwtSection["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromSeconds(30)
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<PostgreSqlDataAccess>();
builder.Services.AddSingleton<IJwtService, JwtService>();
builder.Services.AddScoped<ILoginRepository, LoginRepository>();
builder.Services.AddScoped<IOtpRepository, OtpRepository>();
builder.Services.AddScoped<ILoginAuditRepository, LoginAuditRepository>();
builder.Services.AddScoped<ILoginAuditService, LoginAuditService>();
builder.Services.AddScoped<ILoginService, LoginService>();
builder.Services.AddScoped<INavigationRepository, NavigationRepository>();
builder.Services.AddScoped<INavigationService, NavigationService>();
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IOfficeRepository, OfficeRepository>();
builder.Services.AddScoped<IOfficeService, OfficeService>();
builder.Services.AddScoped<ILeavePolicyRepository, LeavePolicyRepository>();
builder.Services.AddScoped<ILeavePolicyService, LeavePolicyService>();
builder.Services.AddScoped<ILeaveRepository, LeaveRepository>();
builder.Services.AddScoped<ILeaveService, LeaveService>();
builder.Services.AddScoped<IWorkflowRepository, WorkflowRepository>();
builder.Services.AddScoped<IWorkflowService, WorkflowService>();
builder.Services.AddScoped<ITaskLeaveRepository, TaskLeaveRepository>();
builder.Services.AddScoped<ITaskLeaveService, TaskLeaveService>();
builder.Services.AddScoped<IContractRepository, ContractRepository>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<ITransferRepository, TransferRepository>();
builder.Services.AddScoped<ITransferService, TransferService>();

//risha
builder.Services.AddScoped<PayComponentsDAL>();
builder.Services.AddScoped<PayComponentsBAL>();
builder.Services.AddScoped<SalaryConfigurationDAL>();
builder.Services.AddScoped<SalaryConfigurationBAL>();
builder.Services.AddScoped<PayMatrixDAL>();
builder.Services.AddScoped<PayMatrixBAL>();
builder.Services.AddScoped<MakerPayrollDAL>();
builder.Services.AddScoped<MakerPayrollBAL>();
builder.Services.AddScoped<CheckerPayrollDAL>();
builder.Services.AddScoped<CheckerPayrollBAL>();
builder.Services.AddScoped<DdoPayrollDAL>();
builder.Services.AddScoped<DdoPayrollBAL>();
builder.Services.AddScoped<EmployeePayrollDAL>();
builder.Services.AddScoped<EmployeePayrollBAL>();
builder.Services.AddScoped<AttendanceConfigDAL>();
builder.Services.AddScoped<AttendanceConfigBAL>();
builder.Services.AddScoped<ISelfAttendanceRepository, SelfAttendanceRepository>();
builder.Services.AddScoped<ISelfAttendanceService, SelfAttendanceService>();
builder.Services.AddHostedService<ContractExpiryBackgroundService>();

var app = builder.Build();

app.UseGlobalExceptionHandler();

// Configure the HTTP request pipeline.
//if (app.Environment.IsDevelopment())
//{
    app.UseSwagger();
    app.UseSwaggerUI();
//}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("AngularDevelopment");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
