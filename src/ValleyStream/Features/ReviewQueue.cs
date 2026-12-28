using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using ValleyStream.Persistence;

namespace ValleyStream.Features;

/// <summary>Something waiting for the streamer's approval.</summary>
/// <param name="Title">What it is, like a letter, and its number.</param>
/// <param name="Description">What the viewer sent. It may not be suitable for the stream.</param>
/// <param name="HasBlockedWords">Whether it has words blocked by the streamer.</param>
/// <param name="Approve">Approve it. This does nothing if it's no longer waiting.</param>
/// <param name="Reject">Remove it. This does nothing if it's no longer waiting.</param>
internal sealed record ReviewEntry(string Title, string Description, bool HasBlockedWords, Action Approve, Action Reject);

/// <summary>The things sent by viewers which wait for approval, and a console command to approve or reject them.</summary>
internal sealed class ReviewQueue<TItem>
    where TItem : ReviewableItem
{
    private readonly FeatureContext Context;
    private readonly string CommandName;
    private readonly string TitleKey;
    private readonly Func<KeybindList> GetMenuKey;
    private readonly Func<List<TItem>> GetItems;
    private readonly Func<TItem, string> Describe;
    private readonly Action<TItem> OnApproved;
    private readonly Action Save;

    /// <param name="context">The shared services.</param>
    /// <param name="commandName">The console command name.</param>
    /// <param name="titleKey">The translation key for an item's title in the review menu.</param>
    /// <param name="getMenuKey">Get the key which opens the review menu.</param>
    /// <param name="getItems">Get all items, including those already approved.</param>
    /// <param name="describe">Get the text shown to the streamer for an item.</param>
    /// <param name="onApproved">Called for each approved item before saving.</param>
    /// <param name="save">Save changes to the items.</param>
    public ReviewQueue(FeatureContext context, string commandName, string titleKey, Func<KeybindList> getMenuKey, Func<List<TItem>> getItems, Func<TItem, string> describe, Action<TItem> onApproved, Action save)
    {
        this.Context = context;
        this.CommandName = commandName;
        this.TitleKey = titleKey;
        this.GetMenuKey = getMenuKey;
        this.GetItems = getItems;
        this.Describe = describe;
        this.OnApproved = onApproved;
        this.Save = save;
    }

    private string Usage => this.Context.Translate("command.review.description", new { command = this.CommandName });

    /// <summary>Register the console command.</summary>
    public void Register() => this.Context.Helper.ConsoleCommands.Add(this.CommandName, this.Usage, this.OnCommand);

    /// <summary>Get the number for a new item.</summary>
    public int GetNextNumber() => this.GetWaiting().Select(item => item.Number).DefaultIfEmpty(0).Max() + 1;

    /// <summary>Get what's waiting for approval, oldest first.</summary>
    public IEnumerable<ReviewEntry> GetEntries()
    {
        return this.GetWaiting().Select(item =>
        {
            string description = this.Describe(item);
            return new ReviewEntry(
                Title: this.Context.Translate(this.TitleKey, new { number = item.Number }),
                Description: description,
                HasBlockedWords: item.HasBlockedWords || this.Context.Filter.IsBlocked(description),
                Approve: () => this.Approve(item),
                Reject: () => this.Reject(item)
            );
        });
    }

    /// <summary>Tell the streamer that an item needs approval. The game doesn't show its content, since it may not be suitable for the stream.</summary>
    public void AnnounceWaiting(TItem item)
    {
        this.Context.Monitor.Log(this.Context.Translate("review.waiting", new { number = item.Number, command = this.CommandName }), LogLevel.Info);

        KeybindList key = this.GetMenuKey();
        this.Context.ShowHudMessage(key.IsBound
            ? this.Context.Translate("review.waiting.hud-key", new { key = key.ToString() })
            : this.Context.Translate("review.waiting.hud")
        );
    }

    private IEnumerable<TItem> GetWaiting() => this.GetItems().Where(item => !item.IsApproved);

    private void Approve(params TItem[] items)
    {
        TItem[] waiting = this.GetWaiting().Intersect(items).ToArray();
        if (waiting.Length == 0)
            return;

        foreach (TItem item in waiting)
        {
            item.IsApproved = true;
            this.OnApproved(item);
        }
        this.Save();
        this.Log("command.review.approved", new { count = waiting.Length });
    }

    private void Reject(params TItem[] items)
    {
        TItem[] waiting = this.GetWaiting().Intersect(items).ToArray();
        if (waiting.Length == 0)
            return;

        foreach (TItem item in waiting)
            this.GetItems().Remove(item);
        this.Save();
        this.Log("command.review.rejected", new { count = waiting.Length });
    }

    private void OnCommand(string command, string[] args)
    {
        if (!this.Context.CheckCanUse())
            return;

        string action = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        bool isList = action == "list";
        if (!isList && (action is not ("approve" or "reject") || args.Length != 2))
        {
            this.Context.Monitor.Log(this.Usage, LogLevel.Info);
            return;
        }

        bool all = isList || args[1].Equals("all", StringComparison.OrdinalIgnoreCase);
        int number = !all && int.TryParse(args[1].TrimStart('#'), out int parsed) ? parsed : -1;
        TItem[] selected = this.GetWaiting().Where(item => all || item.Number == number).ToArray();
        if (selected.Length == 0)
            this.Log("command.review.none");
        else if (isList)
        {
            foreach (TItem item in selected)
                this.Context.Monitor.Log($"#{item.Number} {this.Describe(item)}", LogLevel.Info);
        }
        else if (action == "approve")
            this.Approve(selected);
        else
            this.Reject(selected);
    }

    private void Log(string key, object? tokens = null) => this.Context.Monitor.Log(this.Context.Translate(key, tokens), LogLevel.Info);
}
