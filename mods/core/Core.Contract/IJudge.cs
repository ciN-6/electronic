using Electronic.Contract;

namespace Core.Contract;

/// <summary>
/// The half of a validation that reads its interface part as the build runs and says what it sees. It is called in the
/// simulation loop, as an <see cref="IRunObserver"/> is, so it should allocate nothing. A new one is made each time the
/// power comes on or the build changes, and it is silent: what it says goes to the rules.
/// </summary>
public interface IJudge
{
    /// <summary>The watch starts. The parts are the copies it reads, in the order of the build.</summary>
    void Begin(in ObservedParts parts, IJudgeContext context);

    /// <summary>A level, a voltage or a current of a watched part changed.</summary>
    void Observe(in ObservedParts parts, IJudgeContext context);
}

/// <summary>What a judge says, valid for the call that gives it.</summary>
public interface IJudgeContext
{
    /// <summary>A trial starts now; nothing happens while one is open.</summary>
    void StartTrial();

    /// <summary>One correct answer; it counts only in an open trial, which completes at the length of the validation.</summary>
    void WorkUnit();

    /// <summary>A wrong or missing answer: the open trial is over, and another starts with <see cref="StartTrial"/>.</summary>
    void Break(long expected, long received);
}
