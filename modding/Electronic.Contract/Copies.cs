namespace Electronic.Contract;

/// <summary>A copy of a part, at its grade.</summary>
public sealed record PartCopy(string PartId, string Grade);

/// <summary>The state a copy comes back in.</summary>
public enum CopyCondition
{
    Intact,
    Damaged,
    BurntOut,
}

public sealed record ReturnedCopy(PartCopy Copy, CopyCondition Condition);

/// <summary>Every copy a change takes and every copy it gives back; a copy is listed once for each time.</summary>
public sealed record CopyExchange(IReadOnlyList<PartCopy> Taken, IReadOnlyList<ReturnedCopy> GivenBack);
