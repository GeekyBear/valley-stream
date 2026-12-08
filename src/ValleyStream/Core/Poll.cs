namespace ValleyStream.Core;

/// <summary>A poll where each viewer has one vote, which they can change until it ends.</summary>
internal sealed class Poll
{
    private readonly Dictionary<string, int> VotesByUser = new(StringComparer.OrdinalIgnoreCase);

    public Poll(string question, IEnumerable<string> options)
    {
        this.Question = question;
        this.Options = options.ToArray();
    }

    public string Question { get; }
    public IReadOnlyList<string> Options { get; }
    public int TotalVotes => this.VotesByUser.Count;

    /// <summary>Count a chat message as a vote if it starts with a valid option, like <c>!1</c>.</summary>
    public bool TryVote(string userLogin, string message)
    {
        string word = message.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        for (int i = 0; i < this.Options.Count; i++)
        {
            if (word == $"!{i + 1}")
            {
                this.VotesByUser[userLogin] = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>Get the number of votes for each option.</summary>
    public int[] GetCounts()
    {
        int[] counts = new int[this.Options.Count];
        foreach (int option in this.VotesByUser.Values)
            counts[option]++;
        return counts;
    }

    /// <summary>Get the options with the most votes. There may be several if they're tied, or none if nobody voted.</summary>
    public string[] GetWinners()
    {
        int[] counts = this.GetCounts();
        int max = counts.Max();
        return max == 0 ? Array.Empty<string>() : this.Options.Where((_, i) => counts[i] == max).ToArray();
    }
}
