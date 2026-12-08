using StardewModdingAPI;
using ValleyStream.Persistence;

namespace ValleyStream.Features;

/// <summary>A console command to approve or reject things sent by viewers.</summary>
internal sealed class ReviewCommand<TItem>
    where TItem : ReviewableItem
{
    private readonly FeatureContext Context;
    private readonly string Name;
    private readonly Func<List<TItem>> GetItems;
    private readonly Func<TItem, string> Describe;
    private readonly Action<TItem> OnApproved;
    private readonly Action Save;

    /// <param name="context">The shared services.</param>
    /// <param name="name">The command name.</param>
    /// <param name="getItems">Get all items, including those already approved.</param>
    /// <param name="describe">Get the text shown to the streamer for an item.</param>
    /// <param name="onApproved">Called for each approved item before saving.</param>
    /// <param name="save">Save changes to the items.</param>
    public ReviewCommand(FeatureContext context, string name, Func<List<TItem>> getItems, Func<TItem, string> describe, Action<TItem> onApproved, Action save)
    {
        this.Context = context;
        this.Name = name;
        this.GetItems = getItems;
        this.Describe = describe;
        this.OnApproved = onApproved;
        this.Save = save;
    }

    private string Usage => this.Context.Translate("command.review.description", new { command = this.Name });

    public void Register() => this.Context.Helper.ConsoleCommands.Add(this.Name, this.Usage, this.OnCommand);

    /// <summary>Get the number for a new item.</summary>
    public int GetNextNumber() => this.GetWaiting().Select(item => item.Number).DefaultIfEmpty(0).Max() + 1;

    /// <summary>Tell the streamer that an item needs approval. The game doesn't show its content, since it may not be suitable for the stream.</summary>
    public void AnnounceWaiting(TItem item)
    {
        this.Context.Monitor.Log(this.Context.Translate("review.waiting", new { number = item.Number, command = this.Name }), LogLevel.Info);
        this.Context.ShowHudMessage(this.Context.Translate("review.waiting.hud"));
    }

    private IEnumerable<TItem> GetWaiting() => this.GetItems().Where(item => !item.IsApproved);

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
        {
            this.Log("command.review.none");
            return;
        }

        if (isList)
        {
            foreach (TItem item in selected)
                this.Context.Monitor.Log($"#{item.Number} {this.Describe(item)}", LogLevel.Info);
            return;
        }

        foreach (TItem item in selected)
        {
            if (action == "approve")
            {
                item.IsApproved = true;
                this.OnApproved(item);
            }
            else
                this.GetItems().Remove(item);
        }
        this.Save();
        this.Log(action == "approve" ? "command.review.approved" : "command.review.rejected", new { count = selected.Length });
    }

    private void Log(string key, object? tokens = null) => this.Context.Monitor.Log(this.Context.Translate(key, tokens), LogLevel.Info);
}
