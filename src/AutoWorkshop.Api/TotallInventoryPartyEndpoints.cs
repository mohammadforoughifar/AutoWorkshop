using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallInventoryPartyEndpoints
{
    public static IEndpointRouteBuilder MapTotallInventoryPartyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/totall-inventory/parties").WithTags("Totall Inventory · parties");
        group.MapGet("/", async (TotallPartyType? type, bool? activeOnly, WorkshopDbContext db) =>
        {
            var q = db.TotallParties.AsNoTracking();
            if (type.HasValue) q = q.Where(p => p.Type == type.Value);
            if (activeOnly == true) q = q.Where(p => p.IsActive);
            var parties = await q.OrderBy(p => p.Name).ToListAsync();
            var ids = parties.Select(p => p.Id).ToArray();
            var counts = await db.TotallInvDocs.AsNoTracking().Where(d => d.PartyId != null && ids.Contains(d.PartyId.Value))
                .GroupBy(d => d.PartyId!.Value).Select(g => new { Id=g.Key, Count=g.Count() }).ToDictionaryAsync(x=>x.Id,x=>x.Count);
            return Results.Ok(parties.Select(p => ToDto(p, counts.GetValueOrDefault(p.Id))).ToList());
        });
        group.MapPost("/", async (TotallPartyInput input, WorkshopDbContext db) =>
        {
            var name = (input.Name ?? "").Trim();
            if (name.Length == 0) return Results.BadRequest(new { message = "نام طرف حساب الزامی است." });
            if (!Enum.IsDefined(input.Type)) return Results.BadRequest(new { message = "نوع طرف حساب معتبر نیست." });
            if (input.Id > 0 && !await db.TotallParties.AnyAsync(p => p.Id == input.Id)) return Results.NotFound();
            var entity = input.Id > 0 ? await db.TotallParties.FirstAsync(p => p.Id == input.Id) : new TotallParty();
            if (input.Id == 0) { entity.CreatedAt = DateTime.UtcNow; db.TotallParties.Add(entity); }
            entity.Type = input.Type; entity.Name = name; entity.Phone = Clean(input.Phone,30); entity.Mobile = Clean(input.Mobile,30);
            entity.Address = Clean(input.Address,300); entity.TaxId = Clean(input.TaxId,50); entity.PostalCode = Clean(input.PostalCode,20);
            entity.Note = Clean(input.Note,2000); entity.IsActive = input.IsActive;
            await db.SaveChangesAsync();
            return Results.Ok(ToDto(entity, await db.TotallInvDocs.CountAsync(d => d.PartyId == entity.Id)));
        });
        group.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var party = await db.TotallParties.FirstOrDefaultAsync(p => p.Id == id);
            if (party is null) return Results.NotFound();
            if (await db.TotallInvDocs.AnyAsync(d => d.PartyId == id)) return Results.Conflict(new { message = "این طرف حساب در اسناد سابقه دارد؛ به‌جای حذف، آن را غیرفعال کنید." });
            db.TotallParties.Remove(party); await db.SaveChangesAsync(); return Results.Ok(new { ok=true });
        });
        return app;
    }

    private static TotallPartyDto ToDto(TotallParty p, int count) => new()
    {
        Id=p.Id, Type=p.Type, Name=p.Name, Phone=p.Phone, Mobile=p.Mobile, Address=p.Address,
        TaxId=p.TaxId, PostalCode=p.PostalCode, Note=p.Note, IsActive=p.IsActive, DocCount=count
    };
    private static string? Clean(string? s,int max)=>string.IsNullOrWhiteSpace(s)?null:s.Trim()[..Math.Min(s.Trim().Length,max)];
}
