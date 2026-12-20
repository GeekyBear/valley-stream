using ValleyStream.Core;

namespace ValleyStream.Persistence;

/// <summary>A viewer's Junimo, which is the same every time it visits.</summary>
internal sealed class JunimoRecord
{
    /// <summary>The viewer's account name, which identifies the Junimo.</summary>
    public string Login { get; set; } = "";

    /// <summary>The viewer's name with only safe characters, or an empty string if it's blocked.</summary>
    public string UserName { get; set; } = "";

    /// <summary>The color the viewer chose in chat, or <c>null</c> to use their sub tier.</summary>
    public string? Color { get; set; }

    /// <summary>The viewer's latest sub tier, if any.</summary>
    public string Tier { get; set; } = "";

    /// <summary>How many times the Junimo visited.</summary>
    public int Visits { get; set; }

    /// <summary>The day of the first visit, as days since the save started.</summary>
    public int FirstVisitDay { get; set; }

    /// <summary>How many subs the viewer gifted in total.</summary>
    public int GiftedSubs { get; set; }

    /// <summary>How many months the viewer has been subscribed, according to their latest resub.</summary>
    public int Months { get; set; }
}

/// <summary>A Junimo waiting to visit, or visiting now.</summary>
internal sealed class JunimoVisit
{
    /// <summary>The viewer's account name, or <c>null</c> for an anonymous gifter.</summary>
    public string? Login { get; set; }

    /// <summary>The viewer's name with only safe characters, or an empty string if it's blocked or they're anonymous.</summary>
    public string UserName { get; set; } = "";

    public VisitReason Reason { get; set; }
    public string Tier { get; set; } = "";

    /// <summary>How many subs were gifted, or how many months the viewer has been subscribed.</summary>
    public int Count { get; set; }

    /// <summary>Whether the visit already started and was counted, but was interrupted.</summary>
    public bool HasArrived { get; set; }
}

/// <summary>The Junimos for a save.</summary>
internal sealed class JunimoVisitsData
{
    /// <summary>Every viewer Junimo, including those which haven't visited yet because they're waiting.</summary>
    public List<JunimoRecord> Junimos { get; set; } = new();

    /// <summary>The visits waiting their turn, oldest first.</summary>
    public List<JunimoVisit> Queue { get; set; } = new();

    /// <summary>The visits in progress. If the game closes during a visit, it starts again the next time.</summary>
    public List<JunimoVisit> Visiting { get; set; } = new();
}
