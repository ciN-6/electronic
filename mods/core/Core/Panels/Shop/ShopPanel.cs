using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Core.Contract;
using Core.Panels.Shared;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Core.Panels.Shop;

/// <summary>
/// Where the player buys with money: one line for each offer the Career publishes, with its price, a quantity for copies
/// and a button that buys. The Career decides; the program says why it refuses.
/// </summary>
/// <remarks>Brought over from ShopViewModel.cs and ShopView.axaml in V1 (6502-builder, c25b817).</remarks>
public sealed class ShopPanel : IPanel
{
    public string TitleKey => "core.panel.shop";

    public DrawerSide DefaultDrawer => DrawerSide.Left;

    public bool ScrollsItself => true;

    public bool IsAvailable(IPlaythroughState state) => state.Find<CareerState>() is not null;

    public Control CreateView(IPanelContext context)
    {
        var names = new PartNames(context);
        var money = PanelLook.Text(PaletteRoles.Accent);
        money.Name = "money";
        money.FontSize = 24;
        money.FontWeight = Avalonia.Media.FontWeight.Bold;
        var list = new PartList<Border>(context, money, "core.shop.empty", "core.shop.no-match");

        void Show()
        {
            if (context.State.Find<CareerState>() is not { } career)
                return;

            money.Text = Money(context, career.Money);
            PanelLook.Paint(money, career.Money < 0 ? PaletteRoles.TroubleText : PaletteRoles.Accent);
            var offers = career.Offers.ToDictionary(offer => offer.Copy);
            list.Show([.. career.Offers.Select(offer => offer.Copy)], copy => (Line(context, offers[copy], names.Of(copy)), names.Of(copy)));
        }

        context.StateChanged += Show;
        Show();
        return list;
    }

    /// <summary>An amount of money, written as the text of the language says; exact to the cent.</summary>
    private static string Money(IPanelContext context, decimal amount)
    {
        var cents = (long)decimal.Round(Math.Abs(amount) * 100);
        return context.Text(new("core.money",
            MessageArgument.Raw("sign", amount < 0 ? "-" : ""),
            MessageArgument.Number("units", cents / 100),
            MessageArgument.Raw("cents", (cents % 100).ToString("00", CultureInfo.InvariantCulture))));
    }

    private static Border Line(IPanelContext context, ShopOffer offer, string name)
    {
        var id = $"{offer.Copy.PartId}-{offer.Copy.Grade}";
        var equipment = offer.Kind == ShopOfferKind.EquipmentGrade;

        var price = PanelLook.Text(PaletteRoles.Accent);
        price.Name = $"price-{id}";
        price.Text = Money(context, offer.Price);
        price.VerticalAlignment = VerticalAlignment.Center;

        // A better grade of equipment is bought one at a time.
        var quantity = new NumericUpDown
        {
            Name = $"quantity-{id}",
            Value = 1,
            Minimum = 1,
            Maximum = BuyPart.MaxQuantity,
            Increment = 1,
            FormatString = "0",
            Width = 112,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = !equipment,
        };

        // Not focusable: the keys stay the workbench's.
        var buy = new Button
        {
            Name = $"buy-{id}",
            Content = context.Text(new("core.shop.buy")),
            Margin = new(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
        };
        // What is bought is what the field shows: its value lags behind text out of its range, or with a fraction. A
        // whole number goes as it is, for the Career to refuse; anything else is not sent, and the field is put right.
        buy.Click += (_, _) =>
        {
            var count = 1;
            if (!equipment && !int.TryParse(quantity.Text, out count))
            {
                var shown = decimal.Truncate(quantity.Value ?? 1);
                quantity.Value = shown;
                quantity.Text = shown.ToString("0", CultureInfo.CurrentCulture);
                return;
            }

            context.Send(new BuyPart(offer.Copy.PartId, offer.Copy.Grade, count));
        };

        var row = new Grid { ColumnDefinitions = new("*,Auto,Auto") };
        Grid.SetColumn(quantity, 1);
        Grid.SetColumn(buy, 2);
        row.Children.AddRange([price, quantity, buy]);

        var title = PanelLook.Text();
        title.Text = name;
        var lines = new StackPanel { Spacing = 4, Children = { title } };
        if (equipment)
        {
            var better = PanelLook.Aside();
            better.Text = context.Text(new("core.shop.better-grade"));
            lines.Children.Add(better);
        }

        lines.Children.Add(row);
        var line = new Border { Name = $"offer-{id}", Child = lines };
        line.Classes.Add(PanelLook.Row);
        return line;
    }
}
