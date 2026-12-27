using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class JobViewTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task ManualJobPlannedActualProfitDeferAndTransfer()
    {
        var receptionId = await CreateReceptionAsync("71 س 123-45", "09121111111");
        var create = await _api.PostAsJsonAsync("/api/jobs", new CreateWorkshopJobRequest
        {
            ReceptionId = receptionId,
            Title = "کار مالی تست",
            ManualLines =
            {
                new WorkshopJobLineInput
                {
                    LineType = WorkshopJobLineType.Labor, Title = "اجرت تست", Quantity = 2,
                    UnitPrice = 500_000, UnitCostPrice = 200_000,
                    ActualQuantity = 1, ActualUnitPrice = 500_000, ActualUnitCostPrice = 180_000
                },
                new WorkshopJobLineInput
                {
                    LineType = WorkshopJobLineType.Part, Title = "قطعه تست", Quantity = 2,
                    UnitPrice = 1_000_000, UnitCostPrice = 600_000,
                    ActualQuantity = 1, ActualUnitPrice = 1_000_000, ActualUnitCostPrice = 600_000
                }
            }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var job = await create.Content.ReadFromJsonAsync<WorkshopJobDto>();
        Assert.NotNull(job);
        Assert.Equal(1, job!.ServiceCount);
        Assert.Equal(1, job.PartRequestCount);
        Assert.Equal(3_000_000, job.PlannedRevenue);
        Assert.Equal(1_600_000, job.PlannedLaborCost + job.PlannedPartsCost);
        Assert.Equal(1_400_000, job.PlannedGrossProfit);
        Assert.Equal(1_500_000, job.ActualRevenue);
        Assert.Equal(780_000, job.ActualLaborCost + job.ActualPartsCost);
        Assert.Equal(720_000, job.ActualGrossProfit);

        var labor = job.Lines.Single(l => l.LineType == WorkshopJobLineType.Labor);
        var update = await _api.PutAsJsonAsync($"/api/jobs/{job.Id}", new UpdateWorkshopJobRequest
        {
            Lines =
            {
                new WorkshopJobLineInput
                {
                    Id = labor.Id, LineType = WorkshopJobLineType.Labor, Title = labor.Title,
                    Quantity = labor.Quantity, UnitPrice = labor.UnitPrice, UnitCostPrice = labor.UnitCostPrice,
                    ActualQuantity = 2, ActualUnitPrice = 500_000, ActualUnitCostPrice = 200_000
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<WorkshopJobDto>();
        Assert.NotNull(updated);
        Assert.Equal(2_000_000, updated!.ActualRevenue);
        Assert.Equal(1_000_000, updated.ActualLaborCost + updated.ActualPartsCost);
        Assert.Equal(1_000_000, updated.ActualGrossProfit);

        var defer = await _api.PutAsJsonAsync($"/api/jobs/{job.Id}/defer",
            new DeferWorkshopJobRequest { Reason = "منتظر قطعه" });
        Assert.Equal(HttpStatusCode.OK, defer.StatusCode);
        Assert.Equal(WorkshopJobStatus.Deferred, (await defer.Content.ReadFromJsonAsync<WorkshopJobDto>())!.Status);
        var deferredList = await _api.GetFromJsonAsync<List<WorkshopJobDto>>("/api/jobs?status=Deferred");
        Assert.Contains(deferredList!, j => j.Id == job.Id && j.DeferredReason == "منتظر قطعه");
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.PutAsJsonAsync($"/api/jobs/{job.Id}",
            new UpdateWorkshopJobRequest { Title = "تغییر ممنوع" })).StatusCode);

        var transfer = await _api.PostAsJsonAsync($"/api/jobs/{job.Id}/transfer", new TransferWorkshopJobRequest());
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);
        var transferred = await transfer.Content.ReadFromJsonAsync<TransferWorkshopJobResult>();
        Assert.NotNull(transferred);
        Assert.Equal(job.Id, transferred!.SourceJobId);
        Assert.Equal(WorkshopJobStatus.Active, transferred.Job.Status);
        Assert.Equal(job.Id, transferred.Job.SourceJobId);
        Assert.Equal(2, transferred.Job.Lines.Count);
        var old = await _api.GetFromJsonAsync<WorkshopJobDto>($"/api/jobs/{job.Id}");
        Assert.NotNull(old?.TransferredAt);
        Assert.Equal(WorkshopJobStatus.Deferred, old.Status);
    }

    [Fact]
    public async Task JobGroupsEstimateServiceAndPartRequestWithoutInventorySideEffects()
    {
        var receptionId = await CreateReceptionAsync("72 ب 456-78", "09121112222");
        var stations = await _api.GetFromJsonAsync<List<WorkStationDto>>("/api/workstations");
        var station = stations!.Single(s => s.Name == "مکانیکی");
        var woResponse = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/workorders",
            new AssignWorkOrderRequest { WorkStationId = station.Id });
        Assert.Equal(HttpStatusCode.Created, woResponse.StatusCode);
        var workOrderId = (await woResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Received })).StatusCode);
        var serviceResponse = await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/services",
            new AddServiceRequest { ServiceTitle = "خدمة ایستگاه", LaborCost = 500_000, DurationMinutes = 30 });
        Assert.Equal(HttpStatusCode.Created, serviceResponse.StatusCode);
        var serviceId = (await serviceResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var parts = await _api.GetFromJsonAsync<List<PartDto>>("/api/parts");
        var pad = parts!.Single(p => p.Code == "P-1001");
        var filter = parts!.Single(p => p.Code == "P-1002");
        var requestResponse = await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/partrequests",
            new CreatePartRequestInput { PartId = pad.Id, Quantity = 2 });
        var requestId = (await requestResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/partrequests/{requestId}/decision",
            new WarehouseDecisionRequest { Approve = true })).StatusCode);
        var delivered = await _api.PutAsync($"/api/partrequests/{requestId}/deliver", null);
        Assert.True(delivered.StatusCode == HttpStatusCode.OK, await delivered.Content.ReadAsStringAsync());
        var inventoryDocs = await _api.GetFromJsonAsync<List<InventoryDocumentDto>>("/api/inventory/documents?status=Posted");
        Assert.Contains(inventoryDocs!.SelectMany(d => d.Lines), line => line.PartRequestId == requestId && line.Quantity > 0);
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsJsonAsync($"/api/partrequests/{requestId}/consume",
            new QuantityRequest { Quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsJsonAsync($"/api/partrequests/{requestId}/return",
            new QuantityRequest { Quantity = 1 })).StatusCode);
        inventoryDocs = await _api.GetFromJsonAsync<List<InventoryDocumentDto>>("/api/inventory/documents?status=Posted");
        Assert.Contains(inventoryDocs!.Where(d => d.Kind == InventoryDocumentKind.Return).SelectMany(d => d.Lines),
            line => line.PartRequestId == requestId && line.Quantity == 1);

        var estimateResponse = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/estimate", new SaveEstimateRequest
        {
            Title = "برآورد برای Job View",
            Lines =
            {
                new EstimateLineInput { Category = "اجرت", Title = "اجرت برآورد", Quantity = 1, UnitPrice = 1_000_000 },
                new EstimateLineInput { PartId = filter.Id, Quantity = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, estimateResponse.StatusCode);
        var estimate = await estimateResponse.Content.ReadFromJsonAsync<RepairEstimateDto>();
        var estimateLineIds = estimate!.Lines.Select(l => l.Id).ToList();

        var summaryBefore = await _api.GetFromJsonAsync<PartRequestSummaryDto>("/api/partrequests/summary");
        var stockBefore = (await _api.GetFromJsonAsync<List<PartDto>>("/api/parts"))!.Single(p => p.Id == pad.Id).StockQuantity;
        var create = await _api.PostAsJsonAsync("/api/jobs", new CreateWorkshopJobRequest
        {
            ReceptionId = receptionId, WorkOrderId = workOrderId, RepairEstimateId = estimate.Id,
            Title = "کار گروه‌بندی‌شده",
            EstimateLineIds = estimateLineIds, ServiceIds = { serviceId }, PartRequestIds = { requestId }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var job = await create.Content.ReadFromJsonAsync<WorkshopJobDto>();
        Assert.NotNull(job);
        Assert.Equal(2, job!.ServiceCount);
        Assert.Equal(2, job.PartRequestCount);
        Assert.Equal(1_500_000, job.LaborRevenue);
        Assert.Equal(4_020_000, job.PartsRevenue);
        Assert.Equal(2_580_000, job.PartsCost);
        Assert.Equal(2_940_000, job.PlannedGrossProfit);
        Assert.Equal(2_350_000, job.ActualRevenue);
        Assert.Equal(1_200_000, job.ActualPartsCost);
        Assert.Equal(1_150_000, job.ActualGrossProfit);

        var summaryAfter = await _api.GetFromJsonAsync<PartRequestSummaryDto>("/api/partrequests/summary");
        Assert.Equal(summaryBefore!.Total, summaryAfter!.Total);
        Assert.Equal(stockBefore, (await _api.GetFromJsonAsync<List<PartDto>>("/api/parts"))!.Single(p => p.Id == pad.Id).StockQuantity);
    }

    private async Task<int> CreateReceptionAsync(string plate, string mobile)
    {
        var response = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = plate, Brand = "پژو", Model = "207", OwnerFullName = "تست Job View",
            OwnerMobile = mobile, MileageKm = 10, FuelLevelPercent = 50
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
