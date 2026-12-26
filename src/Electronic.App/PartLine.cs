using System.ComponentModel;
using Electronic.App.Workbenches.Gestures;
using Electronic.Contract;

namespace Electronic.App;

/// <summary>A line of the Parts list.</summary>
internal sealed class PartLine(PartAtGrade choice, string name) : INotifyPropertyChanged
{
    private bool _inHand;

    public PartAtGrade Choice { get; } = choice;

    public string Name { get; } = name;

    public bool IsInHand
    {
        get => _inHand;
        set
        {
            if (_inHand == value)
                return;
            _inHand = value;
            PropertyChanged?.Invoke(this, new(nameof(IsInHand)));
        }
    }

    private bool _pointed;

    /// <summary>A link under the pointer names its part.</summary>
    public bool IsPointed
    {
        get => _pointed;
        set
        {
            if (_pointed == value)
                return;
            _pointed = value;
            PropertyChanged?.Invoke(this, new(nameof(IsPointed)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Every part at every grade, by name; the grade is named only when there are several.</summary>
    public static IReadOnlyList<PartLine> Of(IEnumerable<PartData> parts, MessageFormatter formatter) =>
    [
        .. parts.SelectMany(part => part.Grades.Select(grade => new PartLine(
            new(part, grade.Id),
            part.Grades.Count == 1
                ? formatter.Format(new(part.NameKey))
                : formatter.Format(new("app.part-at-grade",
                    MessageArgument.Key("part", part.NameKey), MessageArgument.Key("grade", part.GradeNameKey(grade.Id)))))))
            .OrderBy(line => line.Name, StringComparer.CurrentCulture),
    ];
}
