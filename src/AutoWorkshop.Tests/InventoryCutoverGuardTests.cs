using AutoWorkshop.Api;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AutoWorkshop.Tests;

public class InventoryCutoverGuardTests(TestFactory factory) : IClassFixture<TestFactory>
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void RequestedCutoverWithoutStartupValidationBlocksStockPosting(
        bool cutoverRequested, bool startupValidated, bool expectedBlocked)
        => Assert.Equal(expectedBlocked,
            InventoryCutoverGuard.ShouldBlockStockPosting(cutoverRequested, startupValidated));

    [Theory]
    [InlineData(false, 4, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, true)]
    public void RequestedCutoverBlocksAutomaticMigrationWhenMigrationsArePending(
        bool cutoverRequested, int pendingMigrationCount, bool expectedBlocked)
        => Assert.Equal(expectedBlocked,
            InventoryCutoverGuard.ShouldBlockAutomaticMigration(cutoverRequested, pendingMigrationCount));

    [Fact]
    public async Task NonSqlServerProviderIsRejectedByOperationalGuard()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var blockers = await InventoryCutoverGuard.GetBlockingReasonsAsync(db);
        Assert.Contains(blockers, reason => reason.Contains("فقط روی SQL Server"));
    }
}
