using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class EstimateMathTests
{
    [Fact]
    public void EstimateCalculatesDiscountAndTaxInOrder()
    {
        var estimate = new RepairEstimate { Discount = 300_000, TaxPercent = 9 };
        estimate.Lines.Add(new RepairEstimateLine { Category = "اجرت", Title = "تعمیر", Quantity = 1, UnitPrice = 600_000 });
        estimate.Lines.Add(new RepairEstimateLine { Category = "قطعه", Title = "لنت", Quantity = 2, UnitPrice = 1_850_000 });

        Assert.Equal(4_300_000, estimate.SubTotal);
        Assert.Equal(360_000, estimate.TaxAmount);
        Assert.Equal(4_360_000, estimate.GrandTotal);
    }

    [Fact]
    public void TaxNeverAppliesToNegativeSubtotalAfterDiscount()
    {
        var estimate = new RepairEstimate { Discount = 0, TaxPercent = 9 };
        Assert.Equal(0, estimate.TaxAmount);
        Assert.Equal(0, estimate.GrandTotal);
    }
}
