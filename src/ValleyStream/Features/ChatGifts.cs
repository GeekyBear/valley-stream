using ValleyStream.Config;
using ValleyStream.Core;

namespace ValleyStream.Features;

/// <summary>Sends items from a list curated by the streamer. They arrive by mail the next day.</summary>
internal sealed class ChatGifts
{
    private readonly FeatureContext Context;
    private readonly ModConfig Config;
    private readonly ViewerMail Mail;

    public ChatGifts(FeatureContext context, ModConfig config, ViewerMail mail)
    {
        this.Context = context;
        this.Config = config;
        this.Mail = mail;
    }

    /// <summary>Send a random gift from a viewer. Only call this when the game is in a safe state.</summary>
    public void SendGift(ViewerRequest request)
    {
        // The viewer already paid, so use the default items if the streamer's list has no valid ones.
        string? itemId = this.Context.ChooseItem(this.Config.ChatGifts.ItemIds) ?? this.Context.ChooseItem(new ChatGiftsConfig().ItemIds);
        if (itemId is not null)
            this.Mail.SendGift(request, itemId);
    }
}
