using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class IranianPlateTests
{
    [Theory]
    [InlineData("12 ب 345-67", true)]
    [InlineData("۱۲ ب ۳۴۵ - ۶۷", true)]   // ارقام فارسی
    [InlineData("77 ت 222 - 33", true)]
    [InlineData("ABC", false)]
    [InlineData("123456", false)]
    [InlineData("1 ب 34-56", false)]
    [InlineData("", false)]
    public void PlateValidation(string plate, bool expected)
        => Assert.Equal(expected, IranianPlate.IsValid(plate));

    [Fact]
    public void PersianDigitsAreCanonicalized()
        => Assert.Equal("77 ت 222-33", IranianPlate.TryCanonicalize("۷۷ ت ۲۲۲ - ۳۳"));
}

public class PlatePartsTests
{
    [Theory]
    [InlineData("12 ب 345-67", "12", "ب", "345", "67")]
    [InlineData("۱۲ ب ۳۴۵ - ۶۷", "12", "ب", "345", "67")]   // ارقام فارسی و فاصله اضافه
    [InlineData("65ب65986", "65", "ب", "659", "86")]        // ورودی پیوسته
    [InlineData("65 ب 659", "65", "ب", "659", "")]          // ناقص (کد استان خالی)
    [InlineData("", "", "", "", "")]
    public void ParseSplitsFourParts(string raw, string two, string letter, string three, string province)
    {
        var parts = PlateParts.Parse(raw);
        Assert.Equal(two, parts.Two);
        Assert.Equal(letter, parts.Letter);
        Assert.Equal(three, parts.Three);
        Assert.Equal(province, parts.Province);
    }

    [Fact]
    public void CompletePlateMatchesCanonicalFormat()
    {
        var parts = PlateParts.Parse("65 ب 659-86");
        Assert.True(parts.IsComplete);
        Assert.Equal("65 ب 659-86", parts.ToCanonical());
        Assert.True(IranianPlate.IsValid(parts.ToCanonical()));
    }

    [Fact]
    public void IncompletePlateIsNotCompleteButKeepsTypedParts()
    {
        var parts = new PlateParts("65", "ب", "", "");
        Assert.False(parts.IsComplete);
        Assert.Equal("65 ب", parts.ToCanonical());
    }

    [Theory]
    [InlineData('ي', "ی")]
    [InlineData('ك', "ک")]
    [InlineData('ب', "ب")]
    public void ArabicLettersAreNormalized(char input, string expected)
        => Assert.Equal(expected, PlateParts.NormalizeLetter(input));
}

public class PasswordTests
{
    [Fact]
    public void HashVerifyRoundTrip()
    {
        var hash = Passwords.Hash("Secret@123");
        Assert.True(Passwords.Verify("Secret@123", hash));
        Assert.False(Passwords.Verify("wrong", hash));
        Assert.DoesNotContain("Secret", hash);
    }

    [Fact]
    public void SamePasswordHashesDifferBySalt()
        => Assert.NotEqual(Passwords.Hash("abc12345"), Passwords.Hash("abc12345"));
}

public class InvoiceMathTests
{
    [Fact]
    public void GrandTotalIsSubtotalMinusDiscountPlusTax()
    {
        var invoice = new Invoice { Discount = 300_000, TaxPercent = 9 };
        invoice.Lines.Add(new InvoiceLine { LineType = InvoiceLineType.Service, Title = "خدمت", Quantity = 1, UnitPrice = 600_000 });
        invoice.Lines.Add(new InvoiceLine { LineType = InvoiceLineType.Part, Title = "لنت", Quantity = 2, UnitPrice = 1_850_000 });

        Assert.Equal(4_300_000, invoice.SubTotal);
        Assert.Equal(4_360_000, invoice.GrandTotal); // 4,000,000 + 9%
    }
}

public class CarModelTests
{
    [Theory]
    [InlineData("پژو", "207", "peugeot-207")]
    [InlineData("پژو", "206", "peugeot-206")]
    [InlineData("پژو", "405", "peugeot-405")]
    [InlineData("پژو", "پارس", "peugeot-pars")]
    [InlineData("رنو", "L90", "l90")]
    [InlineData("رنو", "تندر ۹۰", "l90")]
    [InlineData("سایپا", "تیبا", "tiba")]
    [InlineData("سایپا", "شاهین", "shahin")]
    [InlineData("سایپا", "پراید ۱۳۱", "pride-131")]
    [InlineData("سایپا", "پراید وانت", "pride-pickup")] // وانت قبل از پراید ساده
    [InlineData("سایپا", "پراید", "pride")]
    [InlineData("بهمن موتور", "ریسپکت", "respect")]
    [InlineData("بهمن موتور", "دیگنیتی", "dignity")]
    [InlineData("ایران‌خودرو", "دنا", "dena")]
    [InlineData("ایران‌خودرو", "تارا", "tara")]
    [InlineData("ایران‌خودرو", "سمند", "samand")]
    [InlineData("تویوتا", "کمری", "default")]
    public void FindKeyMapsModels(string brand, string model, string expected)
        => Assert.Equal(expected, CarModels.FindKey(brand, model));
}
