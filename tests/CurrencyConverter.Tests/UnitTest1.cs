using CurrencyConverter.Domain;
using Xunit;

namespace CurrencyConverter.Tests;

public class CurrencyCodeRulesTests
{
    [Theory]
    [InlineData("USD", true)]
    [InlineData("EUR", true)]
    [InlineData("GBP", true)]
    [InlineData("usd", false)]
    [InlineData("US", false)]
    [InlineData("USDA", false)]
    [InlineData("U1D", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsValidCurrencyCode_ValidatesFormat(string? currencyCode, bool expected)
    {
        bool result = CurrencyCodeRules.IsValidCurrencyCode(currencyCode);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("TRY", true)]
    [InlineData("PLN", true)]
    [InlineData("THB", true)]
    [InlineData("MXN", true)]
    [InlineData("USD", false)]
    [InlineData(null, false)]
    public void IsExcludedCurrency_DetectsExcluded(string? currencyCode, bool expected)
    {
        bool result = CurrencyCodeRules.IsExcludedCurrency(currencyCode);

        Assert.Equal(expected, result);
    }
}
