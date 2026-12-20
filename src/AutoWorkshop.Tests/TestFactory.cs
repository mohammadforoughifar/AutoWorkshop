using AutoWorkshop.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AutoWorkshop.Tests;

/// <summary>
/// API واقعی را روی دیتابیس SQLite درون‌حافظه‌ای بالا می‌آورد؛ اتصال لنگر باز می‌ماند
/// تا دیتابیس بین درخواست‌ها از بین نرود. هیچ SQL Server یا فایل خارجی لازم نیست.
/// </summary>
public class TestFactory : WebApplicationFactory<Program>
{
    // Each factory gets its own in-memory database so parallel test classes cannot share rows.
    private readonly SqliteConnection _anchor = new($"Data Source=autoworkshop-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _anchor.Open();
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("Api:ApiKey", "test-key");
        // Integration tests must never depend on a real SMS gateway or a public URL.
        builder.UseSetting("Sms:Provider", "Console");
        builder.UseSetting("PublicBaseUrl", "https://workshop.example");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<WorkshopDbContext>>();
            services.RemoveAll<WorkshopDbContext>();
            services.AddDbContext<WorkshopDbContext>(o => o.UseSqlite(_anchor));
        });
    }

    public HttpClient CreateApiClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "test-key");
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _anchor.Dispose();
    }
}
