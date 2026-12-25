namespace Electronic.Architecture.Tests;

public sealed class CoreDataRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_data_of_Core_is_in_its_place()
    {
        Repository.AssertNoFault(CoreDataRule.Faults(Repository.Root));
    }

    [Fact]
    public void Data_in_its_folder_is_allowed()
    {
        Write("Parts/led.part.json");
        Write("Parts/Chips/w65c02s.part.json");
        Write("Techs/nop.tech.json");
        Write("obj/project.assets.json");
        Write("bin/Debug/Core.deps.json");

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("led.part.json", "a part's data goes under Parts/.")]
    [InlineData("Techs/led.part.json", "a part's data goes under Parts/.")]
    [InlineData("parts/led.part.json", "a part's data goes under Parts/.")]
    [InlineData("Parts/nop.tech.json", "a tech's data goes under Techs/.")]
    [InlineData("Parts/led.json", "name it <name>.part.json under Parts/ or <name>.tech.json under Techs/.")]
    [InlineData("Parts/led.Part.json", "name it <name>.part.json under Parts/ or <name>.tech.json under Techs/.")]
    [InlineData("Parts/led.JSON", "name it <name>.part.json under Parts/ or <name>.tech.json under Techs/.")]
    [InlineData("Parts/.part.json", "name it <name>.part.json under Parts/ or <name>.tech.json under Techs/.")]
    [InlineData("Techs/.tech.json", "name it <name>.part.json under Parts/ or <name>.tech.json under Techs/.")]
    public void Data_elsewhere_or_of_another_name_is_a_fault(string file, string where)
    {
        Write(file);

        Assert.Equal([$"mods/core/Core/{file}: {where}"], Faults());
    }

    private void Write(string file) => _repository.Write("mods/core/Core/" + file, "{}");

    private IReadOnlyList<string> Faults() => CoreDataRule.Faults(_repository.Root);
}
