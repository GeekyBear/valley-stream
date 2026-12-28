namespace ValleyStream.Persistence;

/// <summary>Something sent by a viewer which may need the streamer's approval. The text was already cleaned, so it's safe to show.</summary>
internal abstract class ReviewableItem
{
    /// <summary>The number used to approve or reject the item.</summary>
    public int Number { get; set; }

    public string UserName { get; set; } = "";
    public bool IsApproved { get; set; }

    /// <summary>Whether the original text had blocked words when it arrived.</summary>
    public bool HasBlockedWords { get; set; }
}

/// <summary>A letter from a viewer.</summary>
internal sealed class ViewerLetter : ReviewableItem
{
    /// <summary>The unique mail ID.</summary>
    public string Id { get; set; } = "";

    public string Text { get; set; } = "";
    public string? GiftItemId { get; set; }

    /// <summary>Whether the letter only delivers a gift, instead of a message.</summary>
    public bool IsChatGift { get; set; }

    /// <summary>The day the letter was approved, as days since the save started. It's delivered on a later day.</summary>
    public int ApprovedDay { get; set; }
}

/// <summary>A viewer waiting to have an animal named after them.</summary>
internal sealed class AnimalNameRequest : ReviewableItem
{
    /// <summary>The animal which got the name, if the game wasn't saved since then.</summary>
    public long? AnimalId { get; set; }
}

/// <summary>The letters for a save.</summary>
internal sealed class ViewerMailData
{
    public List<ViewerLetter> Letters { get; set; } = new();
}

/// <summary>The animal name requests for a save.</summary>
internal sealed class AnimalNamingData
{
    public List<AnimalNameRequest> Requests { get; set; } = new();
}
