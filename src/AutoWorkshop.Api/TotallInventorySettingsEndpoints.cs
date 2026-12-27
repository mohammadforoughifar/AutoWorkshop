using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallInventorySettingsEndpoints
{
    public static IEndpointRouteBuilder MapTotallInventorySettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/totall-inventory/settings").WithTags("Totall Inventory · settings");
        group.MapGet("/", async (WorkshopDbContext db) =>
        {
            var s = await db.TotallWarehousingSettings.AsNoTracking().FirstOrDefaultAsync();
            return Results.Ok(s is null ? new WarehousingSettingsDto() : new WarehousingSettingsDto
            {
                Id=s.Id, CostingMethod=s.CostingMethod, AllowNegativeStock=s.AllowNegativeStock,
                DefaultVatRate=s.DefaultVatRate, DefaultDutyRate=s.DefaultDutyRate,
                CategoryCodeLength=s.CategoryCodeLength, ProductCodeLength=s.ProductCodeLength,
                AutoCodeFromCategory=s.AutoCodeFromCategory, CodeDelimiter=s.CodeDelimiter
            });
        });
        group.MapPut("/", async (WarehousingSettingsInput input, TotallInventoryDocumentOperations operations) =>
        {
            try { return Results.Ok(await operations.SaveSettingsAsync(input)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { message = ex.Message }); }
        });
        return app;
    }
}
