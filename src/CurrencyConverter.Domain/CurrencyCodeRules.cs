namespace CurrencyConverter.Domain;

public static class CurrencyCodeRules
{
    public static readonly IReadOnlySet<string> ExcludedCurrencies =
        new HashSet<string>(new[] { "TRY", "PLN", "THB", "MXN" }, StringComparer.Ordinal);

    public static bool IsValidCurrencyCode(string? currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Length != 3)
        {
            return false;
        }

        for (int i = 0; i < currencyCode.Length; i++)
        {
            char c = currencyCode[i];
            if (c < 'A' || c > 'Z')
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsExcludedCurrency(string? currencyCode)
    {
        return currencyCode is not null && ExcludedCurrencies.Contains(currencyCode);
    }
}
