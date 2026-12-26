using System.Text.Json;
using Core.Contract;
using Core.Rules;
using Electronic.Contract;

namespace Core.Tests;

/// <summary>The rules of the Career: money, the Shop, the Inventory, the unlock of techs, and what is saved.</summary>
/// <remarks>After ShopTests.cs and TechUnlockTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class CareerTests
{
    private static readonly PartData Wire = Part("wire", false, new GradeData("standard", 0.10m));
    private static readonly PartData Lever = Part("lever", true, new GradeData("basic", 3m), new GradeData("pro", 9m));
    private static readonly PartData Chip = Part("chip", false, new GradeData("standard", 2.5m));
    private static readonly PartData Unsold = Part("unsold", false, new GradeData("standard", 1m));

    private static readonly TechData Start = new(
        "start", money: 3m,
        unlockedParts:
        [
            new("wire"),
            new("lever"),
            new("lever", "pro", SaleMoment.Unlock),
            new("chip", Sale: SaleMoment.Completion),
        ]);

    private static readonly TechData Next = new("next", money: 20m, unlockConditions: ["start"]);

    [Fact]
    public void A_new_playthrough_unlocks_the_techs_with_no_condition_pays_them_and_hands_out_no_copy()
    {
        var (_, context) = New();

        Assert.Equal(["start"], context.State.UnlockedTechs);
        Assert.Equal(3m, context.State.Money);
        Assert.Empty(context.State.Inventory);
        Assert.Equal(1, context.SavesAsked);
    }

    [Fact]
    public void The_shop_sells_what_is_on_sale_at_the_grade_named_or_the_lowest()
    {
        var (_, context) = New();

        Assert.Equal(
            [
                new(new("lever", "basic"), 3m, ShopOfferKind.Copies),
                new(new("lever", "pro"), 9m, ShopOfferKind.EquipmentGrade),
                new(new("wire", "standard"), 0.10m, ShopOfferKind.Copies),
            ],
            context.State.Offers);
    }

    [Fact]
    public void Buying_puts_the_copies_in_the_inventory_and_takes_their_exact_price()
    {
        var (career, context) = New();

        Assert.Null(context.Send(new BuyPart("wire", "standard", 3)));

        Assert.Equal(2.70m, context.State.Money);
        Assert.Equal([new(new("wire", "standard"), 3)], context.State.Inventory);
        Assert.Equal(3, career.Available.Left(new("wire", "standard")));
        Assert.Equal(0, career.Available.Left(new("lever", "basic")));
    }

    [Fact]
    public void The_money_goes_below_zero_for_parts()
    {
        var (_, context) = New();

        Assert.Null(context.Send(new BuyPart("wire", "standard", BuyPart.MaxQuantity)));

        Assert.Equal(-7m, context.State.Money);
    }

    [Theory]
    [InlineData("nothing", "standard", 1, "career.unknown-part")]
    [InlineData("wire", "gold", 1, "career.unknown-grade")]
    [InlineData("unsold", "standard", 1, "career.not-on-sale")]
    [InlineData("chip", "standard", 1, "career.not-on-sale")]
    [InlineData("wire", "standard", 0, "career.quantity")]
    [InlineData("wire", "standard", 101, "career.quantity")]
    [InlineData("lever", "pro", 2, "career.quantity")]
    public void A_refused_purchase_changes_nothing(string part, string grade, int quantity, string key)
    {
        var (_, context) = New();
        var before = context.State;

        Assert.Equal(key, context.Send(new BuyPart(part, grade, quantity))!.Key);

        Assert.Same(before, context.State);
    }

    [Fact]
    public void A_better_grade_of_equipment_is_only_bought_out_of_a_positive_balance()
    {
        var (_, context) = New();
        Assert.Null(context.Send(new BuyPart("wire", "standard", 30)));
        Assert.Equal(0m, context.State.Money);

        Assert.Equal("career.money-not-positive", context.Send(new BuyPart("lever", "pro", 1))!.Key);
        // The lowest grade is sold as any part, into debt.
        Assert.Null(context.Send(new BuyPart("lever", "basic", 2)));
        Assert.Equal(-6m, context.State.Money);
    }

    [Fact]
    public void Bought_out_of_a_positive_balance_it_is_one_more_copy_and_may_leave_a_debt()
    {
        var (_, context) = New();

        Assert.Null(context.Send(new BuyPart("lever", "pro", 1)));

        Assert.Equal(-6m, context.State.Money);
        Assert.Equal([new(new("lever", "pro"), 1)], context.State.Inventory);
    }

    [Fact]
    public void An_exchange_takes_every_copy_or_none_and_gives_back_nothing_either()
    {
        var (career, context) = New();
        context.Send(new BuyPart("wire", "standard", 1));
        context.Send(new BuyPart("lever", "basic", 1));
        var before = context.State;

        var refusal = career.Exchange(new(
            [new("lever", "basic"), new("wire", "standard"), new("wire", "standard")],
            [new(new("chip", "standard"), CopyCondition.Intact)]));

        Assert.Equal("career.none-left", refusal!.Key);
        Assert.Same(before, context.State);
        Assert.Equal(1, career.Available.Left(new("lever", "basic")));
        Assert.Equal(0, career.Available.Left(new("chip", "standard")));
    }

    [Fact]
    public void An_intact_copy_comes_back_and_a_damaged_or_burnt_out_one_is_lost()
    {
        var (career, context) = New();
        context.Send(new BuyPart("wire", "standard", 3));
        var wire = new PartCopy("wire", "standard");

        Assert.Null(career.Exchange(new([wire, wire, wire], [])));
        Assert.Empty(context.State.Inventory);
        Assert.Null(career.Exchange(new(
            [],
            [new(wire, CopyCondition.Intact), new(wire, CopyCondition.Damaged), new(wire, CopyCondition.BurntOut)])));

        Assert.Equal([new(wire, 1)], context.State.Inventory);
    }

    [Fact]
    public void A_copy_given_back_may_be_taken_by_the_same_exchange()
    {
        var (career, _) = New();
        var wire = new PartCopy("wire", "standard");

        Assert.Null(career.Exchange(new([wire], [new(wire, CopyCondition.Intact)])));
    }

    [Fact]
    public void Saved_and_read_again_it_is_as_it_was_and_nothing_is_paid_twice()
    {
        var (career, context) = New();
        context.Send(new BuyPart("wire", "standard", 7));
        context.Send(new BuyPart("lever", "pro", 1));
        var written = career.Write();

        var (again, read) = New();
        again.Read(new("0.1.0", written));

        Assert.Equal(context.State.Money, read.State.Money);
        Assert.Equal(context.State.Inventory, read.State.Inventory);
        Assert.Equal(context.State.UnlockedTechs, read.State.UnlockedTechs);
        Assert.Equal(written.GetRawText(), again.Write().GetRawText());
    }

    [Fact]
    public void The_open_Sections_of_a_tech_are_kept_sorted_without_twice_the_same()
    {
        var (_, context) = New();
        Assert.Empty(context.State.OpenSections);

        Assert.Null(context.Send(new SetOpenSections("start", [3, 1, 3])));

        var kept = Assert.Single(context.State.OpenSections);
        Assert.Equal("start", kept.TechId);
        Assert.Equal([1, 3], kept.Open);

        // All closed is not the same as never touched.
        Assert.Null(context.Send(new SetOpenSections("start", [])));

        Assert.Empty(Assert.Single(context.State.OpenSections).Open);
    }

    [Fact]
    public void The_player_closes_and_opens_the_parts_to_place_of_a_tech()
    {
        var (_, context) = New();
        Assert.Empty(context.State.ClosedPartsToPlace);

        Assert.Null(context.Send(new SetPartsToPlaceOpen("start", false)));
        Assert.Equal(["start"], context.State.ClosedPartsToPlace);

        Assert.Null(context.Send(new SetPartsToPlaceOpen("start", true)));
        Assert.Empty(context.State.ClosedPartsToPlace);
    }

    [Theory]
    [InlineData("next")]
    [InlineData("gone")]
    public void The_panel_of_a_tech_not_unlocked_is_left_alone(string tech)
    {
        var (_, context) = New();
        var before = context.State;

        Assert.Equal("career.no-such-tech", context.Send(new SetOpenSections(tech, [0]))!.Key);
        Assert.Equal("career.no-such-tech", context.Send(new SetPartsToPlaceOpen(tech, false))!.Key);

        Assert.Same(before, context.State);
    }

    [Fact]
    public void Sections_and_the_closed_list_come_back_as_they_were_all_closed_included()
    {
        var (career, context) = New();
        context.Send(new SetOpenSections("start", []));
        context.Send(new SetPartsToPlaceOpen("start", false));
        var written = career.Write();

        var (again, read) = New();
        again.Read(new("0.1.0", written));

        Assert.Empty(Assert.Single(read.State.OpenSections).Open);
        Assert.Equal(["start"], read.State.ClosedPartsToPlace);
        Assert.Equal(written.GetRawText(), again.Write().GetRawText());
    }

    [Fact]
    public void The_Sections_and_lists_of_techs_no_mod_knows_today_are_kept_and_hidden()
    {
        var (career, context) = New();

        career.Read(Saved("""
            { "money": 1, "unlockedTechs": ["gone", "start"], "succeededTechs": [], "inventory": [],
              "openSections": { "gone": [2], "start": [1, 40] }, "closedPartsToPlace": ["gone"] }
            """));

        var kept = Assert.Single(context.State.OpenSections);
        Assert.Equal("start", kept.TechId);
        // A rank the explanation no longer has is for the view to ignore.
        Assert.Equal([1, 40], kept.Open);
        Assert.Empty(context.State.ClosedPartsToPlace);
        var written = career.Write().GetRawText();
        Assert.Contains("\"gone\":[2]", written);
        Assert.Contains("\"closedPartsToPlace\":[\"gone\"]", written);
    }

    [Fact]
    public void Ids_no_mod_knows_today_are_kept_and_hidden()
    {
        var (career, context) = New();

        career.Read(Saved("""
            { "money": 1.5, "unlockedTechs": ["gone", "start"], "succeededTechs": ["gone"],
              "inventory": [ { "part": "lost", "grade": "standard", "count": 2 }, { "part": "lever", "grade": "gold", "count": 1 } ] }
            """));

        Assert.Equal(["start"], context.State.UnlockedTechs);
        Assert.Empty(context.State.SucceededTechs);
        Assert.Empty(context.State.Inventory);
        var written = career.Write().GetRawText();
        Assert.Contains("\"gone\"", written);
        Assert.Contains("\"lost\"", written);
        Assert.Contains("\"gold\"", written);
    }

    [Fact]
    public void A_tech_new_since_the_save_is_unlocked_and_paid_on_reading()
    {
        var (career, context) = New();
        var asked = context.SavesAsked;

        career.Read(Saved("""{ "money": 1, "unlockedTechs": [], "succeededTechs": [], "inventory": [] }"""));

        Assert.Equal(["start"], context.State.UnlockedTechs);
        Assert.Equal(4m, context.State.Money);
        Assert.True(context.SavesAsked > asked);
    }

    [Fact]
    public void A_succeeded_tech_unlocks_what_waits_for_it_and_completes_so_its_later_parts_go_on_sale()
    {
        var (career, context) = New();

        career.Read(Saved("""{ "money": 0, "unlockedTechs": ["start"], "succeededTechs": ["start"], "inventory": [] }"""));

        Assert.Equal(["next", "start"], context.State.UnlockedTechs);
        Assert.Equal(20m, context.State.Money);
        Assert.Contains(context.State.Offers, offer => offer.Copy.PartId == "chip");
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "money": 1, "unlockedTechs": [], "succeededTechs": [], "inventory": [ { "part": "wire", "grade": "standard", "count": -1 } ] }""")]
    public void A_state_it_cannot_read_throws(string json)
    {
        var (career, _) = New();

        Assert.ThrowsAny<Exception>(() => career.Read(Saved(json)));
    }

    private static SavedData Saved(string json) => new("0.1.0", JsonDocument.Parse(json).RootElement.Clone());

    private static (Career, CareerContext) New()
    {
        var career = new Career();
        var context = new CareerContext([Wire, Lever, Chip, Unsold], [Start, Next], career);
        career.Begin(context);
        return (career, context);
    }

    private static PartData Part(string id, bool equipment, params GradeData[] grades) =>
        new(id, new TwoLeadPackage(null), ["1", "2"], grades) { IsEquipment = equipment };
}
