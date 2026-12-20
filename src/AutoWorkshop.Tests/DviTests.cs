using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class DviTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task ChecklistFindingEstimateAndDeferredServiceRoundTrip()
    {
        var receptionId = await CreateReceptionAsync("91 س 123-45", "09125551111", withMarker: true);
        var reception = await _api.GetFromJsonAsync<ReceptionDetailDto>($"/api/receptions/{receptionId}");
        var markerId = Assert.Single(reception!.DamageMarkers).Id;

        var create = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/dvi", new CreateDviInspectionRequest
        {
            InspectorName = "کارشناس تست DVI", Notes = "بازرسی اولیه"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var inspection = await create.Content.ReadFromJsonAsync<DviInspectionDto>();
        Assert.NotNull(inspection);
        Assert.Equal(10, inspection!.Items.Count);

        var first = inspection.Items.First();
        var finding = await _api.PutAsJsonAsync($"/api/dvi/items/{first.Id}", new UpdateDviItemRequest
        {
            Result = DviResult.Fail, Notes = "فرورفتگی عمیق", DamageMarkerId = markerId
        });
        Assert.Equal(HttpStatusCode.OK, finding.StatusCode);
        var withFinding = await finding.Content.ReadFromJsonAsync<DviInspectionDto>();
        Assert.Equal(markerId, withFinding!.Items.First(x => x.Id == first.Id).DamageMarkerId);

        var line = await _api.PostAsJsonAsync($"/api/dvi/items/{first.Id}/estimate-line", new DviEstimateLineRequest
        {
            Category = "اجرت", Title = "صافکاری و رنگ", Quantity = 2, UnitPrice = 250_000
        });
        Assert.Equal(HttpStatusCode.OK, line.StatusCode);
        var withLine = await line.Content.ReadFromJsonAsync<DviInspectionDto>();
        Assert.Equal(DviDisposition.Included, withLine!.Items.First(x => x.Id == first.Id).Disposition);
        var estimate = await _api.GetFromJsonAsync<RepairEstimateDto>($"/api/receptions/{receptionId}/estimate");
        var dviLine = Assert.Single(estimate!.Lines, x => x.DviInspectionItemId == first.Id);
        Assert.Equal(500_000, dviLine.LineTotal);

        // ویرایش دستی برآورد، ردیف DVI را حذف یا بازنویسی نمی‌کند.
        var save = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/estimate", new SaveEstimateRequest
        {
            Title = "برآورد ترکیبی", TaxPercent = 9,
            Lines = { new EstimateLineInput { Category = "اجرت", Title = "سرویس دستی", Quantity = 1, UnitPrice = 100_000 } }
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = await save.Content.ReadFromJsonAsync<RepairEstimateDto>();
        Assert.Equal(2, saved!.Lines.Count);
        Assert.Contains(saved.Lines, x => x.DviInspectionItemId == first.Id);
        Assert.Contains(saved.Lines, x => x.Title == "سرویس دستی");

        var deferredItem = withLine.Items.Skip(1).First();
        var defer = await _api.PutAsJsonAsync($"/api/dvi/items/{deferredItem.Id}/disposition", new DviDispositionRequest
        {
            Disposition = DviDisposition.Deferred, Reason = "منتظر تأیید مشتری", Title = "تعویض قطعه موکول‌شده",
            Category = "قطعه", Quantity = 1, UnitPrice = 750_000
        });
        Assert.Equal(HttpStatusCode.OK, defer.StatusCode);
        var withService = await defer.Content.ReadFromJsonAsync<DviInspectionDto>();
        var service = Assert.Single(withService!.Items.SelectMany(x => x.Services));
        Assert.Equal(DviServiceStatus.Deferred, service.Status);

        var vehicleDvi = await _api.GetFromJsonAsync<DviVehicleDto>($"/api/vehicles/{reception.VehicleId}/dvi");
        Assert.Contains(vehicleDvi!.Services, x => x.Id == service.Id && x.ReceptionId == receptionId);
        Assert.Contains(vehicleDvi.Inspections, x => x.Id == withService.Id);

        var jobResponse = await _api.PostAsJsonAsync($"/api/dvi/services/{service.Id}/job", new DviServiceJobRequest());
        Assert.Equal(HttpStatusCode.OK, jobResponse.StatusCode);
        var jobId = (await jobResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetInt32();
        var job = await _api.GetFromJsonAsync<WorkshopJobDto>($"/api/jobs/{jobId}");
        Assert.Equal(WorkshopJobStatus.Deferred, job!.Status);
        Assert.Contains(job.Lines, x => x.SourceDviServiceId == service.Id);

        var rejectedItem = withLine.Items.Skip(2).First();
        var reject = await _api.PutAsJsonAsync($"/api/dvi/items/{rejectedItem.Id}/disposition", new DviDispositionRequest
        {
            Disposition = DviDisposition.Rejected, Reason = "خارج از بودجه", Title = "خدمت ردشده"
        });
        Assert.Equal(HttpStatusCode.OK, reject.StatusCode);
        var allServices = await _api.GetFromJsonAsync<List<DviServiceDto>>($"/api/dvi/services?receptionId={receptionId}");
        Assert.Equal(2, allServices!.Count);
        Assert.Contains(allServices, x => x.Status == DviServiceStatus.Rejected);
    }

    [Fact]
    public async Task SentEstimateCannotReceiveAnotherDviLine()
    {
        var receptionId = await CreateReceptionAsync("92 ص 456-78", "09125552222", withMarker: false);
        var create = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/dvi", new CreateDviInspectionRequest
        {
            InspectorName = "بازرس تست"
        });
        var inspection = await create.Content.ReadFromJsonAsync<DviInspectionDto>();
        var first = inspection!.Items.First();
        var second = inspection.Items.Skip(1).First();
        var line = await _api.PostAsJsonAsync($"/api/dvi/items/{first.Id}/estimate-line", new DviEstimateLineRequest
        {
            Title = "ردیف اولیه", Quantity = 1, UnitPrice = 100_000
        });
        Assert.Equal(HttpStatusCode.OK, line.StatusCode);
        var estimate = await _api.GetFromJsonAsync<RepairEstimateDto>($"/api/receptions/{receptionId}/estimate");
        var send = await _api.PostAsync($"/api/estimates/{estimate!.Id}/send", null);
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);

        var locked = await _api.PostAsJsonAsync($"/api/dvi/items/{second.Id}/estimate-line", new DviEstimateLineRequest
        {
            Title = "ردشده به‌خاطر قفل", Quantity = 1, UnitPrice = 200_000
        });
        Assert.Equal(HttpStatusCode.BadRequest, locked.StatusCode);
    }

    private async Task<int> CreateReceptionAsync(string plate, string mobile, bool withMarker)
    {
        var request = new CreateReceptionRequest
        {
            PlateNumber = plate, Brand = "پژو", Model = "207", OwnerFullName = "مشتری تست DVI",
            OwnerMobile = mobile, MileageKm = 20, FuelLevelPercent = 50
        };
        if (withMarker)
        {
            request.DamageMarkers.Add(new DamageMarkerInput
            {
                BodyPart = "در جلو چپ", ViewName = "چپ", DamageType = DamageType.Dent,
                Severity = DamageSeverity.High, Description = "آسیب تست",
                Photos = { new DamagePhotoInput { Url = "/uploads/damages/dvi-test.png", OriginalFileName = "dvi-test.png" } }
            });
        }
        var response = await _api.PostAsJsonAsync("/api/receptions", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
