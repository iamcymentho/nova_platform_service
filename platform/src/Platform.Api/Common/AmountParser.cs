using Platform.Shared.Errors;
using Platform.Shared.Money;

namespace Platform.Api.Common;

public static class AmountParser
{
    public static Kobo ParseNaira(string amountNaira)
    {
        try
        {
            return Kobo.ParseNaira(amountNaira);
        }
        catch (FormatException ex)
        {
            throw new ValidationFailedException(ex.Message, new Dictionary<string, string[]> { ["amountNaira"] = [ex.Message] });
        }
    }
}
