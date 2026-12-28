using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using ValleyStream.Config;
using ValleyStream.Core;
using ValleyStream.Persistence;

namespace ValleyStream.Features;

/// <summary>Delivers viewer messages as letters in the mailbox the next day.</summary>
internal sealed class ViewerMail
{
    private const string DataName = "viewer-mail";

    private readonly FeatureContext Context;
    private readonly ModConfig Config;
    private readonly ReviewQueue<ViewerLetter> Review;

    /// <summary>The letters for the loaded save, including those already read so they stay in the collections menu.</summary>
    private ViewerMailData Data = new();

    public ViewerMail(FeatureContext context, ModConfig config)
    {
        this.Context = context;
        this.Config = config;
        this.Review = new ReviewQueue<ViewerLetter>(
            context,
            "vs_mail",
            titleKey: "review-menu.letter",
            getMenuKey: () => config.Review.MenuKey,
            getItems: () => this.Data.Letters,
            describe: letter => $"{this.GetDisplayName(letter)}: {this.GetText(letter)}",
            onApproved: letter => letter.ApprovedDay = Today,
            save: this.Save
        );
    }

    /// <summary>Get the letters waiting for approval.</summary>
    public IEnumerable<ReviewEntry> GetWaiting() => this.Review.GetEntries();

    private static int Today => SDate.Now().DaysSinceStart;

    /// <summary>Register the game events and console commands.</summary>
    public void Register()
    {
        IModEvents events = this.Context.Helper.Events;
        events.Content.AssetRequested += this.OnAssetRequested;
        events.GameLoop.SaveLoaded += this.OnSaveLoaded;
        events.GameLoop.DayStarted += this.OnDayStarted;
        this.Context.OnSaveClosed(() => this.Data = new ViewerMailData());

        this.Review.Register();

        // show the newest viewer letters first
        new LetterCollection(this.Context, () => this.Data.Letters.Select(letter => letter.Id).Reverse()).Register();
    }

    /// <summary>Create a letter with the viewer's text. Only call this when the game is in a safe state.</summary>
    public void SendLetter(ViewerRequest request)
    {
        ViewerMailConfig options = this.Config.ViewerMail;

        // Filter before splitting long words, so that can't be used to hide a blocked word.
        string text = LetterText.CleanText(request.Text, GameFont.CanDrawInLetter);
        bool hasBlockedWords = this.Context.Filter.IsBlocked(text);
        string? gift = Random.Shared.Next(100) < options.GiftChance ? this.Context.ChooseItem(options.GiftItemIds) : null;

        this.AddLetter(request, LetterText.BreakLongWords(text), gift, isChatGift: false, needsApproval: options.RequireApproval, hasBlockedWords);
    }

    /// <summary>Send an item with a standard message. Only call this when the game is in a safe state.</summary>
    public void SendGift(ViewerRequest request, string itemId)
    {
        this.AddLetter(request, text: "", itemId, isChatGift: true, needsApproval: false, hasBlockedWords: false);
    }

    private void AddLetter(ViewerRequest request, string text, string? giftItemId, bool isChatGift, bool needsApproval, bool hasBlockedWords)
    {
        string name = this.Context.GetSafeName(request);
        hasBlockedWords |= this.Context.Filter.IsBlocked(name);
        ViewerLetter letter = new()
        {
            Id = $"{this.Context.ModId}_Letter_{Guid.NewGuid():N}",
            Number = this.Review.GetNextNumber(),
            UserName = name,
            Text = text,
            GiftItemId = giftItemId,
            IsChatGift = isChatGift,
            IsApproved = !needsApproval && !hasBlockedWords,
            HasBlockedWords = hasBlockedWords,
            ApprovedDay = Today
        };
        this.Data.Letters.Add(letter);
        this.Save();

        if (letter.IsApproved)
            this.Context.Announce(isChatGift ? "gift.received" : "mail.received", new { user = this.GetDisplayName(letter) });
        else
            this.Review.AnnounceWaiting(letter);
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        if (!StardewModdingAPI.Context.IsMainPlayer)
            return;

        // The letters may be from a later day if an older save was restored.
        this.Data = this.Context.Store.Load<ViewerMailData>(DataName);
        foreach (ViewerLetter letter in this.Data.Letters)
            letter.ApprovedDay = Math.Min(letter.ApprovedDay, Today);
    }

    /// <summary>Deliver the letters which are due.</summary>
    /// <remarks>This checks what the save already has, so letters aren't lost or repeated if the player quits without saving.</remarks>
    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        if (!StardewModdingAPI.Context.IsMainPlayer || this.Data.Letters.Count == 0)
            return;

        this.Context.Helper.GameContent.InvalidateCache("Data/mail");
        foreach (ViewerLetter letter in this.Data.Letters)
        {
            bool isDue = letter.IsApproved && letter.ApprovedDay < Today;
            if (isDue && !Game1.player.mailReceived.Contains(letter.Id) && !Game1.player.mailbox.Contains(letter.Id))
                Game1.player.mailbox.Add(letter.Id);
        }
    }

    /// <summary>Add the letter text to the game data.</summary>
    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (!e.NameWithoutLocale.IsEquivalentTo("Data/mail"))
            return;

        e.Edit(asset =>
        {
            IDictionary<string, string> mail = asset.AsDictionary<string, string>().Data;
            foreach (ViewerLetter letter in this.Data.Letters.Where(letter => letter.IsApproved))
            {
                string user = this.GetDisplayName(letter);
                mail[letter.Id] = LetterText.Build(
                    body: this.Context.Translate("mail.letter.body", new { text = this.GetText(letter), user }),
                    title: this.Context.Translate(letter.IsChatGift ? "gift.letter.title" : "mail.letter.title", new { user }),
                    giftItemId: letter.GiftItemId
                );
            }
        });
    }

    private void Save() => this.Context.Store.Save(DataName, this.Data);

    private string GetDisplayName(ViewerLetter letter)
    {
        return letter.UserName.Length > 0 ? letter.UserName : this.Context.Translate("mail.unknown-user");
    }

    private string GetText(ViewerLetter letter)
    {
        if (letter.Text.Length > 0)
            return letter.Text;
        return this.Context.Translate(letter.IsChatGift ? "gift.letter.text" : "mail.letter.default-text");
    }
}
