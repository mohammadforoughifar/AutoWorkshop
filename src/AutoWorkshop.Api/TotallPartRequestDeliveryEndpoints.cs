using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallPartRequestDeliveryEndpoints
{
    public static IEndpointRouteBuilder MapTotallPartRequestDeliveryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/partrequests/{id:int}/totall-delivery", async (
            int id, HttpRequest request, WorkshopDbContext db, TotallInventoryDocumentOperations operations) =>
        {
            var input = request.ContentLength > 0
                ? await request.ReadFromJsonAsync<PartRequestDeliveryInput>() ?? new PartRequestDeliveryInput()
                : new PartRequestDeliveryInput();
            try
            {
                var document = await operations.DeliverPartRequestAsync(
                    id, input, request.Headers["X-Acting-User"].FirstOrDefault());
                return Results.Ok(new PartRequestTotallIssueResultDto
                {
                    PartRequestId = id,
                    DocumentId = document.Id,
                    DocumentNumber = document.Number,
                    DeliveredAt = document.ConfirmedAt ?? DateTime.UtcNow
                });
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(new { message = ex.Message });
            }
        })
        .WithTags("Workshop · Part requests")
        .WithSummary("Create and post a Totall issue voucher linked to a workshop part request");

        return app;
    }
}
