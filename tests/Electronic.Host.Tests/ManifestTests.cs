namespace Electronic.Host.Tests;

public sealed class ManifestTests : IDisposable
{
    private const string Whole = """ "id": "alpha", "name": "Alpha", "version": "1.2.3", "host": "0.1.0" """;

    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void A_manifest_says_what_the_mod_is()
    {
        _mods.Mod("base");
        _mods.Write("alpha", "mod.json", $$"""
            {
              // Comments and trailing commas are accepted.
              "id": "alpha", "name": "Alpha", "authors": ["Ada", "Bo"], "description": "Ten techs.",
              "version": "1.2.3-rc.1+build.5", "host": "0.1.0", "dependencies": { "base": "1.0.0", }, "loadAfter": ["gone"],
            }
            """);

        var manifest = Assert.Single(_mods.Load().Mods, mod => mod.Manifest.Id == "alpha").Manifest;

        Assert.Equal(("Alpha", "Ten techs.", "1.2.3-rc.1+build.5"), (manifest.Name, manifest.Description, manifest.Version.Text));
        Assert.Equal((1, 2, 3), (manifest.Version.Major, manifest.Version.Minor, manifest.Version.Patch));
        Assert.Equal(["Ada", "Bo"], manifest.Authors);
        Assert.Equal(["base"], manifest.Dependencies.Keys);
        Assert.Equal(["gone"], manifest.LoadAfter);
    }

    [Theory]
    [InlineData(""" "loadafter": [] """, "unknown-field", "loadafter")]
    [InlineData(""" "name": "Again" """, "duplicate-field", "name")]
    [InlineData(""" "authors": "Ada" """, "wrong-type", "authors")]
    [InlineData(""" "authors": [1] """, "wrong-type", "authors")]
    [InlineData(""" "description": null """, "wrong-type", "description")]
    [InlineData(""" "panels": "1" """, "invalid-field", "panels")]
    [InlineData(""" "dependencies": ["base"] """, "wrong-type", "dependencies")]
    [InlineData(""" "dependencies": { "Base": "1.0.0" } """, "invalid-field", "dependencies.Base")]
    [InlineData(""" "dependencies": { "base": "1.0" } """, "invalid-field", "dependencies.base")]
    [InlineData(""" "dependencies": { "base": "1.0.0", "base": "1.0.0" } """, "duplicate-field", "dependencies.base")]
    [InlineData(""" "loadAfter": ["a b"] """, "invalid-field", "loadAfter")]
    [InlineData(""" "assembly": "A.dll" """, "missing-field", "class")]
    [InlineData(""" "class": "A.Mod" """, "missing-field", "assembly")]
    [InlineData(""" "assembly": "sub/A.dll", "class": "A.Mod" """, "invalid-field", "assembly")]
    [InlineData(""" "assembly": "..\\A.dll", "class": "A.Mod" """, "invalid-field", "assembly")]
    [InlineData(""" "assembly": "A.exe", "class": "A.Mod" """, "invalid-field", "assembly")]
    [InlineData(""" "contract": "A.dll" """, "wrong-type", "contract")]
    [InlineData(""" "contract": { "assembly": "A.dll" } """, "missing-field", "contract.version")]
    [InlineData(""" "contract": { "assembly": "A.dll", "version": "1.0.0", "x": 1 } """, "unknown-field", "contract.x")]
    public void A_faulty_field_refuses_the_mod_and_is_named(string member, string why, string field)
    {
        _mods.Write("alpha", "mod.json", $"{{ {Whole}, {member} }}");

        var refused = _mods.Load().Refusal("alpha", why);

        Assert.Equal(field, refused.Reason.Arg("field"));
        Assert.Equal(("Alpha", "1.2.3"), (refused.Name, refused.Version));
        Assert.Equal(Path.Combine(_mods.Folder("alpha"), "mod.json"), refused.File);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("name")]
    [InlineData("version")]
    [InlineData("host")]
    public void A_missing_field_refuses_the_mod(string field)
    {
        var members = Whole.Split(',').Where(member => !member.Contains($"\"{field}\""));
        _mods.Write("alpha", "mod.json", $"{{ {string.Join(',', members)} }}");

        Assert.Equal(field, _mods.Load().Refusal("alpha", "missing-field").Reason.Arg("field"));
    }

    [Theory]
    [InlineData("\"id\": \"beta\"")]
    [InlineData("\"id\": \"Alpha\"")]
    public void An_id_unlike_the_name_of_its_folder_refuses_the_mod(string id)
    {
        _mods.Write("alpha", "mod.json", $"{{ {Whole.Replace("\"id\": \"alpha\"", id)} }}");

        Assert.Equal("id", _mods.Load().Refusal("alpha", "invalid-field").Reason.Arg("field"));
    }

    [Theory]
    [InlineData("""{ "id": """, "invalid-json")]
    [InlineData("[]", "not-an-object")]
    public void A_manifest_that_is_not_a_JSON_object_refuses_the_mod(string content, string why)
    {
        _mods.Write("alpha", "mod.json", content);

        _mods.Load().Refusal("alpha", why);
    }

    [Fact]
    public void A_byte_order_mark_is_accepted_in_every_JSON_file()
    {
        _mods.Mod("alpha");
        foreach (var (file, content) in new[]
        {
            ("mod.json", File.ReadAllText(Path.Combine(_mods.Folder("alpha"), "mod.json"))),
            ("things/a.json", """{ "name": "A", "price": 1, } // comment"""),
            ("lang/en.json", """{ "k": "v" }"""),
        })
        {
            var path = _mods.Write("alpha", file, content);
            File.WriteAllText(path, content, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        var loaded = _mods.Load(new HostMod());

        Assert.Empty(loaded.Refused);
        Assert.Equal("A", loaded.Thing("a").Name);
        Assert.Equal("v", loaded.Texts["en"]["k"]);
    }
}
