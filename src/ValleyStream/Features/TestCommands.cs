using StardewModdingAPI;
using ValleyStream.Config;
using ValleyStream.Twitch;

namespace ValleyStream.Features;

/// <summary>Console commands which simulate Twitch events, to test the features without Twitch.</summary>
internal sealed class TestCommands
{
    private readonly FeatureContext Context;
    private readonly ModConfig Config;
    private readonly Action<TwitchEvent> QueueEvent;

    /// <param name="context">The shared services.</param>
    /// <param name="config">The mod options.</param>
    /// <param name="queueEvent">Handles an event the same way as a real one.</param>
    public TestCommands(FeatureContext context, ModConfig config, Action<TwitchEvent> queueEvent)
    {
        this.Context = context;
        this.Config = config;
        this.QueueEvent = queueEvent;
    }

    /// <summary>Register the console commands.</summary>
    public void Register()
    {
        this.Add("vs_test_event", "command.test-event.description", args => args.Length < 3 ? null : args[0].ToLowerInvariant() switch
        {
            "chat" => Chat(args[1], JoinFrom(args, 2)),
            "cheer" => Cheer(args[1], 100, JoinFrom(args, 2)),
            "redeem" => Redeem(args[1], "Test", JoinFrom(args, 2)),
            _ => null
        });

        this.Add("vs_test_mail", "command.test-mail.description", args => args.Length < 1 ? null : Redeem(args[0], this.Config.ViewerMail.RewardName, JoinFrom(args, 1)));
        this.Add("vs_test_vote", "command.test-vote.description", args => args.Length != 2 ? null : Chat(args[0], $"!{args[1].TrimStart('!')}"));
        this.Add("vs_test_name", "command.test-name.description", args => args.Length != 1 ? null : Redeem(args[0], this.Config.AnimalNaming.RewardName, ""));
        this.Add("vs_test_gift", "command.test-gift.description", args => args.Length switch
        {
            1 => Redeem(args[0], this.Config.ChatGifts.RewardName, ""),
            2 when int.TryParse(args[1], out int bits) => Cheer(args[0], bits, $"Cheer{bits}"),
            _ => null
        });
    }

    /// <summary>Add a command which queues the returned event, or shows its usage if that's null.</summary>
    private void Add(string name, string descriptionKey, Func<string[], TwitchEvent?> getEvent)
    {
        this.Context.Helper.ConsoleCommands.Add(name, this.Context.Translate(descriptionKey), (_, args) =>
        {
            if (getEvent(args) is { } twitchEvent)
                this.QueueEvent(twitchEvent);
            else
                this.Context.Monitor.Log(this.Context.Translate(descriptionKey), LogLevel.Info);
        });
    }

    private static string JoinFrom(string[] args, int index) => string.Join(" ", args.Skip(index));

    private static string NewId() => $"test-{Guid.NewGuid()}";

    private static TwitchEvent Chat(string user, string text) => new ChatMessageEvent(NewId(), new TwitchUser(user, user), DateTimeOffset.UtcNow, text);

    private static TwitchEvent Cheer(string user, int bits, string message) => new CheerEvent(NewId(), new TwitchUser(user, user), DateTimeOffset.UtcNow, bits, message);

    private static TwitchEvent Redeem(string user, string reward, string text) => new RewardRedeemedEvent(NewId(), new TwitchUser(user, user), DateTimeOffset.UtcNow, "test", reward, 100, text);
}
