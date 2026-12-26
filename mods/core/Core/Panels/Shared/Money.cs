using System.Globalization;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Core.Panels.Shared;

/// <summary>How the panels write an amount of money.</summary>
internal static class Money
{
    /// <summary>As the text of the language says; exact to the cent.</summary>
    public static string Format(IPanelContext context, decimal amount)
    {
        var cents = (long)decimal.Round(Math.Abs(amount) * 100);
        return context.Text(new("core.money",
            MessageArgument.Raw("sign", amount < 0 ? "-" : ""),
            MessageArgument.Number("units", cents / 100),
            MessageArgument.Raw("cents", (cents % 100).ToString("00", CultureInfo.InvariantCulture))));
    }
}
