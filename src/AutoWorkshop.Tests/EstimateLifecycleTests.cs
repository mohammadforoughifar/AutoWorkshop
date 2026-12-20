using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

/// <summary>
/// Phase 6 release-gate scenario: numeric estimate persistence, printed-signature data,
/// public OTP verification, customer approval, and one-time proof consumption.
/// SMS is the Development Console adapter; this test never contacts Kavenegar.
/// </summary>
public class EstimateLifecycleTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private const string Mobile = "09121234567";

    // A valid 8x8 PNG (200 bytes), embedded so the test has no external file dependency.
    private const string PngDataUrl = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAIAAABLbSncAAAAj0lEQVR4nA3KIRUEMRAE0QYn4cChwSuiRQQPjogWETw4IlpE8OAVsRJuC/5XABD4EleCwihMQ4318jfiYjBjKGaFHKtjA7yCbyM5RRWXuZsGkpGDOTOlXJXb6c4DaIQmX9SSdsnWad1AzSixVtZWueq47q4HsMKL3vmuPuXbftofoFf0Zjv7qO/qx/3p/v0B2w5UgVmJRlsAAAAASUVORK5CYII=";

    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task EstimateSignatureOtpAndApprovalRoundTrip()
    {
        var create = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = "88 ج 456-78", Brand = "پژو", Model = "207",
            OwnerFullName = "مشتری تست فاز ۶", OwnerMobile = Mobile,
            MileageKm = 12, FuelLevelPercent = 50
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var receptionId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var save = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/estimate", new SaveEstimateRequest
        {
            Title = "برآورد اعتبارسنجی فاز ۶",
            Note = "تست عددی و امضا",
            Discount = 1_234_567,
            TaxPercent = 9,
            Lines =
            {
                new EstimateLineInput { Category = "اجرت", Title = "تعمیر کامل", Quantity = 1, UnitPrice = 7_654_321 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = await save.Content.ReadFromJsonAsync<RepairEstimateDto>();
        Assert.NotNull(saved);
        var estimateId = saved!.Id;
        Assert.Equal(1_234_567, saved.Discount);
        Assert.Equal(7_654_321, Assert.Single(saved.Lines).UnitPrice);
        Assert.Equal(7_654_321, saved.SubTotal);
        Assert.Equal(577_778, saved.TaxAmount);
        Assert.Equal(6_997_532, saved.GrandTotal);

        // The values returned by a separate read must remain numeric, not formatted strings.
        var reread = await _api.GetFromJsonAsync<RepairEstimateDto>($"/api/receptions/{receptionId}/estimate");
        Assert.NotNull(reread);
        Assert.Equal(1_234_567, reread!.Discount);
        Assert.Equal(7_654_321, Assert.Single(reread.Lines).UnitPrice);

        var attach = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/estimate/in-person-signature",
            new EstimateInPersonSignatureRequest { SignatureDataUrl = PngDataUrl, FileName = "in-person-signature.png" });
        Assert.Equal(HttpStatusCode.OK, attach.StatusCode);
        var withInPersonSignature = await attach.Content.ReadFromJsonAsync<RepairEstimateDto>();
        Assert.NotNull(withInPersonSignature?.InPersonSignatureDataUrl);
        Assert.NotNull(withInPersonSignature.InPersonSignatureAttachedAt);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(PngDataUrl[(PngDataUrl.IndexOf(',') + 1)..]))),
            withInPersonSignature.InPersonSignatureSha256);

        var send = await _api.PostAsync($"/api/estimates/{estimateId}/send", null);
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var sent = await send.Content.ReadFromJsonAsync<SendEstimateResult>();
        Assert.NotNull(sent);
        Assert.False(string.IsNullOrWhiteSpace(sent!.Token));
        Assert.True(sent.SmsSimulated);
        var token = sent.Token;

        var gate = await _api.GetFromJsonAsync<PublicEstimateGateDto>($"/api/public/estimates/{token}");
        Assert.NotNull(gate);
        Assert.True(gate!.CanRespond);
        Assert.DoesNotContain(Mobile, gate.MaskedMobile);

        var otpSend = await _api.PostAsync($"/api/public/estimates/{token}/otp/send", null);
        Assert.Equal(HttpStatusCode.OK, otpSend.StatusCode);
        var otp = await otpSend.Content.ReadFromJsonAsync<SendEstimateOtpResult>();
        Assert.NotNull(otp);
        var debugCode = otp!.DebugCode!;
        Assert.Equal(6, debugCode.Length);
        Assert.DoesNotContain(Mobile, otp.MaskedMobile);

        // A wrong code must not issue a proof; the correct code then issues a short-lived one.
        var wrongCode = debugCode == "000000" ? "000001" : "000000";
        var wrong = await _api.PostAsJsonAsync($"/api/public/estimates/{token}/otp/verify",
            new VerifyEstimateOtpRequest { Code = wrongCode });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        var verify = await _api.PostAsJsonAsync($"/api/public/estimates/{token}/otp/verify",
            new VerifyEstimateOtpRequest { Code = debugCode });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var verified = await verify.Content.ReadFromJsonAsync<VerifyEstimateOtpResult>();
        Assert.NotNull(verified);
        Assert.False(string.IsNullOrWhiteSpace(verified!.VerificationToken));
        Assert.Equal(Mobile, verified.VerifiedMobile);
        Assert.NotNull(verified.Estimate);
        Assert.Equal(6_997_532, verified.Estimate!.GrandTotal);

        var response = new EstimateCustomerResponse
        {
            VerificationToken = verified.VerificationToken,
            Approved = true,
            FullName = "مشتری تست فاز ۶",
            Mobile = Mobile,
            SignatureDataUrl = PngDataUrl,
            ConsentAccepted = true
        };
        var approve = await _api.PostAsJsonAsync($"/api/public/estimates/{token}/response", response);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        var approvedPublic = await approve.Content.ReadFromJsonAsync<PublicEstimateDto>();
        Assert.Equal(EstimateStatus.Approved, approvedPublic!.Status);

        // Approval persists both signature kinds and consumes the OTP proof.
        var finalEstimate = await _api.GetFromJsonAsync<RepairEstimateDto>($"/api/receptions/{receptionId}/estimate");
        Assert.NotNull(finalEstimate);
        Assert.Equal(EstimateStatus.Approved, finalEstimate!.Status);
        Assert.NotNull(finalEstimate.SignatureDataUrl);
        Assert.NotNull(finalEstimate.SignatureSha256);
        Assert.NotNull(finalEstimate.SignatureConsent);
        Assert.NotNull(finalEstimate.InPersonSignatureDataUrl);

        var replay = await _api.PostAsJsonAsync($"/api/public/estimates/{token}/response", response);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }
}
