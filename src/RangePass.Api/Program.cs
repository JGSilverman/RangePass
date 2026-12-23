using System.Security.Claims;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RangePass.Api.Data;
using RangePass.Api.DataAccess;
using RangePass.Api.Firearms;

var builder = WebApplication.CreateBuilder(args);

// Supplied by user secrets in development and by environment variables
// (ConnectionStrings__RangePassDatabase) in other environments. Never commit it.
var connectionString = builder.Configuration.GetConnectionString("RangePassDatabase")
    ?? throw new InvalidOperationException(
        "The RangePassDatabase connection string is required. See README.md for setup.");

// Setting Database:ServerVersion (for example "8.0.36-mysql") avoids a database round trip at startup.
var configuredServerVersion = builder.Configuration["Database:ServerVersion"];
var serverVersion = string.IsNullOrWhiteSpace(configuredServerVersion)
    ? ServerVersion.AutoDetect(connectionString)
    : ServerVersion.Parse(configuredServerVersion);

// The factory also registers ApplicationDbContext as a scoped service for the Identity stores.
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseMySql(connectionString, serverVersion));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IRepository<ApplicationUser>, UsersRepository>();
builder.Services.AddScoped<IRepository<UserFirearm>, UserFirearmsRepository>();
builder.Services.AddScoped<RolesRepository>();
builder.Services.AddScoped<UserRolesRepository>();

builder.Services.AddAuthorization();

builder.Services
    .AddIdentityApiEndpoints<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

const string AuthRateLimitPolicy = "auth";
var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 10);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddOpenApi();

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = "swagger";
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "RangePass API v1");
    });
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

var apiVersionSet = app.NewApiVersionSet()
    .HasApiVersion(new ApiVersion(1, 0))
    .ReportApiVersions()
    .Build();

var v1 = app.MapGroup("/api/v1")
    .WithApiVersionSet(apiVersionSet)
    .MapToApiVersion(1, 0);

v1.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithName("GetHealth")
    .WithSummary("API health check")
    .Produces(StatusCodes.Status200OK);

// POST /api/v1/auth/register, /login, /refresh and the other ASP.NET Core Identity endpoints.
v1.MapGroup("/auth")
    .WithTags("Auth")
    .RequireRateLimiting(AuthRateLimitPolicy)
    .MapIdentityApi<ApplicationUser>();

v1.MapGet("/me", async (ClaimsPrincipal principal, UserManager<ApplicationUser> userManager) =>
    {
        var user = await userManager.GetUserAsync(principal);
        return user is null
            ? Results.Unauthorized()
            : Results.Ok(new CurrentUserResponse(user.Id, user.Email ?? "", user.EmailConfirmed));
    })
    .RequireAuthorization()
    .WithName("GetCurrentUser")
    .WithSummary("Profile of the signed-in user")
    .Produces<CurrentUserResponse>()
    .Produces(StatusCodes.Status401Unauthorized);

v1.MapUserFirearmEndpoints();

app.Run();

internal sealed record CurrentUserResponse(string Id, string Email, bool EmailConfirmed);

// Exposes the entry point to WebApplicationFactory in the test project.
public partial class Program;
