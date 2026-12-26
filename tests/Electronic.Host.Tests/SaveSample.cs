using Electronic.Host.Saves;

namespace Electronic.Host.Tests;

/// <summary>A save with everything in it: the example of the spec, without <c>layout</c>.</summary>
internal static class SaveSample
{
    public const string Json =
        """
        {
          "format": 1,
          "program": "0.4.0",
          "name": "With cheap parts",
          "savedAt": "2027-01-08T19:30:00Z",
          "mode": { "id": "career", "mod": "core" },
          "mods": [
            { "id": "core", "name": "Core", "version": "1.2.0", "use": "loaded" },
            { "id": "cheap-parts", "name": "Cheap parts", "version": "2.0.1", "use": "removed" },
            { "id": "more-techs", "name": "More techs", "version": "1.0.0", "use": "missing" }
          ],
          "models": [
            { "part": "breadboard", "grade": "standard", "mods": ["core"],
              "shape": { "package": { "kind": "board" }, "holes": [["a5", 0, 0, 0], ["b20", 1500, 100, 1], ["b5", 0, 100, 0]] } },
            { "part": "lcd-8x1", "grade": "standard", "mods": ["core", "cheap-parts"],
              "shape": { "package": { "kind": "module", "pins": 2 }, "pins": ["VSS", "VDD"] } },
            { "part": "wire", "grade": "standard", "mods": ["core"], "shape": { "package": { "kind": "wire" } } }
          ],
          "workbenches": [
            {
              "id": "main",
              "seed": 18446744073709551615,
              "nextId": 4,
              "parts": [
                { "id": 1, "model": 0, "x": 0, "y": 0 },
                { "id": 2, "model": 1, "x": 400, "y": -300,
                  "pins": [{ "pin": 1, "holder": 1, "hole": "a5" }],
                  "controls": { "contrast": 120 },
                  "burnt": { "elements": ["backlight"], "supplies": ["out"], "chip": true } }
              ],
              "wires": [
                { "id": 3, "model": 2, "from": { "part": 1, "hole": "b5" }, "to": { "part": 2, "pin": 2 } }
              ]
            }
          ],
          "state": {
            "core": { "version": "1.2.0", "data": { "money": 12.50, "name": "\u00e9", "twice": 1, "twice": 2 } },
            "more-techs": { "version": "1.0.0", "data": [] }
          }
        }
        """;

    public static byte[] Bytes(string json = Json) => System.Text.Encoding.UTF8.GetBytes(json);

    public static PlaythroughSave Save(string name = "With cheap parts") =>
        SaveCodec.Read(Bytes()).Save! with { Name = name };
}
