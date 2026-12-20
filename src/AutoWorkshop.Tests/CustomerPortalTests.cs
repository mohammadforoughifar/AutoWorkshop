using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AutoWorkshop.Tests;

/// <summary>سناریوی کامل Portal با SQLite در-memory و SMS Console؛ هیچ ارسال واقعی انجام نمی‌شود.</summary>
public class CustomerPortalTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task OtpOwnershipSlotsConflictStaffAndLogout()
    {
        const string firstMobile = "09121230001";
        const string secondMobile = "09121230002";
        const string firstPlate = "77 ت 123-45";
        const string secondPlate = "78 ت 456-78";
        await CreateReceptionAsync(firstPlate, "مشتری Portal اول", firstMobile);
        await CreateReceptionAsync(secondPlate, "مشتری Portal دوم", secondMobile);

        var unknown = await _api.PostAsJsonAsync("/api/portal/otp/send", new PortalOtpRequest { Mobile = "09999999999" });
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        var unknownResult = await unknown.Content.ReadFromJsonAsync<SendPortalOtpResult>();
        Assert.True(unknownResult!.Sent); // پاسخ عمومی یکسان؛ نه تأیید ثبت شماره
        Assert.Null(unknownResult.DebugCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
            db.Customers.Add(new Customer { FullName = "مشتری بدون پذیرش", Mobile = "09121239999" });
            await db.SaveChangesAsync();
        }
        var unregistered = await _api.PostAsJsonAsync("/api/portal/otp/send", new PortalOtpRequest { Mobile = "09121239999" });
        Assert.Equal(unknown.StatusCode, unregistered.StatusCode);
        var unregisteredResult = await unregistered.Content.ReadFromJsonAsync<SendPortalOtpResult>();
        Assert.Equal(unknownResult.Sent, unregisteredResult!.Sent);
        Assert.Null(unregisteredResult.DebugCode);

        var firstToken = await LoginAsync(firstMobile);
        var secondToken = await LoginAsync(secondMobile);
        using var firstPortal = PortalClient(firstToken);
        using var secondPortal = PortalClient(secondToken);

        var firstSession = await firstPortal.GetFromJsonAsync<PortalSessionDto>("/api/portal/session");
        var firstOverview = await firstPortal.GetFromJsonAsync<PortalOverviewDto>("/api/portal/overview");
        var secondOverview = await secondPortal.GetFromJsonAsync<PortalOverviewDto>("/api/portal/overview");
        Assert.NotNull(firstOverview);
        Assert.NotNull(secondOverview);
        Assert.Equal("مشتری Portal اول", firstOverview!.Customer.FullName);
        Assert.Contains(firstOverview.Vehicles, v => v.PlateNumber == firstPlate && v.CanBook);
        Assert.DoesNotContain(firstOverview.Receptions, r => r.PlateNumber == secondPlate);
        Assert.DoesNotContain(secondOverview!.Receptions, r => r.PlateNumber == firstPlate);
        Assert.NotEmpty(firstOverview.AvailableSlots);

        var slot = firstOverview.AvailableSlots[0];
        var create = await firstPortal.PostAsJsonAsync("/api/portal/appointments", new CreatePortalAppointmentRequest
        {
            VehicleId = firstOverview.Vehicles.Single(v => v.PlateNumber == firstPlate).Id,
            StartAt = slot.StartAt, Title = "نوبت تست Portal", Note = "تست یکپارچه"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var appointment = await create.Content.ReadFromJsonAsync<PortalAppointmentDto>();
        Assert.NotNull(appointment);
        Assert.Equal(AppointmentStatus.Pending, appointment!.Status);

        var duplicate = await firstPortal.PostAsJsonAsync("/api/portal/appointments", new CreatePortalAppointmentRequest
        {
            VehicleId = appointment.VehicleId, StartAt = slot.StartAt, Title = "تکراری"
        });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        // نوبت رزرو‌شده در تقویم همهٔ مشتریان دیده نمی‌شود.
        var secondAfterBooking = await secondPortal.GetFromJsonAsync<PortalOverviewDto>("/api/portal/overview");
        Assert.DoesNotContain(secondAfterBooking!.AvailableSlots, s => s.StartAt == slot.StartAt);

        Assert.Equal(HttpStatusCode.Forbidden, (await _api.GetAsync("/api/appointments")).StatusCode);
        using var tech = factory.CreateApiClient();
        tech.DefaultRequestHeaders.Add("X-Acting-User", "tech");
        Assert.Equal(HttpStatusCode.Forbidden, (await tech.GetAsync("/api/appointments")).StatusCode);
        using var admin = factory.CreateApiClient();
        admin.DefaultRequestHeaders.Add("X-Acting-User", "admin");
        var staffList = await admin.GetFromJsonAsync<List<PortalAppointmentDto>>("/api/appointments");
        Assert.Contains(staffList!, a => a.Id == appointment.Id);
        var confirm = await admin.PutAsJsonAsync($"/api/appointments/{appointment.Id}/status",
            new SetAppointmentStatusRequest { Status = AppointmentStatus.Confirmed });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        var invalidStatus = await admin.PutAsJsonAsync($"/api/appointments/{appointment.Id}/status",
            new SetAppointmentStatusRequest { Status = (AppointmentStatus)999 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        var cancel = await firstPortal.PostAsync($"/api/portal/appointments/{appointment.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var afterCancel = await firstPortal.GetFromJsonAsync<PortalOverviewDto>("/api/portal/overview");
        Assert.Contains(afterCancel!.AvailableSlots, s => s.StartAt == slot.StartAt);

        // توکن و کد خام در دیتابیس ذخیره نمی‌شوند؛ فقط Hash آنها باقی می‌ماند.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
            var session = await db.CustomerPortalSessions.SingleAsync(s => s.TokenHash != "" && s.CustomerId == firstSession!.CustomerId);
            Assert.NotEqual(firstToken, session.TokenHash);
            var otp = await db.CustomerPortalOtps.SingleAsync(o => o.CustomerId == firstSession!.CustomerId);
            Assert.Null(otp.OtpCodeHash);
            Assert.Null(otp.OtpSalt);
        }

        Assert.Equal(HttpStatusCode.OK, (await firstPortal.PostAsync("/api/portal/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstPortal.GetAsync("/api/portal/session")).StatusCode);
    }

    private HttpClient PortalClient(string token)
    {
        var client = factory.CreateApiClient();
        client.DefaultRequestHeaders.Add(CustomerPortalDefaults.SessionHeaderName, token);
        return client;
    }

    private async Task<string> LoginAsync(string mobile)
    {
        var sentResponse = await _api.PostAsJsonAsync("/api/portal/otp/send", new PortalOtpRequest { Mobile = mobile });
        Assert.Equal(HttpStatusCode.OK, sentResponse.StatusCode);
        var sent = await sentResponse.Content.ReadFromJsonAsync<SendPortalOtpResult>();
        Assert.True(sent!.Sent);
        Assert.False(string.IsNullOrWhiteSpace(sent.DebugCode));
        var verify = await _api.PostAsJsonAsync("/api/portal/otp/verify", new PortalOtpVerifyRequest
        {
            Mobile = mobile, Code = sent.DebugCode
        });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var result = await verify.Content.ReadFromJsonAsync<VerifyPortalOtpResult>();
        Assert.False(string.IsNullOrWhiteSpace(result!.SessionToken));
        return result.SessionToken;
    }

    private async Task CreateReceptionAsync(string plate, string name, string mobile)
    {
        var response = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = plate, Brand = "پژو", Model = "207", OwnerFullName = name,
            OwnerMobile = mobile, MileageKm = 100, FuelLevelPercent = 50
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
