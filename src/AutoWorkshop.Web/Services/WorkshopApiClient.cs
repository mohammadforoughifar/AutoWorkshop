using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;
using Totall = AutoWorkshop.Domain.TotallInventory;
using Microsoft.AspNetCore.Components.Forms;

namespace AutoWorkshop.Web.Services;

public class WorkshopApiClient(HttpClient http)
{
    public async Task<DashboardDto?> GetDashboardAsync()
        => await http.GetFromJsonAsync<DashboardDto>("api/dashboard");

    public async Task<List<ReceptionSummaryDto>> GetReceptionsAsync(string? q = null, ReceptionStatus? status = null)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q)}");
        if (status is not null) qs.Add($"status={status}");
        return await http.GetFromJsonAsync<List<ReceptionSummaryDto>>(
            "api/receptions" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    // ---------- کاربران (فاز ۲) ----------
    public async Task<UserDto?> ValidateLoginAsync(string username, string password)
    {
        var res = await http.PostAsJsonAsync("api/auth/login", new LoginRequest { Username = username, Password = password });
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<UserDto>() : null;
    }

    public async Task<List<UserDto>> GetUsersAsync()
        => await http.GetFromJsonAsync<List<UserDto>>("api/users") ?? new();

    public async Task<(bool Ok, string? Error)> CreateUserAsync(CreateUserRequest req)
    {
        var res = await http.PostAsJsonAsync("api/users", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> SetUserActiveAsync(int userId, bool active)
    {
        var res = await http.PutAsJsonAsync($"api/users/{userId}/set-active", new SetActiveRequest { IsActive = active });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> ResetUserPasswordAsync(int userId, string newPassword)
    {
        var res = await http.PostAsJsonAsync($"api/users/{userId}/reset-password", new ResetPasswordRequest { NewPassword = newPassword });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    // ---------- رویدادها (فاز ۲ - گام ۳) ----------
    public async Task<List<AuditLogDto>> GetAuditLogsAsync(string? username = null, string? q = null)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(username)) qs.Add($"username={Uri.EscapeDataString(username)}");
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q)}");
        return await http.GetFromJsonAsync<List<AuditLogDto>>(
            "api/audit-logs" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    // ---------- تعاریف، تکنسین، کسری و هشدار ----------
    public async Task<List<NamedDefDto>> GetAccompanyingItemsAsync()
        => await http.GetFromJsonAsync<List<NamedDefDto>>("api/settings/accompanying-items") ?? new();
    public async Task<(bool Ok, string? Error)> AddAccompanyingItemAsync(string name)
    {
        var res = await http.PostAsJsonAsync("api/settings/accompanying-items", new NamedDefInput { Name = name });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task ToggleAccompanyingItemAsync(int id) => await http.PutAsync($"api/settings/accompanying-items/{id}/toggle", null);

    public async Task<(bool Ok, string? Error)> CreateWorkStationAsync(WorkStationInput req)
    {
        var res = await http.PostAsJsonAsync("api/workstations", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task<(bool Ok, string? Error)> UpdateWorkStationAsync(int id, WorkStationInput req)
    {
        var res = await http.PutAsJsonAsync($"api/workstations/{id}", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task ToggleWorkStationAsync(int id) => await http.PutAsync($"api/workstations/{id}/toggle", null);

    public async Task<List<TechnicianDto>> GetTechniciansAsync(int? stationId = null)
        => await http.GetFromJsonAsync<List<TechnicianDto>>(
            $"api/technicians{(stationId is null ? "" : $"?stationId={stationId}")}") ?? new();
    public async Task<(bool Ok, string? Error)> CreateTechnicianAsync(TechnicianInput req)
    {
        var res = await http.PostAsJsonAsync("api/technicians", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task<(bool Ok, string? Error)> UpdateTechnicianAsync(int id, TechnicianInput req)
    {
        var res = await http.PutAsJsonAsync($"api/technicians/{id}", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task ToggleTechnicianAsync(int id) => await http.PutAsync($"api/technicians/{id}/toggle", null);

    public async Task<(bool Ok, string? Error, string? FileName)> UploadImageAsync(IBrowserFile file)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream(5 * 1024 * 1024);
            var fc = new StreamContent(stream);
            fc.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType);
            content.Add(fc, "file", file.Name);
            var res = await http.PostAsync("api/uploads/image", content);
            if (!res.IsSuccessStatusCode) return (false, await ReadErrorAsync(res), null);
            var body = await res.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>();
            return (true, null, body is not null && body.TryGetValue("fileName", out var f) ? f.GetString() : null);
        }
        catch (Exception ex) { return (false, ex.Message, null); }
    }

    public async Task<JsonElement?> GetMyStationAsync()
        => await http.GetFromJsonAsync<JsonElement>("api/my-station");

    public async Task<List<ShortageDto>> GetShortagesAsync(ShortageStatus? status = null)
        => await http.GetFromJsonAsync<List<ShortageDto>>(
            $"api/shortages{(status is null ? "" : $"?status={status}")}") ?? new();
    public async Task<(bool Ok, string? Error)> CreateShortageAsync(int partRequestId, int? missingQty = null)
    {
        var res = await http.PostAsJsonAsync($"api/partrequests/{partRequestId}/shortage", new CreateShortageInput { MissingQuantity = missingQty });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task<(bool Ok, string? Error)> ShortageDecisionAsync(int id, ShortageDecision decision, string? note)
    {
        var res = await http.PutAsJsonAsync($"api/shortages/{id}/decision", new ShortageDecisionInput { Decision = decision, Note = note });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task<(bool Ok, string? Error)> ShortageOrderAsync(int id, ShortageOrderInput req)
    {
        var res = await http.PutAsJsonAsync($"api/shortages/{id}/order", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task<(bool Ok, string? Error)> ShortageReceiveAsync(int id, int qty)
    {
        var res = await http.PostAsJsonAsync($"api/shortages/{id}/receive", new ShortageReceiveInput { Quantity = qty });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }
    public async Task ShortageNotifyAsync(int id) => await http.PutAsync($"api/shortages/{id}/notify-customer", null);
    /// <summary>انصراف مشتری: خرید لغو و پروندهٔ کسری بسته می‌شود.</summary>
    public async Task<(bool Ok, string? Error)> ShortageDeclineAsync(int id, string? note)
    {
        var res = await http.PutAsJsonAsync($"api/shortages/{id}/customer-decline", new ShortageDeclineInput { Note = note });
        if (res.IsSuccessStatusCode) return (true, null);
        return (false, await res.Content.ReadAsStringAsync());
    }
    /// <summary>فهرست درخواست‌های خرید بازرگانی (سفارش‌های ثبت‌شده).</summary>
    public async Task<List<ShortageDto>> GetPurchasingRequestsAsync(bool includeClosed = false)
        => await http.GetFromJsonAsync<List<ShortageDto>>($"api/purchasing/requests?includeClosed={(includeClosed ? "true" : "false")}") ?? new();
    public async Task ShortageResolveAsync(int id) => await http.PutAsync($"api/shortages/{id}/resolve", null);

    public async Task<List<NotificationDto>> GetNotificationsAsync()
        => await http.GetFromJsonAsync<List<NotificationDto>>("api/notifications") ?? new();
    public async Task MarkNotificationReadAsync(long id) => await http.PutAsync($"api/notifications/{id}/read", null);

    public static string TechPhotoSrc(string? fileName)
        => string.IsNullOrWhiteSpace(fileName) ? "" : $"/tech-photos/{fileName}";

    // ---------- گزارش‌ها (فاز ۲) ----------
    public async Task<ReportDto?> GetReportAsync(DateTime from, DateTime to)
        => await http.GetFromJsonAsync<ReportDto>(
            $"api/reports/summary?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");

    // ---------- عکس‌های آسیب (دوربین/گالری) ----------
    public async Task<(bool Ok, string? Error, string? Url)> UploadDamagePhotoAsync(IBrowserFile file, int? receptionId = null, int? markerId = null)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream(10 * 1024 * 1024);
            var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType);
            content.Add(fileContent, "file", file.Name);
            var url = receptionId is not null && markerId is not null
                ? $"api/receptions/{receptionId}/markers/{markerId}/photos"
                : "api/uploads/damage-photo";
            var res = await http.PostAsync(url, content);
            if (!res.IsSuccessStatusCode) return (false, await ReadErrorAsync(res), null);
            var body = await res.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>();
            return (true, null, body is not null && body.TryGetValue("url", out var u) ? u.GetString() : null);
        }
        catch (Exception ex) { return (false, ex.Message, null); }
    }

    public async Task<(bool Ok, string? Error, int? Id)> CreateDamageMarkerAsync(int receptionId, DamageMarkerInput input)
    {
        try
        {
            var res = await http.PostAsJsonAsync($"api/receptions/{receptionId}/markers", input);
            if (!res.IsSuccessStatusCode) return (false, await ReadErrorAsync(res), null);
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            return doc.RootElement.TryGetProperty("id", out var id) && id.TryGetInt32(out var value)
                ? (true, null, value) : (false, "شناسهٔ مارکر در پاسخ API نبود.", null);
        }
        catch (Exception ex) { return (false, ex.Message, null); }
    }

    public async Task<(byte[] Bytes, string ContentType)?> DownloadUploadAsync(string apiRelativeUrl)
    {
        var res = await http.GetAsync(apiRelativeUrl.TrimStart('/'));
        if (!res.IsSuccessStatusCode) return null;
        return (await res.Content.ReadAsByteArrayAsync(), res.Content.Headers.ContentType?.MediaType ?? "image/jpeg");
    }

    /// <summary>نشانی قابل نمایش عکس در مرورگر (از پروکسی خود وب تا به پورت API وابسته نباشد)</summary>
    public static string PhotoSrc(string? apiUrl)
    {
        if (string.IsNullOrWhiteSpace(apiUrl)) return "";
        var file = apiUrl.Split('/').Last();
        return $"/damage-photos/{file}";
    }

    // ---------- تنظیمات کاوه‌نگار و گزارش پیامک ----------
    public async Task<SmsGatewaySettingsDto?> GetSmsSettingsAsync()
        => await http.GetFromJsonAsync<SmsGatewaySettingsDto>("api/admin/sms-settings");

    public async Task<(bool Ok, string? Error, SmsGatewaySettingsDto? Settings)> SaveSmsSettingsAsync(SaveSmsGatewaySettingsRequest req)
    {
        var res = await http.PutAsJsonAsync("api/admin/sms-settings", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<SmsGatewaySettingsDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error)> TestSmsAsync(string mobile)
    {
        var res = await http.PostAsJsonAsync("api/admin/sms-settings/test", new SmsTestRequest { Mobile = mobile });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<List<SmsDeliveryLogDto>> GetSmsDeliveryLogsAsync()
        => await http.GetFromJsonAsync<List<SmsDeliveryLogDto>>("api/admin/sms-deliveries") ?? new();

    // ---------- برآورد تعمیر و امضای الکترونیکی ----------
    public async Task<RepairEstimateDto?> GetEstimateAsync(int receptionId)
    {
        var res = await http.GetAsync($"api/receptions/{receptionId}/estimate");
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<RepairEstimateDto>() : null;
    }

    public async Task<List<RepairEstimateDto>> GetEstimateHistoryAsync(int receptionId)
        => await http.GetFromJsonAsync<List<RepairEstimateDto>>($"api/receptions/{receptionId}/estimates/history") ?? new();

    public async Task<(bool Ok, string? Error, RepairEstimateDto? Estimate)> SaveEstimateAsync(int receptionId, SaveEstimateRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/receptions/{receptionId}/estimate", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<RepairEstimateDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, RepairEstimateDto? Estimate)> AttachEstimateInPersonSignatureAsync(int receptionId, EstimateInPersonSignatureRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/receptions/{receptionId}/estimate/in-person-signature", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<RepairEstimateDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, SendEstimateResult? Result)> SendEstimateAsync(int estimateId)
    {
        var res = await http.PostAsync($"api/estimates/{estimateId}/send", null);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<SendEstimateResult>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<PublicEstimateGateDto?> GetPublicEstimateGateAsync(string token)
    {
        var res = await http.GetAsync($"api/public/estimates/{Uri.EscapeDataString(token)}");
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<PublicEstimateGateDto>() : null;
    }

    public async Task<(bool Ok, string? Error, SendEstimateOtpResult? Result)> SendEstimateOtpAsync(string token)
    {
        var res = await http.PostAsync($"api/public/estimates/{Uri.EscapeDataString(token)}/otp/send", null);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<SendEstimateOtpResult>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, VerifyEstimateOtpResult? Result)> VerifyEstimateOtpAsync(string token, string code)
    {
        var res = await http.PostAsJsonAsync($"api/public/estimates/{Uri.EscapeDataString(token)}/otp/verify", new VerifyEstimateOtpRequest { Code = code });
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<VerifyEstimateOtpResult>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, PublicEstimateDto? Estimate)> RespondToEstimateAsync(string token, EstimateCustomerResponse req)
    {
        var res = await http.PostAsJsonAsync($"api/public/estimates/{Uri.EscapeDataString(token)}/response", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<PublicEstimateDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    // ---------- DVI: بازرسی، برآورد و خدمات ردشده/موکول‌شده ----------
    public async Task<DviInspectionDto?> GetDviAsync(int receptionId)
    {
        var res = await http.GetAsync($"api/receptions/{receptionId}/dvi");
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<DviInspectionDto>();
    }

    public async Task<(bool Ok, string? Error, DviInspectionDto? Inspection)> CreateDviAsync(int receptionId, CreateDviInspectionRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/receptions/{receptionId}/dvi", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<DviInspectionDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, DviInspectionDto? Inspection)> UpdateDviAsync(int inspectionId, UpdateDviInspectionRequest req)
    {
        var res = await http.PutAsJsonAsync($"api/dvi/inspections/{inspectionId}", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<DviInspectionDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, DviInspectionDto? Inspection)> UpdateDviItemAsync(int itemId, UpdateDviItemRequest req)
    {
        var res = await http.PutAsJsonAsync($"api/dvi/items/{itemId}", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<DviInspectionDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, DviInspectionDto? Inspection)> SetDviDispositionAsync(int itemId, DviDispositionRequest req)
    {
        var res = await http.PutAsJsonAsync($"api/dvi/items/{itemId}/disposition", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<DviInspectionDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, DviInspectionDto? Inspection)> AddDviEstimateLineAsync(int itemId, DviEstimateLineRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/dvi/items/{itemId}/estimate-line", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<DviInspectionDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, DviInspectionDto? Inspection)> CompleteDviAsync(int inspectionId)
    {
        var res = await http.PostAsync($"api/dvi/inspections/{inspectionId}/complete", null);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<DviInspectionDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<List<DviServiceDto>> GetDviServicesAsync(int? receptionId = null, int? vehicleId = null, DviServiceStatus? status = null)
    {
        var qs = new List<string>();
        if (receptionId is not null) qs.Add($"receptionId={receptionId}");
        if (vehicleId is not null) qs.Add($"vehicleId={vehicleId}");
        if (status is not null) qs.Add($"status={status}");
        return await http.GetFromJsonAsync<List<DviServiceDto>>("api/dvi/services" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    public async Task<DviVehicleDto?> GetVehicleDviAsync(int vehicleId)
    {
        var res = await http.GetAsync($"api/vehicles/{vehicleId}/dvi");
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<DviVehicleDto>() : null;
    }

    public async Task<(bool Ok, string? Error, int? JobId)> CreateDviServiceJobAsync(int serviceId, DviServiceJobRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/dvi/services/{serviceId}/job", req);
        if (!res.IsSuccessStatusCode) return (false, await ReadErrorAsync(res), null);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("jobId", out var id) && id.TryGetInt32(out var value)
            ? (true, null, value) : (false, "شناسهٔ کار در پاسخ API نبود.", null);
    }

    // ---------- QC و فاکتور (گام ۴) ----------
    public async Task<List<QcDto>> GetQcHistoryAsync(int receptionId)
        => await http.GetFromJsonAsync<List<QcDto>>($"api/receptions/{receptionId}/qc") ?? new();

    public async Task<(bool Ok, string? Error)> SubmitQcAsync(int receptionId, SubmitQcRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/receptions/{receptionId}/qc", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<InvoiceDto?> GetReceptionInvoiceAsync(int receptionId)
    {
        var res = await http.GetAsync($"api/receptions/{receptionId}/invoice");
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<InvoiceDto>() : null;
    }

    public async Task<InvoiceDto?> GetInvoiceAsync(int invoiceId)
    {
        var res = await http.GetAsync($"api/invoices/{invoiceId}");
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<InvoiceDto>() : null;
    }

    public async Task<List<InvoiceDto>> GetInvoicesAsync()
        => await http.GetFromJsonAsync<List<InvoiceDto>>("api/invoices") ?? new();

    /// <summary>مدل چاپ فاکتور مشتری: صورت‌کار ایستگاه‌ها + قطعات حواله‌شده.</summary>
    public async Task<InvoiceStatementDto?> GetInvoiceStatementAsync(int invoiceId)
    {
        var res = await http.GetAsync($"api/invoices/{invoiceId}/statement");
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<InvoiceStatementDto>() : null;
    }

    /// <summary>قفل کردن سند فاکتورهایی که پیش از این قابلیت صادر شده‌اند.</summary>
    public async Task<InvoiceStatementDto?> LockInvoiceStatementAsync(int invoiceId)
    {
        var res = await http.PostAsync($"api/invoices/{invoiceId}/lock", null);
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<InvoiceStatementDto>() : null;
    }

    public async Task<(bool Ok, string? Error, InvoiceDto? Invoice)> GenerateInvoiceAsync(int receptionId, CreateInvoiceRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/receptions/{receptionId}/invoice", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<InvoiceDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error)> MarkInvoicePaidAsync(int invoiceId)
    {
        var res = await http.PutAsync($"api/invoices/{invoiceId}/payment", null);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> DeliverAsync(int receptionId)
    {
        var res = await http.PostAsync($"api/receptions/{receptionId}/deliver", null);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<ReceptionDetailDto?> GetReceptionAsync(int id)
        => await http.GetFromJsonAsync<ReceptionDetailDto>($"api/receptions/{id}");

    public async Task<List<VehicleSummaryDto>> SearchVehiclesAsync(string? q = null)
        => await http.GetFromJsonAsync<List<VehicleSummaryDto>>(
            $"api/vehicles/search{(string.IsNullOrWhiteSpace(q) ? "" : $"?q={Uri.EscapeDataString(q)}")}") ?? new();

    public async Task<VehicleDetailDto?> GetVehicleAsync(int id)
        => await http.GetFromJsonAsync<VehicleDetailDto>($"api/vehicles/{id}");

    // ---------- ایستگاه‌ها (گام ۲) ----------
    public async Task<List<WorkStationDto>> GetWorkStationsAsync()
        => await http.GetFromJsonAsync<List<WorkStationDto>>("api/workstations") ?? new();

    public async Task<List<WorkStationChecklistTemplateItem>> GetWorkStationChecklistTemplateAsync(int stationId)
        => await http.GetFromJsonAsync<List<WorkStationChecklistTemplateItem>>($"api/workstations/{stationId}/checklist-template") ?? new();

    public async Task<(bool Ok, string? Error)> SaveWorkStationChecklistTemplateAsync(int stationId, WorkStationChecklistTemplateRequest request)
    {
        var response = await http.PutAsJsonAsync($"api/workstations/{stationId}/checklist-template", request);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<List<WorkOrderDto>> GetWorkOrdersAsync(int? stationId = null, int? receptionId = null)
    {
        var qs = new List<string>();
        if (stationId is not null) qs.Add($"stationId={stationId}");
        if (receptionId is not null) qs.Add($"receptionId={receptionId}");
        return await http.GetFromJsonAsync<List<WorkOrderDto>>(
            "api/workorders" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    public async Task<(bool Ok, string? Error)> AssignWorkOrderAsync(int receptionId, AssignWorkOrderRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/receptions/{receptionId}/workorders", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error, WorkOrderDto? Order)> ChangeWorkOrderStatusAsync(int workOrderId, ChangeWorkOrderStatusRequest req)
    {
        var res = await http.PutAsJsonAsync($"api/workorders/{workOrderId}/status", req);
        if (res.IsSuccessStatusCode)
            return (true, null, await res.Content.ReadFromJsonAsync<WorkOrderDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, WorkOrderDto? Order)> SaveWorkOrderChecklistAsync(int workOrderId, UpdateWorkOrderChecklistRequest req)
    {
        var res = await http.PutAsJsonAsync($"api/workorders/{workOrderId}/checklist", req);
        if (res.IsSuccessStatusCode)
            return (true, null, await res.Content.ReadFromJsonAsync<WorkOrderDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, WorkOrderDto? Order)> ReviewWorkOrderChecklistAsync(int workOrderId, ReviewWorkOrderChecklistRequest request)
    {
        var res = await http.PostAsJsonAsync($"api/workorders/{workOrderId}/checklist/qc-review", request);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<WorkOrderDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<List<AuditLogDto>> GetWorkOrderChecklistHistoryAsync(int workOrderId)
        => await http.GetFromJsonAsync<List<AuditLogDto>>($"api/workorders/{workOrderId}/checklist/history") ?? new();

    public async Task<(bool Ok, string? Error, WorkOrderDto? Order)> UploadWorkOrderChecklistPhotoAsync(int workOrderId, int itemId, IBrowserFile file)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream(10 * 1024 * 1024);
            var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType);
            content.Add(fileContent, "file", file.Name);
            var res = await http.PostAsync($"api/workorders/{workOrderId}/checklist/{itemId}/photos", content);
            if (!res.IsSuccessStatusCode) return (false, await ReadErrorAsync(res), null);
            return (true, null, await res.Content.ReadFromJsonAsync<WorkOrderDto>());
        }
        catch (Exception ex) { return (false, ex.Message, null); }
    }

    public async Task<(bool Ok, string? Error)> AddServiceAsync(int workOrderId, AddServiceRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/workorders/{workOrderId}/services", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    /// <summary>ویرایش خدمتی که تکنسین در ایستگاه ثبت کرده است.</summary>
    public async Task<(bool Ok, string? Error)> UpdateServiceAsync(int workOrderId, int serviceId, AddServiceRequest req)
    {
        var res = await http.PutAsJsonAsync($"api/workorders/{workOrderId}/services/{serviceId}", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    /// <summary>حذف خدمت ثبت‌شده در ایستگاه (خطوط Job View فقط از این خدمت جدا می‌شوند).</summary>
    public async Task<(bool Ok, string? Error)> DeleteServiceAsync(int workOrderId, int serviceId)
    {
        var res = await http.DeleteAsync($"api/workorders/{workOrderId}/services/{serviceId}");
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    // ---------- کاتالوگ ماژول انبار توتالِ موازی ----------
    public async Task<List<Totall.ProductCategoryDto>> GetTotallCategoriesAsync(bool activeOnly = false)
        => await GetJsonAsync<List<Totall.ProductCategoryDto>>(
            $"api/totall-inventory/categories?activeOnly={activeOnly.ToString().ToLowerInvariant()}");

    public async Task<(bool Ok, string? Error, int Id)> SaveTotallCategoryAsync(Totall.ProductCategoryInput input)
    {
        var response = await http.PostAsJsonAsync("api/totall-inventory/categories", input);
        return response.IsSuccessStatusCode
            ? (true, null, await response.Content.ReadFromJsonAsync<int>())
            : (false, await ReadErrorAsync(response), 0);
    }

    public async Task<(bool Ok, string? Error)> DeleteTotallCategoryAsync(int id)
    {
        var response = await http.DeleteAsync($"api/totall-inventory/categories/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<List<Totall.ProductAttributeDto>> GetTotallAttributesAsync(bool activeOnly = false, int? categoryId = null)
    {
        var qs = new List<string>();
        if (activeOnly) qs.Add("activeOnly=true");
        if (categoryId is > 0) qs.Add($"categoryId={categoryId}");
        return await GetJsonAsync<List<Totall.ProductAttributeDto>>(
            "api/totall-inventory/attributes" + (qs.Count > 0 ? "?" + string.Join("&", qs) : ""));
    }

    public async Task<(bool Ok, string? Error, Totall.ProductAttributeDto? Attribute)> SaveTotallAttributeAsync(Totall.ProductAttributeInput input)
    {
        var response = await http.PostAsJsonAsync("api/totall-inventory/attributes", input);
        return response.IsSuccessStatusCode
            ? (true, null, await response.Content.ReadFromJsonAsync<Totall.ProductAttributeDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool Ok, string? Error)> DeleteTotallAttributeAsync(int id)
    {
        var response = await http.DeleteAsync($"api/totall-inventory/attributes/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<List<Totall.WarehouseDto>> GetTotallWarehousesAsync(bool activeOnly = false)
        => await GetJsonAsync<List<Totall.WarehouseDto>>($"api/totall-inventory/warehouses?activeOnly={activeOnly.ToString().ToLowerInvariant()}");

    public async Task<(bool Ok, string? Error, int Id)> SaveTotallWarehouseAsync(Totall.WarehouseInput input)
    {
        var response = await http.PostAsJsonAsync("api/totall-inventory/warehouses", input);
        return response.IsSuccessStatusCode ? (true, null, await response.Content.ReadFromJsonAsync<int>())
            : (false, await ReadErrorAsync(response), 0);
    }

    public async Task<(bool Ok, string? Error)> DeleteTotallWarehouseAsync(int id)
    {
        var response = await http.DeleteAsync($"api/totall-inventory/warehouses/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<List<Totall.ProductDto>> GetTotallProductsAsync(string? search = null, int? categoryId = null, int? warehouseId = null, bool below = false, bool activeOnly = false)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(search)) qs.Add($"search={Uri.EscapeDataString(search)}");
        if (categoryId is > 0) qs.Add($"categoryId={categoryId}");
        if (warehouseId is > 0) qs.Add($"warehouseId={warehouseId}");
        if (below) qs.Add("below=true");
        if (activeOnly) qs.Add("activeOnly=true");
        return await GetJsonAsync<List<Totall.ProductDto>>("api/totall-inventory/products" + (qs.Count > 0 ? "?" + string.Join("&", qs) : ""));
    }

    public async Task<Totall.ProductPageResult> GetTotallProductsPageAsync(string? search = null, int? categoryId = null,
        int? warehouseId = null, int skip = 0, int take = 25)
    {
        var qs = new List<string> { $"skip={Math.Max(0, skip)}", $"take={Math.Clamp(take, 1, 100)}" };
        if (!string.IsNullOrWhiteSpace(search)) qs.Add($"search={Uri.EscapeDataString(search)}");
        if (categoryId is > 0) qs.Add($"categoryId={categoryId}");
        if (warehouseId is > 0) qs.Add($"warehouseId={warehouseId}");
        return await GetJsonAsync<Totall.ProductPageResult>("api/totall-inventory/products/paged?" + string.Join("&", qs));
    }

    /// <summary>بررسی ساختار جدول‌های انبار توتال روی دیتابیس فعلی (جدول/ستون غایب = علت خطای ۵۰۰).</summary>
    public async Task<InventoryDiagnosticsDto> GetTotallDiagnosticsAsync()
        => await GetJsonAsync<InventoryDiagnosticsDto>("api/totall-inventory/diagnostics");

    public async Task<Totall.TotallProductUnificationDryRunDto> GetTotallProductUnificationDryRunAsync()
        => await GetJsonAsync<Totall.TotallProductUnificationDryRunDto>("api/totall-inventory/unification/dry-run");

    public async Task<Totall.ProductDto?> GetTotallProductAsync(int id)
        => await GetJsonOrNullAsync<Totall.ProductDto>($"api/totall-inventory/products/{id}");

    public async Task<(bool Ok, string? Error, Totall.ProductDto? Product)> SaveTotallProductAsync(Totall.ProductInput input)
    {
        var response = await http.PostAsJsonAsync("api/totall-inventory/products", input);
        return response.IsSuccessStatusCode ? (true, null, await response.Content.ReadFromJsonAsync<Totall.ProductDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    /// <summary>جانشین‌ها/کالاهای سازگار برای کالایی که موجودی کافی ندارد.</summary>
    public async Task<Totall.ProductAlternativesResult?> GetTotallProductAlternativesAsync(int productId, int? warehouseId = null)
        => await GetJsonOrNullAsync<Totall.ProductAlternativesResult>(
            $"api/totall-inventory/products/{productId}/alternatives" + (warehouseId is > 0 ? $"?warehouseId={warehouseId}" : ""));

    /// <summary>تغییر قطعهٔ درخواست به کالای جانشین انتخاب‌شده توسط انباردار.</summary>
    public async Task<(bool Ok, string? Error)> SubstitutePartRequestAsync(int requestId, int productId)
    {
        var response = await http.PutAsJsonAsync($"api/partrequests/{requestId}/substitute", new { ProductId = productId });
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error)> DeleteTotallProductAsync(int id)
    {
        var response = await http.DeleteAsync($"api/totall-inventory/products/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    // ---------- ورود/خروجی اکسل «تعریف کالا» ----------
    /// <summary>نمونهٔ اکسل ورود کالا (سرصفحه + سطرهای نمونه + شیت راهنما).</summary>
    public async Task<(byte[] Bytes, string FileName)?> GetTotallProductsExcelTemplateAsync()
        => await DownloadFileAsync("api/totall-inventory/products/excel/template");

    /// <summary>خروجی اکسل از کل کالاها.</summary>
    public async Task<(byte[] Bytes, string FileName)?> ExportTotallProductsExcelAsync()
        => await DownloadFileAsync("api/totall-inventory/products/excel/export");

    /// <summary>ورود دسته‌ای کالا از فایل اکسل؛ dryRun یعنی پیش‌نمایش بدون ذخیره.</summary>
    public async Task<(bool Ok, string? Error, Totall.ProductExcelImportResultDto? Result)> ImportTotallProductsExcelAsync(
        IBrowserFile file, bool dryRun = false)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream(20 * 1024 * 1024);
            var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            content.Add(fileContent, "file", file.Name);
            content.Add(new StringContent(dryRun ? "true" : "false"), "dryRun");
            var response = await http.PostAsync("api/totall-inventory/products/excel/import", content);
            return response.IsSuccessStatusCode
                ? (true, null, await response.Content.ReadFromJsonAsync<Totall.ProductExcelImportResultDto>())
                : (false, await ReadErrorAsync(response), null);
        }
        catch (Exception ex) { return (false, ex.Message, null); }
    }

    private async Task<(byte[] Bytes, string FileName)?> DownloadFileAsync(string url)
    {
        var response = await http.GetAsync(url);
        if (!response.IsSuccessStatusCode) return null;
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                       ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                       ?? "export.xlsx";
        return (bytes, fileName);
    }

    /// <summary>بازتاب دادن همهٔ کالاهای ERP به کاتالوگ قطعات تعمیرگاه (درخواست ایستگاه و بقیهٔ بخش‌ها).</summary>
    public async Task<(bool Ok, string? Error, Totall.ErpCatalogSyncResultDto? Result)> SyncErpProductsToWorkshopAsync()
    {
        var response = await http.PostAsync("api/totall-inventory/products/sync-to-workshop", null);
        return response.IsSuccessStatusCode
            ? (true, null, await response.Content.ReadFromJsonAsync<Totall.ErpCatalogSyncResultDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    // ---------- اسناد ماژول انبار توتال ----------
    public async Task<List<Totall.TotallPartyDto>> GetTotallPartiesAsync(Totall.TotallPartyType? type = null, bool activeOnly = false)
    {
        var qs = new List<string>(); if (type.HasValue) qs.Add($"type={(int)type.Value}"); if (activeOnly) qs.Add("activeOnly=true");
        return await GetJsonAsync<List<Totall.TotallPartyDto>>("api/totall-inventory/parties" + (qs.Count > 0 ? "?" + string.Join("&", qs) : ""));
    }

    public async Task<(bool Ok, string? Error, Totall.TotallPartyDto? Party)> SaveTotallPartyAsync(Totall.TotallPartyInput input)
    {
        var response = await http.PostAsJsonAsync("api/totall-inventory/parties", input);
        return response.IsSuccessStatusCode ? (true, null, await response.Content.ReadFromJsonAsync<Totall.TotallPartyDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool Ok, string? Error)> DeleteTotallPartyAsync(int id)
    {
        var response=await http.DeleteAsync($"api/totall-inventory/parties/{id}");
        return response.IsSuccessStatusCode ? (true,null) : (false,await ReadErrorAsync(response));
    }

    public async Task<Totall.WarehousingSettingsDto> GetTotallSettingsAsync()
        => await GetJsonAsync<Totall.WarehousingSettingsDto>("api/totall-inventory/settings");

    public async Task<(bool Ok, string? Error, Totall.WarehousingSettingsDto? Settings)> SaveTotallSettingsAsync(Totall.WarehousingSettingsInput input)
    {
        var response = await http.PutAsJsonAsync("api/totall-inventory/settings", input);
        return response.IsSuccessStatusCode ? (true, null, await response.Content.ReadFromJsonAsync<Totall.WarehousingSettingsDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<Totall.TotallInvStockPage> GetTotallStocksAsync(int? warehouseId = null, int? categoryId = null,
        string? search = null, bool belowOnly = false, int page = 1, int pageSize = 50)
    {
        var qs = new List<string> { $"page={page}", $"pageSize={pageSize}", $"belowOnly={belowOnly.ToString().ToLowerInvariant()}" };
        if (warehouseId is > 0) qs.Add($"warehouseId={warehouseId}");
        if (categoryId is > 0) qs.Add($"categoryId={categoryId}");
        if (!string.IsNullOrWhiteSpace(search)) qs.Add($"search={Uri.EscapeDataString(search)}");
        return await GetJsonAsync<Totall.TotallInvStockPage>("api/totall-inventory/stocks?" + string.Join("&", qs));
    }

    /// <summary>
    /// موجودی همهٔ کالاها در یک انبار (ProductId → Quantity). نقطهٔ پایان صفحه‌بندی دارد،
    /// پس تا تمام‌شدن صفحه‌ها خوانده می‌شود تا فهرست کالاهای انبار کامل باشد.
    /// </summary>
    public async Task<Dictionary<int, decimal>> GetTotallWarehouseStockAsync(int warehouseId)
    {
        var map = new Dictionary<int, decimal>();
        if (warehouseId <= 0) return map;
        const int size = 200;
        for (var page = 1; page <= 50; page++)
        {
            var result = await GetTotallStocksAsync(warehouseId, page: page, pageSize: size);
            foreach (var row in result.Items) map[row.ProductId] = row.Quantity;
            if (result.Items.Count < size || page * size >= result.TotalCount) break;
        }
        return map;
    }

    public async Task<Totall.TotallInvKardexResult?> GetTotallKardexAsync(int productId, int? warehouseId = null, DateTime? from = null, DateTime? to = null)
    {
        var qs = new List<string> { $"productId={productId}" };
        if (warehouseId is > 0) qs.Add($"warehouseId={warehouseId}");
        if (from.HasValue) qs.Add($"from={from.Value:yyyy-MM-dd}");
        if (to.HasValue) qs.Add($"to={to.Value:yyyy-MM-dd}");
        return await GetJsonOrNullAsync<Totall.TotallInvKardexResult>("api/totall-inventory/kardex?" + string.Join("&", qs));
    }

    public async Task<List<Totall.InvDocTypeDto>> GetTotallDocTypesAsync(bool activeOnly = false)
        => await GetJsonAsync<List<Totall.InvDocTypeDto>>($"api/totall-inventory/document-types?activeOnly={activeOnly.ToString().ToLowerInvariant()}");

    public async Task<(bool Ok, string? Error, Totall.InvDocTypeDto? Type)> SaveTotallDocTypeAsync(Totall.InvDocTypeInput input)
    {
        var response = await http.PostAsJsonAsync("api/totall-inventory/document-types", input);
        return response.IsSuccessStatusCode ? (true, null, await response.Content.ReadFromJsonAsync<Totall.InvDocTypeDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool Ok, string? Error)> DeleteTotallDocTypeAsync(int id)
    {
        var response = await http.DeleteAsync($"api/totall-inventory/document-types/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<Totall.InvDocPageResult> GetTotallDocumentsAsync(Totall.StockNature? nature = null, int? docTypeId = null,
        int? warehouseId = null, Totall.InvDocStatus? status = null, string? search = null, int page = 1, int pageSize = 30)
    {
        var qs = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (nature.HasValue) qs.Add($"nature={(int)nature.Value}");
        if (docTypeId is > 0) qs.Add($"docTypeId={docTypeId}");
        if (warehouseId is > 0) qs.Add($"warehouseId={warehouseId}");
        if (status.HasValue) qs.Add($"status={(int)status.Value}");
        if (!string.IsNullOrWhiteSpace(search)) qs.Add($"search={Uri.EscapeDataString(search)}");
        return await GetJsonAsync<Totall.InvDocPageResult>("api/totall-inventory/documents?" + string.Join("&", qs));
    }

    public async Task<Totall.InvDocDto?> GetTotallDocumentAsync(int id)
        => await GetJsonOrNullAsync<Totall.InvDocDto>($"api/totall-inventory/documents/{id}");

    public async Task<(bool Ok, string? Error, Totall.InvDocDto? Document)> SaveTotallDocumentAsync(Totall.InvDocInput input)
    {
        var response = await http.PostAsJsonAsync("api/totall-inventory/documents", input);
        return response.IsSuccessStatusCode ? (true, null, await response.Content.ReadFromJsonAsync<Totall.InvDocDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool Ok, string? Error)> DeleteTotallDocumentAsync(int id)
    {
        var response = await http.DeleteAsync($"api/totall-inventory/documents/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error, Totall.InvDocDto? Document)> RunTotallDocumentActionAsync(int id, string action)
    {
        var response = await http.PostAsync($"api/totall-inventory/documents/{id}/{action}", null);
        return response.IsSuccessStatusCode ? (true, null, await response.Content.ReadFromJsonAsync<Totall.InvDocDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    // ---------- تعاریف و عملیات انبار ----------
    public async Task<List<InventoryProductAttributeDto>> GetInventoryProductAttributesAsync(bool activeOnly = false, int? categoryId = null)
    {
        var qs = new List<string>();
        if (activeOnly) qs.Add("activeOnly=true");
        if (categoryId is > 0) qs.Add($"categoryId={categoryId.Value}");
        return await http.GetFromJsonAsync<List<InventoryProductAttributeDto>>(
            "api/inventory/product-attributes" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    public async Task<List<InventoryProductAttributeValueDto>> GetInventoryPartAttributeValuesAsync(int partId, int? categoryId = null)
    {
        var path = $"api/inventory/parts/{partId}/attributes" + (categoryId.HasValue ? $"?categoryId={categoryId.Value}" : "");
        return await http.GetFromJsonAsync<List<InventoryProductAttributeValueDto>>(path) ?? new();
    }

    public async Task<(bool Ok, string? Error, InventoryProductAttributeDto? Attribute)> SaveInventoryProductAttributeAsync(InventoryProductAttributeInput input)
    {
        var response = await http.PostAsJsonAsync("api/inventory/product-attributes", input);
        return response.IsSuccessStatusCode
            ? (true, null, await response.Content.ReadFromJsonAsync<InventoryProductAttributeDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool Ok, string? Error)> DeleteInventoryProductAttributeAsync(int id)
    {
        var response = await http.DeleteAsync($"api/inventory/product-attributes/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<List<InventoryWarehouseDto>> GetInventoryWarehousesAsync()
        => await http.GetFromJsonAsync<List<InventoryWarehouseDto>>("api/inventory/warehouses") ?? new();

    public async Task<List<InventoryCategoryDto>> GetInventoryCategoriesAsync()
        => await http.GetFromJsonAsync<List<InventoryCategoryDto>>("api/inventory/categories") ?? new();

    public async Task<List<InventoryCategoryDto>> GetInventoryCategoryTreeAsync(bool activeOnly = false)
        => await http.GetFromJsonAsync<List<InventoryCategoryDto>>($"api/inventory/categories/tree?activeOnly={activeOnly.ToString().ToLowerInvariant()}") ?? new();

    public async Task<(bool Ok, string? Error)> UpdateInventoryCategoryAsync(int id, PartCategoryInput input)
    {
        var response = await http.PutAsJsonAsync($"api/inventory/categories/{id}", input);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error)> DeleteInventoryCategoryAsync(int id)
    {
        var response = await http.DeleteAsync($"api/inventory/categories/{id}");
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error)> MoveInventoryCategoryAsync(int id, InventoryCategoryMoveInput input)
    {
        var response = await http.PostAsJsonAsync($"api/inventory/categories/{id}/move", input);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error)> SetInventoryCategoryActiveAsync(int id, bool isActive)
    {
        var response = await http.PutAsync($"api/inventory/categories/{id}/active?isActive={isActive.ToString().ToLowerInvariant()}", null);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<List<InventoryDocumentTypeDto>> GetInventoryDocumentTypesAsync()
        => await http.GetFromJsonAsync<List<InventoryDocumentTypeDto>>("api/inventory/document-types") ?? new();

    public async Task<List<InventoryStockDto>> GetInventoryStocksAsync()
        => await http.GetFromJsonAsync<List<InventoryStockDto>>("api/inventory/stocks") ?? new();

    public async Task<InventoryStockReportDto?> GetInventoryStockReportAsync(
        int? warehouseId, int? categoryId, string? query, bool lowStockOnly, int page, int pageSize)
    {
        var parts = new List<string> { $"page={page}", $"pageSize={pageSize}", $"lowStockOnly={lowStockOnly.ToString().ToLowerInvariant()}" };
        if (warehouseId.HasValue) parts.Add($"warehouseId={warehouseId.Value}");
        if (categoryId.HasValue) parts.Add($"categoryId={categoryId.Value}");
        if (!string.IsNullOrWhiteSpace(query)) parts.Add($"q={Uri.EscapeDataString(query.Trim())}");
        return await GetJsonOrNullAsync<InventoryStockReportDto>($"api/inventory/stock-report?{string.Join("&", parts)}");
    }

    public async Task<InventoryKardexReportDto?> GetInventoryKardexAsync(int partId, int warehouseId, DateOnly? fromDate, DateOnly? toDate)
    {
        var query = $"partId={partId}&warehouseId={warehouseId}";
        if (fromDate.HasValue) query += $"&fromDate={fromDate.Value:yyyy-MM-dd}";
        if (toDate.HasValue) query += $"&toDate={toDate.Value:yyyy-MM-dd}";
        return await GetJsonOrNullAsync<InventoryKardexReportDto>($"api/inventory/kardex?{query}");
    }

    public async Task<(InventoryValuationRebuildResultDto? Result, string? Error)> RebuildInventoryValuationAsync(bool apply)
    {
        var response = await http.PostAsJsonAsync("api/inventory/valuation/rebuild", new InventoryValuationRebuildInput { Apply = apply });
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonAsync<InventoryValuationRebuildResultDto>(), null);
        return (null, await ReadErrorAsync(response));
    }

    public async Task<InventoryReconciliationReportDto?> GetInventoryReconciliationAsync()
        => await GetJsonOrNullAsync<InventoryReconciliationReportDto>("api/inventory/reconciliation");

    public async Task<InventoryCutoverReadinessDto?> GetInventoryCutoverReadinessAsync()
        => await GetJsonOrNullAsync<InventoryCutoverReadinessDto>("api/inventory/cutover-readiness");

    public async Task<(bool Ok, string? Error)> ReviewOpeningValuationAsync(int partId, int warehouseId, decimal unitCost)
    {
        var response = await http.PutAsJsonAsync($"api/inventory/stocks/{partId}/{warehouseId}/opening-valuation", new InventoryOpeningValuationInput { UnitCost = unitCost });
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<List<InventoryDocumentDto>> GetInventoryDocumentsAsync(InventoryDocumentStatus? status = null)
    {
        var path = "api/inventory/documents" + (status.HasValue ? $"?status={status.Value}" : "");
        return await http.GetFromJsonAsync<List<InventoryDocumentDto>>(path) ?? new();
    }

    public async Task<(bool Ok, string? Error, InventoryDocumentDto? Document)> CreateInventoryDocumentAsync(InventoryDocumentInput input)
    {
        var response = await http.PostAsJsonAsync("api/inventory/documents", input);
        return response.IsSuccessStatusCode
            ? (true, null, await response.Content.ReadFromJsonAsync<InventoryDocumentDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool Ok, string? Error)> PostInventoryDocumentAsync(int id)
    {
        var response = await http.PostAsync($"api/inventory/documents/{id}/post", null);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error)> VoidInventoryDocumentAsync(int id)
    {
        var response = await http.PutAsync($"api/inventory/documents/{id}/void", null);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error, InventoryDocumentDto? Document)> ReverseInventoryDocumentAsync(int id, string reason)
    {
        var response = await http.PostAsJsonAsync($"api/inventory/documents/{id}/reverse", new InventoryDocumentReversalInput { Reason = reason });
        return response.IsSuccessStatusCode
            ? (true, null, await response.Content.ReadFromJsonAsync<InventoryDocumentDto>())
            : (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool Ok, string? Error)> CreateInventoryWarehouseAsync(WarehouseInput input)
    {
        var response = await http.PostAsJsonAsync("api/inventory/warehouses", input);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    public async Task<(bool Ok, string? Error)> CreateInventoryCategoryAsync(PartCategoryInput input)
    {
        var response = await http.PostAsJsonAsync("api/inventory/categories", input);
        return response.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(response));
    }

    // ---------- انبار (گام ۳) ----------
    public async Task<List<PartDto>> GetPartsAsync(string? q = null, string? category = null)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q)}");
        if (!string.IsNullOrWhiteSpace(category)) qs.Add($"category={Uri.EscapeDataString(category)}");
        return await http.GetFromJsonAsync<List<PartDto>>("api/parts" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    public async Task<(bool Ok, string? Error)> UpdatePartAsync(int partId, PartInput req)
    {
        var res = await http.PutAsJsonAsync($"api/parts/{partId}", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<PartRequestDetailDto?> GetPartRequestDetailAsync(int id)
        => await http.GetFromJsonAsync<PartRequestDetailDto>($"api/partrequests/{id}");

    public async Task<(bool Ok, string? Error)> CreatePartAsync(PartInput req)
    {
        var res = await http.PostAsJsonAsync("api/parts", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> AdjustStockAsync(int partId, StockAdjustmentRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/parts/{partId}/stock-adjustment", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<List<InventoryTransactionDto>> GetTransactionsAsync(int partId)
        => await http.GetFromJsonAsync<List<InventoryTransactionDto>>($"api/parts/{partId}/transactions") ?? new();

    public async Task<List<PartRequestDto>> GetPartRequestsAsync(
        PartRequestStatus? status = null, int? workOrderId = null, int? stationId = null, string? q = null)
    {
        var qs = new List<string>();
        if (status is not null) qs.Add($"status={status}");
        if (workOrderId is not null) qs.Add($"workOrderId={workOrderId}");
        if (stationId is not null) qs.Add($"stationId={stationId}");
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q)}");
        return await http.GetFromJsonAsync<List<PartRequestDto>>(
            "api/partrequests" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    public async Task<PartRequestSummaryDto> GetPartRequestSummaryAsync()
        => await http.GetFromJsonAsync<PartRequestSummaryDto>("api/partrequests/summary") ?? new();

    public async Task<(bool Ok, string? Error)> CreatePartRequestAsync(int workOrderId, CreatePartRequestInput req)
    {
        var res = await http.PostAsJsonAsync($"api/workorders/{workOrderId}/partrequests", req);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> CancelPartRequestAsync(int id)
    {
        var res = await http.PutAsync($"api/partrequests/{id}/cancel", null);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> DecidePartRequestAsync(int id, bool approve, string? note)
    {
        var res = await http.PutAsJsonAsync($"api/partrequests/{id}/decision", new WarehouseDecisionRequest { Approve = approve, Note = note });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> DeliverPartRequestAsync(int id, PartRequestDeliveryInput input)
    {
        var res = await http.PutAsJsonAsync($"api/partrequests/{id}/deliver", input);
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error, PartRequestTotallIssueResultDto? Result)> DeliverPartRequestToTotallAsync(int id, PartRequestDeliveryInput input)
    {
        var res = await http.PutAsJsonAsync($"api/partrequests/{id}/totall-delivery", input);
        if (!res.IsSuccessStatusCode) return (false, await ReadErrorAsync(res), null);
        return (true, null, await res.Content.ReadFromJsonAsync<PartRequestTotallIssueResultDto>());
    }

    public async Task<(bool Ok, string? Error)> ConsumePartRequestAsync(int id, int qty)
    {
        var res = await http.PostAsJsonAsync($"api/partrequests/{id}/consume", new QuantityRequest { Quantity = qty });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    public async Task<(bool Ok, string? Error)> ReturnPartRequestAsync(int id, int qty)
    {
        var res = await http.PostAsJsonAsync($"api/partrequests/{id}/return", new QuantityRequest { Quantity = qty });
        return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
    }

    // ---------- Job View، سود هر کار و کارهای موکول‌شده ----------
    public async Task<List<WorkshopJobDto>> GetJobsAsync(WorkshopJobStatus? status = null, int? receptionId = null, string? q = null)
    {
        var qs = new List<string>();
        if (status is not null) qs.Add($"status={status}");
        if (receptionId is not null) qs.Add($"receptionId={receptionId}");
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q)}");
        return await http.GetFromJsonAsync<List<WorkshopJobDto>>(
            "api/jobs" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "")) ?? new();
    }

    public async Task<WorkshopJobSummaryDto> GetJobSummaryAsync()
        => await http.GetFromJsonAsync<WorkshopJobSummaryDto>("api/jobs/summary") ?? new();

    public async Task<WorkshopJobDto?> GetJobAsync(int id)
        => await http.GetFromJsonAsync<WorkshopJobDto>($"api/jobs/{id}");

    public async Task<(bool Ok, string? Error, WorkshopJobDto? Job)> CreateJobAsync(CreateWorkshopJobRequest req)
    {
        var res = await http.PostAsJsonAsync("api/jobs", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<WorkshopJobDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, WorkshopJobDto? Job)> UpdateJobAsync(int id, UpdateWorkshopJobRequest req)
    {
        var res = await http.PutAsJsonAsync($"api/jobs/{id}", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<WorkshopJobDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, WorkshopJobDto? Job)> DeferJobAsync(int id, string? reason)
    {
        var res = await http.PutAsJsonAsync($"api/jobs/{id}/defer", new DeferWorkshopJobRequest { Reason = reason });
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<WorkshopJobDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, TransferWorkshopJobResult? Result)> TransferJobAsync(int id, TransferWorkshopJobRequest req)
    {
        var res = await http.PostAsJsonAsync($"api/jobs/{id}/transfer", req);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<TransferWorkshopJobResult>());
        return (false, await ReadErrorAsync(res), null);
    }

    public async Task<(bool Ok, string? Error, WorkshopJobDto? Job)> SyncJobActualsAsync(int id)
    {
        var res = await http.PostAsync($"api/jobs/{id}/sync-actuals", null);
        if (res.IsSuccessStatusCode) return (true, null, await res.Content.ReadFromJsonAsync<WorkshopJobDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    // ---------- مدیریت نوبت‌های Portal برای Admin / Receptionist ----------
    public async Task<List<PortalAppointmentDto>> GetAppointmentsAsync()
        => await http.GetFromJsonAsync<List<PortalAppointmentDto>>("api/appointments") ?? new();

    public async Task<(bool Ok, string? Error, PortalAppointmentDto? Appointment)> SetAppointmentStatusAsync(
        int id, AppointmentStatus status)
    {
        var res = await http.PutAsJsonAsync($"api/appointments/{id}/status", new SetAppointmentStatusRequest { Status = status });
        if (res.IsSuccessStatusCode)
            return (true, null, await res.Content.ReadFromJsonAsync<PortalAppointmentDto>());
        return (false, await ReadErrorAsync(res), null);
    }

    /// <summary>درخواست Portal فقط از وب سرور و با توکن کوکی HttpOnly به API فرستاده می‌شود.</summary>
    public async Task<HttpResponseMessage> SendPortalAsync(
        HttpMethod method, string relativeUrl, object? body, string? sessionToken)
    {
        using var request = new HttpRequestMessage(method, relativeUrl);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (!string.IsNullOrWhiteSpace(sessionToken))
            request.Headers.Add(CustomerPortalDefaults.SessionHeaderName, sessionToken);
        return await http.SendAsync(request);
    }

    public async Task<(bool Ok, string? Error, int? Id)> CreateReceptionAsync(CreateReceptionRequest req)
    {
        var res = await http.PostAsJsonAsync("api/receptions", req);
        if (res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>();
            return (true, null, body is not null && body.TryGetValue("id", out var v) ? v.GetInt32() : null);
        }
        return (false, await ReadErrorAsync(res), null);
    }

    /// <summary>
    /// متن خطای API را خوانا برمی‌گرداند. بدنهٔ خطا معمولاً JSON است ({"message":"…"}) و نباید
    /// خام در UI دیده شود؛ در صورت وجود، پیام خوانا استخراج و در غیر این صورت متن خام برگردانده می‌شود.
    /// </summary>
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (!string.IsNullOrWhiteSpace(body))
        {
            var trimmed = body.TrimStart();
            if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
            {
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        var message = FirstText(doc.RootElement, "message");
                        var detail = FirstText(doc.RootElement, "detail");
                        if (message is not null)
                            return detail is not null && !string.Equals(detail, message, StringComparison.Ordinal)
                                ? message + " — جزئیات: " + detail
                                : message;
                        if (detail is not null) return detail;

                        if (doc.RootElement.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                        {
                            var parts = new List<string>();
                            foreach (var field in errors.EnumerateObject())
                            {
                                if (field.Value.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (var item in field.Value.EnumerateArray())
                                    {
                                        var text = item.ValueKind == JsonValueKind.String ? item.GetString() : item.ToString();
                                        if (!string.IsNullOrWhiteSpace(text)) parts.Add(text!);
                                    }
                                }
                                else if (field.Value.ValueKind == JsonValueKind.String)
                                {
                                    var text = field.Value.GetString();
                                    if (!string.IsNullOrWhiteSpace(text)) parts.Add(text!);
                                }
                            }
                            if (parts.Count > 0) return string.Join(" · ", parts);
                        }

                        var title = FirstText(doc.RootElement, "title");
                        if (title is not null) return title;
                    }
                }
                catch (JsonException) { /* بدنهٔ JSON معتبر نیست؛ متن خام نمایش داده می‌شود */ }
            }
            if (trimmed.StartsWith('<'))
                return $"خطای سرور (کد {(int)response.StatusCode}). جزئیات فنی در لاگ سرور ثبت شد.";
            return body.Length > 500 ? body[..500] + "…" : body;
        }
        return $"خطای سرور (کد {(int)response.StatusCode})؛ لطفاً دوباره تلاش کنید.";
    }

    private static string? FirstText(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value)
           && value.ValueKind == JsonValueKind.String
           && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;

    /// <summary>
    /// GET با پیام خطای خوانا: اگر API خطا بدهد، متن پیام سرور (به‌جای «Response status code does not indicate success…»)
    /// همراه با آدرس درخواست پرتاب می‌شود تا صفحه علت واقعی را نشان دهد.
    /// </summary>
    private async Task<T> GetJsonAsync<T>(string url) where T : class, new()
        => await GetJsonOrNullAsync<T>(url) ?? new T();

    /// <summary>مثل GetJsonAsync ولی 404 را null برمی‌گرداند؛ خطای شبکه هم پیام فارسی می‌گیرد.</summary>
    private async Task<T?> GetJsonOrNullAsync<T>(string url) where T : class
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Net.Sockets.SocketException)
        {
            throw new InvalidOperationException(
                $"ارتباط با سرور برای «{url}» برقرار نشد. مطمئن شوید API در حال اجراست (‏/api/health). جزئیات: {ex.Message}", ex);
        }
        if ((int)response.StatusCode == 404) return null;
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"دریافت «{url}» ناموفق بود: {await ReadErrorAsync(response)}");
        return await response.Content.ReadFromJsonAsync<T>();
    }
}

public static class Labels
{
    public static string Status(ReceptionStatus s) => s switch
    {
        ReceptionStatus.Received => "پذیرش‌شده",
        ReceptionStatus.InProgress => "در حال تعمیر",
        ReceptionStatus.QualityControl => "کنترل کیفیت",
        ReceptionStatus.ReadyForDelivery => "آماده تحویل",
        ReceptionStatus.Delivered => "تحویل‌شده",
        ReceptionStatus.Cancelled => "لغوشده",
        ReceptionStatus.WaitingForPart => "در انتظار قطعه",
        ReceptionStatus.ReleasedPendingPart => "ترخیص موقت (کسری قطعه)",
        _ => s.ToString()
    };
    public static string StatusCss(ReceptionStatus s) => s switch
    {
        ReceptionStatus.Received => "badge-sky",
        ReceptionStatus.InProgress => "badge-amber",
        ReceptionStatus.QualityControl => "badge-violet",
        ReceptionStatus.ReadyForDelivery => "badge-green",
        ReceptionStatus.Delivered => "badge-slate",
        ReceptionStatus.WaitingForPart => "badge-red",
        ReceptionStatus.ReleasedPendingPart => "badge-amber",
        _ => "badge-slate"
    };
    public static string Damage(DamageType t) => t switch
    {
        DamageType.Scratch => "خط‌وخش", DamageType.Dent => "فرورفتگی", DamageType.PaintDamage => "آسیب رنگ",
        DamageType.Crack => "ترک", DamageType.Broken => "شکستگی", DamageType.Rust => "زنگ‌زدگی", _ => "سایر"
    };
    public static string Severity(DamageSeverity s) => s switch
    {
        DamageSeverity.Low => "کم", DamageSeverity.Medium => "متوسط",
        DamageSeverity.High => "زیاد", DamageSeverity.Critical => "بحرانی", _ => s.ToString()
    };
    public static string WorkOrderStatus(WorkOrderStatus s) => s switch
    {
        AutoWorkshop.Domain.WorkOrderStatus.Waiting => "در انتظار دریافت",
        AutoWorkshop.Domain.WorkOrderStatus.Received => "دریافت‌شده",
        AutoWorkshop.Domain.WorkOrderStatus.InProgress => "در حال انجام",
        AutoWorkshop.Domain.WorkOrderStatus.Done => "تمام‌شده",
        AutoWorkshop.Domain.WorkOrderStatus.Returned => "برگشت‌خورده",
        _ => s.ToString()
    };
    public static string WorkOrderCss(WorkOrderStatus s) => s switch
    {
        AutoWorkshop.Domain.WorkOrderStatus.Waiting => "badge-amber",
        AutoWorkshop.Domain.WorkOrderStatus.Received => "badge-sky",
        AutoWorkshop.Domain.WorkOrderStatus.InProgress => "badge-violet",
        AutoWorkshop.Domain.WorkOrderStatus.Done => "badge-green",
        _ => "badge-red"
    };
    /// <summary>عدد صحیح (بدون اعشار) با ارقام فارسی و جداکنندهٔ سه‌رقمی — برای تعداد/مقدار.</summary>
    public static string Qty(decimal v) => FaDigits(WholeText(v));
    /// <summary>عدد صحیح با ارقام فارسی بدون واحد — برای مبالغ در جدول‌های فشرده.</summary>
    public static string Num(decimal v) => Qty(v);
    /// <summary>عدد صحیح با ارقام فارسی بدون واحد — نسخهٔ nullable.</summary>
    public static string Num(decimal? v) => Qty(v);
    /// <summary>عدد صحیح (بدون اعشار) با ارقام فارسی — نسخهٔ nullable.</summary>
    public static string Qty(decimal? v) => Qty(v ?? 0m);
    /// <summary>عدد صحیح با ارقام فارسی (بدون جداکننده) — برای درصد/شمارنده.</summary>
    public static string Qty(int v) => FaDigits(v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
    /// <summary>عدد صحیح (بدون اعشار) با ارقام لاتین و جداکنندهٔ سه‌رقمی — برای فیلدهای ورودی.</summary>
    public static string WholeText(decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero)
        .ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>مقدار همیشه صحیح (برای ذخیره/محاسبه؛ پروژه اعشار نمایش نمی‌دهد).</summary>
    public static decimal Whole(decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero);

    public static string Money(decimal v) => FaDigits(WholeText(v)) + " تومان";
    /// <summary>مبلغ ورودی با جداکنندهٔ سه‌رقمی، بدون وابستگی به فرهنگ مرورگر.</summary>
    public static string MoneyInput(decimal v) => WholeText(v);
    /// <summary>مقدار فیلد مبلغ؛ برای صفر خالی برمی‌گردد تا کاربر مجبور به پاک‌کردن صفر نباشد.</summary>
    public static string MoneyText(decimal v) => v == 0 ? string.Empty : WholeText(v);
    public static string MoneyText(decimal? v) => MoneyText(v ?? 0m);
    /// <summary>مبلغ ریالی با ارقام فارسی و جداکنندهٔ سه‌رقمی.</summary>
    public static string Rial(decimal v) => FaDigits(WholeText(v)) + " ریال";
    /// <summary>تومان معادل مبلغ ریالی (هر تومان ۱۰ ریال) با ارقام فارسی.</summary>
    public static string RialToToman(decimal rial) => FaDigits(Math.Floor(rial / 10m).ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
    public static bool TryParseMoney(string? text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var chars = new List<char>(text.Length);
        foreach (var c in text)
        {
            if (c is >= '0' and <= '9') chars.Add(c);
            else if (c is >= '۰' and <= '۹') chars.Add((char)('0' + (c - '۰')));
            else if (c is >= '٠' and <= '٩') chars.Add((char)('0' + (c - '٠')));
            else if (c is ',' or '٬' or ' ' or '.' or '\u00A0' or '\t') { /* جداکنندهٔ هزارگان */ }
            else return false;
        }
        if (chars.Count == 0) return false;
        return decimal.TryParse(new string(chars.ToArray()), System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out value);
    }
    public static string QcResult(QcResult r) => r switch
    {
        AutoWorkshop.Domain.QcResult.Approved => "قبول QC",
        AutoWorkshop.Domain.QcResult.Rejected => "رد QC",
        _ => "در انتظار"
    };
    public static string LineType(InvoiceLineType t) => t == InvoiceLineType.Service ? "خدمت" : "قطعه";
    public static string ShortageStatus(ShortageStatus s) => s switch
    {
        AutoWorkshop.Domain.ShortageStatus.AwaitingCustomerDecision => "منتظر تصمیم مشتری",
        AutoWorkshop.Domain.ShortageStatus.WaitingPurchase => "در انتظار رسیدن خرید",
        AutoWorkshop.Domain.ShortageStatus.PartArrived => "قطعه رسیده",
        AutoWorkshop.Domain.ShortageStatus.CustomerNotified => "به مشتری اطلاع داده شد",
        AutoWorkshop.Domain.ShortageStatus.Resolved => "تمام‌شده",
        AutoWorkshop.Domain.ShortageStatus.Cancelled => "لغوشده",
        AutoWorkshop.Domain.ShortageStatus.CustomerDeclined => "مشتری منصرف شد",
        _ => s.ToString()
    };
    public static string ShortageCss(ShortageStatus s) => s switch
    {
        AutoWorkshop.Domain.ShortageStatus.AwaitingCustomerDecision => "badge-amber",
        AutoWorkshop.Domain.ShortageStatus.WaitingPurchase => "badge-violet",
        AutoWorkshop.Domain.ShortageStatus.PartArrived => "badge-green",
        AutoWorkshop.Domain.ShortageStatus.CustomerNotified => "badge-sky",
        AutoWorkshop.Domain.ShortageStatus.CustomerDeclined => "badge-red",
        _ => "badge-slate"
    };
    public static string Decision(ShortageDecision d) => d switch
    {
        ShortageDecision.StayInWorkshop => "ماندن خودرو در مجموعه",
        ShortageDecision.ReleaseTemporary => "ترخیص موقت",
        ShortageDecision.CustomerDeclined => "مشتری منصرف شد",
        _ => "هنوز از مشتری پرسیده نشده"
    };
    public static string Priority(PartRequestPriority p) => p switch
    {
        PartRequestPriority.Urgent => "فوری",
        PartRequestPriority.Critical => "خیلی فوری",
        _ => "عادی"
    };
    public static string PriorityCss(PartRequestPriority p) => p switch
    {
        PartRequestPriority.Urgent => "badge-amber",
        PartRequestPriority.Critical => "badge-red",
        _ => "badge-slate"
    };
    /// <summary>رنگ فارسی خودرو به Hex برای بدنه سه‌بعدی</summary>
    public static string ColorHex(string? color) => (color ?? "").Trim() switch
    {
        "سفید" => "#f1f5f9",
        "مشکی" => "#111827",
        "نقره‌ای" or "نقره ای" => "#c3ccd6",
        "خاکستری" => "#64748b",
        "آبی" => "#2563eb",
        "سرمه‌ای" or "سرمه ای" => "#1e3a8a",
        "قرمز" => "#dc2626",
        "سبز" => "#15803d",
        "زرد" => "#eab308",
        "نارنجی" => "#f97316",
        "بژ" or "کرم" => "#d9c9a3",
        "قهوه‌ای" or "قهوه ای" => "#7c4a2d",
        "بنفش" => "#7c3aed",
        _ => "#2563eb"
    };

    public static string Role(UserRole r) => r switch
    {
        UserRole.Admin => "مدیر سیستم",
        UserRole.Receptionist => "مسئول پذیرش",
        UserRole.Technician => "تکنسین",
        UserRole.WarehouseKeeper => "انباردار",
        UserRole.QcInspector => "کارشناس QC",
        UserRole.Purchasing => "بازرگانی",
        _ => r.ToString()
    };
    public static string PartRequestStatus(PartRequestStatus s) => s switch
    {
        AutoWorkshop.Domain.PartRequestStatus.Pending => "در انتظار انبار",
        AutoWorkshop.Domain.PartRequestStatus.Approved => "تأییدشده",
        AutoWorkshop.Domain.PartRequestStatus.Rejected => "ردشده",
        AutoWorkshop.Domain.PartRequestStatus.Delivered => "تحویل‌شده",
        AutoWorkshop.Domain.PartRequestStatus.Cancelled => "لغوشده",
        _ => s.ToString()
    };
    public static string PartRequestCss(PartRequestStatus s) => s switch
    {
        AutoWorkshop.Domain.PartRequestStatus.Pending => "badge-amber",
        AutoWorkshop.Domain.PartRequestStatus.Approved => "badge-sky",
        AutoWorkshop.Domain.PartRequestStatus.Rejected => "badge-red",
        AutoWorkshop.Domain.PartRequestStatus.Delivered => "badge-green",
        _ => "badge-slate"
    };
    private static readonly System.Globalization.PersianCalendar Pc = new();
    private static readonly TimeZoneInfo TehranZone = GetTehranZone();

    private static TimeZoneInfo GetTehranZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"); }
        catch
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"); }
            catch { return TimeZoneInfo.CreateCustomTimeZone("Asia/Tehran", TimeSpan.FromHours(3.5), "Asia/Tehran", "Asia/Tehran"); }
        }
    }

    /// <summary>تاریخ شمسی برای زمان‌های UTC ذخیره‌شده در API، همیشه با timezone تهران.</summary>
    public static string ToFaTehran(DateTime dt)
    {
        var utc = dt.Kind switch
        {
            DateTimeKind.Utc => dt,
            DateTimeKind.Local => dt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };
        var d = TimeZoneInfo.ConvertTimeFromUtc(utc, TehranZone);
        return FaDigits($"{Pc.GetYear(d):0000}/{Pc.GetMonth(d):00}/{Pc.GetDayOfMonth(d):00} - {d.Hour:00}:{d.Minute:00}");
    }

    public static string ToFaTimeTehran(DateTime dt)
    {
        var utc = dt.Kind switch
        {
            DateTimeKind.Utc => dt,
            DateTimeKind.Local => dt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };
        var d = TimeZoneInfo.ConvertTimeFromUtc(utc, TehranZone);
        return FaDigits($"{d.Hour:00}:{d.Minute:00}");
    }
    public static string FaDigits(string s)
    {
        const string fa = "۰۱۲۳۴۵۶۷۸۹";
        return string.Concat(s.Select(c => c is >= '0' and <= '9' ? fa[c - '0'] : c)).Replace(",", "٬");
    }
    /// <summary>فقط تاریخ شمسی با ارقام فارسی، مثال: ۱۴۰۵/۰۹/۲۴</summary>
    public static string ToFaDate(DateTime dt)
    {
        var d = dt.ToLocalTime();
        return FaDigits($"{Pc.GetYear(d):0000}/{Pc.GetMonth(d):00}/{Pc.GetDayOfMonth(d):00}");
    }
    public static string ToFaDate(DateTime? dt) => dt is null ? "" : ToFaDate(dt.Value);

    /// <summary>ساعت و دقیقهٔ محلی با ارقام فارسی، مثال: ۱۴:۰۵</summary>
    public static string FaTime(DateTime dt)
    {
        var d = dt.ToLocalTime();
        return FaDigits($"{d.Hour:00}:{d.Minute:00}");
    }
    public static string FaTime(DateTime? dt) => dt is null ? "" : FaTime(dt.Value);

    /// <summary>تاریخ شمسی با ارقام فارسی، مثال: ۱۴۰۵/۰۹/۲۴ - ۱۱:۵۲</summary>
    public static string ToFa(DateTime dt)
    {
        var d = dt.ToLocalTime();
        return FaDigits($"{Pc.GetYear(d):0000}/{Pc.GetMonth(d):00}/{Pc.GetDayOfMonth(d):00} - {d.Hour:00}:{d.Minute:00}");
    }
}

/// <summary>نتیجهٔ بررسی ساختار جدول‌های انبار توتال.</summary>
public sealed class InventoryDiagnosticsDto
{
    public string Provider { get; set; } = "";
    public bool IsHealthy => MissingTables.Count == 0 && Tables.All(t => t.MissingColumns.Count == 0);
    public List<string> MissingTables { get; set; } = new();
    public List<InventoryDiagnosticsTableDto> Tables { get; set; } = new();
}

public sealed class InventoryDiagnosticsTableDto
{
    public string Table { get; set; } = "";
    public bool Exists { get; set; }
    public List<string> MissingColumns { get; set; } = new();
}

