using Avalonia.Input;

namespace Electronic.App;

/// <summary>What the window shows: it takes the keys no control of its own took.</summary>
internal interface IScreen
{
    /// <returns>Whether the key did something.</returns>
    bool Press(Key key);

    void Release(Key key);
}
