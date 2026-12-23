using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RangePass.Api.Data;

namespace RangePass.Api.Tests;

/// <summary>
/// Runs the real API in memory with the MySQL database swapped for a private in-memory SQLite
/// database, so tests never touch a shared database.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected virtual int AuthPermitsPerMinute => 1000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting values are visible to Program.cs while it is still building the app.
        // The MySQL connection string is never opened: the DbContext is replaced below.
        builder.UseSetting("ConnectionStrings:RangePassDatabase", "Server=unused;Database=unused;Uid=unused;Pwd=unused;");
        builder.UseSetting("Database:ServerVersion", "8.0.36-mysql");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", AuthPermitsPerMinute.ToString());

        builder.ConfigureServices(services =>
        {
            var efRegistrations = services
                .Where(descriptor =>
                    descriptor.ServiceType == typeof(ApplicationDbContext) ||
                    descriptor.ServiceType == typeof(DbContextOptions<ApplicationDbContext>) ||
                    descriptor.ServiceType == typeof(IDbContextFactory<ApplicationDbContext>) ||
                    descriptor.ServiceType == typeof(IDbContextOptionsConfiguration<ApplicationDbContext>))
                .ToList();

            foreach (var descriptor in efRegistrations)
                services.Remove(descriptor);

            _connection.Open();
            services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}

/// <summary>A host with a tight auth rate limit, for testing the limiter itself.</summary>
public sealed class RateLimitedApiFactory : ApiFactory
{
    public const int Limit = 3;

    protected override int AuthPermitsPerMinute => Limit;
}
