using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class ApiIntegrationTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task HealthIsOk() => Assert.Equal(HttpStatusCode.OK, (await _api.GetAsync("/api/health")).StatusCode);

    [Fact]
    public async Task ApiKeyIsRequired()
    {
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/receptions")).StatusCode);
    }

    [Fact]
    public async Task InvalidPlateIsRejected()
    {
        var res = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        { PlateNumber = "NOT-A-PLATE", Brand = "x", Model = "y", OwnerFullName = "t", OwnerMobile = "0912" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task ReceptionWithMarkerRoundTrips()
    {
        var create = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = "12 ب 111-22", Brand = "پژو", Model = "207",
            OwnerFullName = "تست یکپارچه", OwnerMobile = "09120001122", MileageKm = 10, FuelLevelPercent = 50,
            DamageMarkers = { new DamageMarkerInput { X = 1.1, Y = 0.8, Z = 0.4, BodyPart = "کاپوت", ViewName = "جلو", DamageType = DamageType.Dent, Severity = DamageSeverity.High } }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var detail = await _api.GetFromJsonAsync<ReceptionDetailDto>($"/api/receptions/{id}");
        Assert.NotNull(detail);
        var marker = Assert.Single(detail!.DamageMarkers);
        Assert.Equal("کاپوت", marker.BodyPart);
        Assert.Equal(1.1, marker.X);
    }

    [Fact]
    public async Task ComebackReceptionIsLinkedToPreviousReceptionOfSameVehicle()
    {
        var firstResponse = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = "34 ب 567-89", Brand = "پژو", Model = "207",
            OwnerFullName = "مشتری پیگیری", OwnerMobile = "09125550001", MileageKm = 1000
        });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var firstId = (await firstResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var comebackResponse = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = "34 ب 567-89", Brand = "پژو", Model = "207",
            OwnerFullName = "مشتری پیگیری", OwnerMobile = "09125550001", MileageKm = 1200,
            Type = ReceptionType.Comeback, RelatedReceptionId = firstId,
            ComebackReason = ComebackReason.SameIssue,
            ComebackDescription = "صدای قبلی بعد از تعمیر دوباره شنیده می‌شود"
        });
        Assert.Equal(HttpStatusCode.Created, comebackResponse.StatusCode);
        var comebackId = (await comebackResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var details = await _api.GetFromJsonAsync<ReceptionDetailDto>($"/api/receptions/{comebackId}");
        Assert.NotNull(details);
        Assert.Equal(ReceptionType.Comeback, details!.Type);
        Assert.Equal(firstId, details.RelatedReceptionId);
        Assert.Equal(ComebackReason.SameIssue, details.ComebackReason);
        Assert.Equal("صدای قبلی بعد از تعمیر دوباره شنیده می‌شود", details.ComebackDescription);
        Assert.False(string.IsNullOrWhiteSpace(details.RelatedReceptionNumber));

        var otherCar = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = "56 ج 123-45", Brand = "سایپا", Model = "تیبا",
            OwnerFullName = "مشتری دیگر", OwnerMobile = "09125550002", MileageKm = 20
        });
        Assert.Equal(HttpStatusCode.Created, otherCar.StatusCode);
        var mismatched = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = "56 ج 123-45", Brand = "سایپا", Model = "تیبا",
            OwnerFullName = "مشتری دیگر", OwnerMobile = "09125550002", MileageKm = 30,
            Type = ReceptionType.Comeback, RelatedReceptionId = firstId,
            ComebackReason = ComebackReason.Other, ComebackDescription = "تست پیوند نامعتبر"
        });
        Assert.Equal(HttpStatusCode.BadRequest, mismatched.StatusCode);
    }

    [Fact]
    public async Task FullFlow_StationWarehouseQcInvoice_AndAudit()
    {
        // پذیرش تازه
        var create = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = "99 س 999-11", Brand = "پژو", Model = "405",
            OwnerFullName = "جریان کامل", OwnerMobile = "09129999999", MileageKm = 20, FuelLevelPercent = 60
        });
        var receptionId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        // ایستگاه مکانیکی
        var stations = await _api.GetFromJsonAsync<List<WorkStationDto>>("/api/workstations");
        var mechanic = stations!.Single(s => s.Name == "مکانیکی");
        var woRes = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/workorders",
            new AssignWorkOrderRequest { WorkStationId = mechanic.Id });
        var workOrderId = (await woRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Received })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/services",
            new AddServiceRequest { ServiceTitle = "خدمت تست", LaborCost = 500_000, DurationMinutes = 30 })).StatusCode);

        // انبار: درخواست ۲ لنت، تأیید، تحویل، مصرف
        var summaryBefore = await _api.GetFromJsonAsync<PartRequestSummaryDto>("/api/partrequests/summary");
        Assert.NotNull(summaryBefore);
        var parts = await _api.GetFromJsonAsync<List<PartDto>>("/api/parts");
        var pad = parts!.Single(p => p.Code == "P-1001");
        var prRes = await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/partrequests",
            new CreatePartRequestInput { PartId = pad.Id, Quantity = 2 });
        var partRequestId = (await prRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var summaryAfterCreate = await _api.GetFromJsonAsync<PartRequestSummaryDto>("/api/partrequests/summary");
        Assert.NotNull(summaryAfterCreate);
        Assert.Equal(summaryBefore!.Total + 1, summaryAfterCreate.Total);
        Assert.Equal(summaryBefore.Pending + 1, summaryAfterCreate.Pending);
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/partrequests/{partRequestId}/decision",
            new WarehouseDecisionRequest { Approve = true })).StatusCode);
        var summaryAfterDecision = await _api.GetFromJsonAsync<PartRequestSummaryDto>("/api/partrequests/summary");
        Assert.NotNull(summaryAfterDecision);
        Assert.Equal(summaryAfterCreate.Pending - 1, summaryAfterDecision.Pending);
        Assert.Equal(summaryAfterCreate.Approved + 1, summaryAfterDecision.Approved);
        var deliveredPart = await _api.PutAsync($"/api/partrequests/{partRequestId}/deliver", null);
        Assert.True(deliveredPart.StatusCode == HttpStatusCode.OK, await deliveredPart.Content.ReadAsStringAsync());
        var summaryAfterDelivery = await _api.GetFromJsonAsync<PartRequestSummaryDto>("/api/partrequests/summary");
        Assert.NotNull(summaryAfterDelivery);
        Assert.Equal(summaryAfterDecision.Approved - 1, summaryAfterDelivery.Approved);
        Assert.Equal(summaryAfterDecision.Total, summaryAfterDelivery.Total);
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsJsonAsync($"/api/partrequests/{partRequestId}/consume",
            new QuantityRequest { Quantity = 2 })).StatusCode);

        // اتمام کار -> صف QC و فاکتور قبل از QC ممنوع
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Done })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/invoice",
            new CreateInvoiceRequest())).StatusCode);

        // QC و فاکتور: 500,000 + 2*1,850,000 = 4,200,000 با مالیات ۱۰٪ = 4,620,000
        Assert.Equal(HttpStatusCode.Created, (await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/qc",
            new SubmitQcRequest { InspectorName = "تست", Approved = true, Checklist = new() { ["تست رانندگی"] = true } })).StatusCode);
        var invoiceRes = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/invoice",
            new CreateInvoiceRequest { Discount = 0, TaxPercent = 10 });
        Assert.Equal(HttpStatusCode.Created, invoiceRes.StatusCode);
        var invoice = await invoiceRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.Equal(4_620_000, invoice!.GrandTotal);

        // رویدادها ثبت شده‌اند
        var logs = await _api.GetFromJsonAsync<List<AuditLogDto>>("/api/audit-logs?take=100");
        Assert.Contains(logs!, a => a.Action == "صدور فاکتور" && a.Success);
        Assert.Contains(logs!, a => a.Action == "ثبت پذیرش جدید" && a.EntityId == receptionId.ToString());
    }

    [Fact]
    public async Task StationChecklist_IsSnapshottedAndRequiredBeforeStationCompletion()
    {
        var stationName = "ایستگاه چک‌لیست " + Guid.NewGuid().ToString("N")[..8];
        var stationResponse = await _api.PostAsJsonAsync("/api/workstations", new WorkStationInput { Name = stationName });
        Assert.Equal(HttpStatusCode.Created, stationResponse.StatusCode);
        var stationId = (await stationResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var template = new WorkStationChecklistTemplateRequest
        {
            Items = new()
            {
                new() { Section = "ترمز", Title = "تست عملکرد ترمز پس از تعمیر", IsRequired = true },
                new() { Section = "نشتی", Title = "بررسی نشتی بعد از تعمیر", IsRequired = true },
                new() { Section = "نظافت", Title = "تمیزکاری موضع کار", IsRequired = false }
            }
        };
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workstations/{stationId}/checklist-template", template)).StatusCode);

        var create = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = $"{Random.Shared.Next(10, 99)} ب {Random.Shared.Next(100, 999)}-{Random.Shared.Next(10, 99)}",
            Brand = "پژو", Model = "405", OwnerFullName = "تست چک‌لیست ایستگاه",
            OwnerMobile = "09129998877", MileageKm = 50
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var receptionId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var assigned = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/workorders", new AssignWorkOrderRequest { WorkStationId = stationId });
        Assert.Equal(HttpStatusCode.Created, assigned.StatusCode);
        var workOrderId = (await assigned.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        // Editing the template after assignment does not mutate the in-progress job's snapshot.
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workstations/{stationId}/checklist-template",
            new WorkStationChecklistTemplateRequest { Items = new() { new() { Section = "تغییر یافته", Title = "نسخهٔ بعدی" } } })).StatusCode);
        var orderList = await _api.GetFromJsonAsync<List<WorkOrderDto>>($"/api/workorders?stationId={stationId}");
        var order = orderList!.Single(x => x.Id == workOrderId);
        Assert.Equal(3, order.StationChecklist.Count);
        Assert.Equal("تست عملکرد ترمز پس از تعمیر", order.StationChecklist[0].Title);

        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Received, TechnicianName = "کارشناس آزمون" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.InProgress, TechnicianName = "کارشناس آزمون" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/services",
            new AddServiceRequest { ServiceTitle = "تعمیر آزمایشی", LaborCost = 120000, DurationMinutes = 30 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Done })).StatusCode);

        var saved = await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/checklist", new UpdateWorkOrderChecklistRequest
        {
            TechnicianName = "کارشناس آزمون",
            Items = new()
            {
                new() { Id = 1, Result = WorkChecklistResult.Pass },
                new() { Id = 2, Result = WorkChecklistResult.Fail, Notes = "نیازمند تنظیم دوباره" },
                new() { Id = 3, Result = WorkChecklistResult.NotChecked }
            }
        });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var savedOrder = await saved.Content.ReadFromJsonAsync<WorkOrderDto>();
        Assert.Equal("کارشناس آزمون", savedOrder!.StationChecklist[0].CheckedBy);
        Assert.Equal(WorkChecklistResult.Fail, savedOrder.StationChecklist[1].Result);
        Assert.NotNull(savedOrder.StationChecklist[1].CheckedAt);

        using var photoForPassItem = new MultipartFormDataContent();
        var rejectedPhotoContent = new ByteArrayContent(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 });
        rejectedPhotoContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        photoForPassItem.Add(rejectedPhotoContent, "file", "evidence.png");
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.PostAsync($"/api/workorders/{workOrderId}/checklist/1/photos", photoForPassItem)).StatusCode);

        using var photoForFailItem = new MultipartFormDataContent();
        var photoContent = new ByteArrayContent(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 });
        photoContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        photoForFailItem.Add(photoContent, "file", "brake-test.png");
        var photoResponse = await _api.PostAsync($"/api/workorders/{workOrderId}/checklist/2/photos", photoForFailItem);
        Assert.Equal(HttpStatusCode.OK, photoResponse.StatusCode);
        var orderWithPhoto = await photoResponse.Content.ReadFromJsonAsync<WorkOrderDto>();
        var failItem = orderWithPhoto!.StationChecklist.Single(x => x.Id == 2);
        Assert.StartsWith("/uploads/damages/checklist-", Assert.Single(failItem.Photos));

        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Done })).StatusCode);

        var blockedQc = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/qc", new SubmitQcRequest
        { InspectorName = "کارشناس QC", Approved = true });
        Assert.Equal(HttpStatusCode.BadRequest, blockedQc.StatusCode); // station checklist must first be reviewed
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.PutAsJsonAsync($"/api/receptions/{receptionId}/status",
            new { Status = ReceptionStatus.ReadyForDelivery })).StatusCode);
        var blockedStationApproval = await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/checklist/qc-review",
            new ReviewWorkOrderChecklistRequest { InspectorName = "کارشناس QC", Approved = true });
        Assert.Equal(HttpStatusCode.BadRequest, blockedStationApproval.StatusCode); // a failed station item cannot pass QC

        var returned = await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/checklist/qc-review",
            new ReviewWorkOrderChecklistRequest { InspectorName = "کارشناس QC", Approved = false, Notes = "تنظیم ترمز و تکرار آزمایش" });
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        var returnedOrder = await returned.Content.ReadFromJsonAsync<WorkOrderDto>();
        Assert.Equal(WorkOrderStatus.Returned, returnedOrder!.Status);
        Assert.Equal(WorkOrderChecklistQcStatus.Rejected, returnedOrder.ChecklistQcStatus);
        Assert.Equal("تنظیم ترمز و تکرار آزمایش", returnedOrder.ChecklistQcReviewNote);

        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Received, TechnicianName = "کارشناس آزمون" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.InProgress, TechnicianName = "کارشناس آزمون" })).StatusCode);
        var reworked = await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/checklist", new UpdateWorkOrderChecklistRequest
        {
            TechnicianName = "کارشناس آزمون",
            Items = new()
            {
                new() { Id = 1, Result = WorkChecklistResult.Pass, Notes = "تست مجدد انجام شد" },
                new() { Id = 2, Result = WorkChecklistResult.Pass, Notes = "تنظیم و آزمایش شد" },
                new() { Id = 3, Result = WorkChecklistResult.Pass, Notes = "انجام شد" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, reworked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Done })).StatusCode);
        var stationApproval = await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/checklist/qc-review",
            new ReviewWorkOrderChecklistRequest { InspectorName = "کارشناس QC", Approved = true, Notes = "همه موارد پس از اصلاح پاس شد" });
        Assert.Equal(HttpStatusCode.OK, stationApproval.StatusCode);
        var approvedOrder = await stationApproval.Content.ReadFromJsonAsync<WorkOrderDto>();
        Assert.Equal(WorkOrderChecklistQcStatus.Approved, approvedOrder!.ChecklistQcStatus);

        Assert.Equal(HttpStatusCode.Created, (await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/qc",
            new SubmitQcRequest { InspectorName = "کارشناس QC", Approved = true })).StatusCode);
        var invoiceResponse = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/invoice", new CreateInvoiceRequest());
        Assert.Equal(HttpStatusCode.Created, invoiceResponse.StatusCode);
        var invoice = await invoiceResponse.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(invoice);
        Assert.False(invoice!.IsPaid);
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.PostAsync($"/api/receptions/{receptionId}/deliver", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsync($"/api/invoices/{invoice.Id}/payment", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsync($"/api/receptions/{receptionId}/deliver", null)).StatusCode);
        var audit = await _api.GetFromJsonAsync<List<AuditLogDto>>($"/api/workorders/{workOrderId}/checklist/history");
        Assert.Contains(audit!, x => x.Action == "ثبت نتیجهٔ چک‌لیست ایستگاه" && x.Description.Contains("تست عملکرد ترمز پس از تعمیر"));
        Assert.Contains(audit!, x => x.Action == "امضای الکترونیکی چک‌لیست پایان کار" && x.Description.Contains("SHA-256"));
        Assert.Contains(audit!, x => x.Action == "رد چک‌لیست و بازگشت کار به ایستگاه");
        Assert.Contains(audit!, x => x.Action == "تأیید چک‌لیست کار ایستگاه توسط QC");
    }

    [Fact]
    public async Task LoginWrongThenRight_AndBothAudited()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Username = "admin", Password = "wrong" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Username = "admin", Password = "Admin@123" })).StatusCode);

        var logs = await _api.GetFromJsonAsync<List<AuditLogDto>>("/api/audit-logs?username=admin");
        Assert.Contains(logs!, a => a.Action == "ورود موفق به سیستم" && a.Success);
        Assert.Contains(logs!, a => a.Action == "تلاش ناموفق برای ورود" && !a.Success);
    }
}
