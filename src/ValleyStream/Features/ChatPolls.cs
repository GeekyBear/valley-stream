using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using ValleyStream.Config;
using ValleyStream.Core;
using ValleyStream.Twitch;

namespace ValleyStream.Features;

/// <summary>Runs chat polls started by the streamer and shows the result on screen. This never changes the save.</summary>
internal sealed class ChatPolls
{
    public const int MinSeconds = 10;
    public const int MaxSeconds = 600;
    public const int MinOptions = 2;
    public const int MaxOptions = 4;

    private const int MaxTextWidth = 400;

    private readonly FeatureContext Context;
    private readonly ModConfig Config;

    /// <summary>The poll being shown, which may have ended.</summary>
    private Poll? Poll;
    private bool IsOpen;

    /// <summary>When the poll ends, or when its result is hidden if it already ended.</summary>
    private DateTime Deadline;

    public ChatPolls(FeatureContext context, ModConfig config)
    {
        this.Context = context;
        this.Config = config;
    }

    /// <summary>Register the game events and console commands.</summary>
    public void Register()
    {
        this.Context.Helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        this.Context.OnSaveClosed(this.Clear);
        this.Context.Helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
        this.Context.Helper.Events.Display.RenderedHud += this.OnRenderedHud;
        this.Context.Helper.ConsoleCommands.Add("vs_poll", this.Context.Translate("command.poll.description"), this.OnPollCommand);
    }

    /// <summary>Count a chat message if it's a vote. This is safe in any game state, but must be called from the game loop.</summary>
    public void HandleChat(ChatMessageEvent chat)
    {
        if (this.IsOpen && chat.User is not null)
            this.Poll?.TryVote(chat.User.Login, chat.Text);
    }

    /// <summary>Handles the <c>vs_poll</c> console command.</summary>
    private void OnPollCommand(string command, string[] args)
    {
        if (args.Length == 1 && args[0].Equals("stop", StringComparison.OrdinalIgnoreCase))
        {
            if (this.IsOpen)
                this.EndPoll();
            else
                this.Log("command.poll.none");
            return;
        }

        if (!this.Config.ChatPolls.Enabled)
            this.Log("command.poll.disabled");
        else if (!this.Context.CheckCanUse())
            return;
        else if (this.IsOpen)
            this.Log("command.poll.already-open");
        else if (args.Length is < 2 + MinOptions or > 2 + MaxOptions || args.Any(string.IsNullOrWhiteSpace) || !int.TryParse(args[0], out int seconds) || seconds is < MinSeconds or > MaxSeconds)
            this.Log("command.poll.description");
        else
            this.StartPoll(args[1], args.Skip(2).ToArray(), seconds);
    }

    /// <summary>Open the menu to start a poll, or ask whether to end the current one.</summary>
    private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
    {
        if (!this.Config.ChatPolls.Enabled || !this.Config.ChatPolls.MenuKey.JustPressed() || !SafeStateGate.IsSafe())
            return;

        this.Context.Helper.Input.SuppressActiveKeybinds(this.Config.ChatPolls.MenuKey);
        if (!this.IsOpen)
        {
            Game1.activeClickableMenu = new PollMenu(this.Context, this.StartPoll);
            return;
        }

        Game1.currentLocation.createQuestionDialogue(
            this.Context.Translate("poll.confirm-end"),
            Game1.currentLocation.createYesNoResponses(),
            (_, answer) =>
            {
                if (answer == "Yes" && this.IsOpen)
                    this.EndPoll();
            }
        );
    }

    private void StartPoll(string question, string[] options, int seconds)
    {
        this.Poll = new Poll(
            GameFont.RemoveMissing(question, Game1.smallFont),
            options.Select(option => GameFont.RemoveMissing(option, Game1.smallFont))
        );
        this.IsOpen = true;
        this.Deadline = DateTime.UtcNow.AddSeconds(seconds);
        this.Log("poll.started", new { question });
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (this.Poll is null || DateTime.UtcNow < this.Deadline)
            return;

        if (this.IsOpen)
            this.EndPoll();
        else
            this.Clear();
    }

    private void EndPoll()
    {
        this.IsOpen = false;
        this.Deadline = DateTime.UtcNow.AddSeconds(this.Config.ChatPolls.ResultSeconds);
        this.Context.Monitor.Log($"{this.Poll!.Question} {this.GetResult(this.Poll)}", LogLevel.Info);
    }

    private void Clear()
    {
        this.Poll = null;
        this.IsOpen = false;
    }

    private string GetResult(Poll poll)
    {
        string[] winners = poll.GetWinners();
        return winners.Length switch
        {
            0 => this.Context.Translate("poll.no-votes"),
            1 => this.Context.Translate("poll.winner", new { option = winners[0] }),
            _ => this.Context.Translate("poll.tie", new { options = string.Join(", ", winners) })
        };
    }

    private void OnRenderedHud(object? sender, RenderedHudEventArgs e)
    {
        if (this.Poll is not { } poll)
            return;

        // get text
        int[] counts = poll.GetCounts();
        string[] winners = this.IsOpen ? Array.Empty<string>() : poll.GetWinners();
        List<(string Text, Color Color)> lines = new() { (poll.Question, Game1.textColor) };
        for (int i = 0; i < poll.Options.Count; i++)
        {
            int percent = poll.TotalVotes > 0 ? (int)Math.Round(counts[i] * 100d / poll.TotalVotes) : 0;
            lines.Add(($"!{i + 1} {poll.Options[i]}: {counts[i]} ({percent}%)", winners.Contains(poll.Options[i]) ? Color.DarkGreen : Game1.textColor));
        }
        lines.Add(this.IsOpen
            ? (this.Context.Translate("poll.time-left", new { seconds = Math.Max(0, (int)Math.Ceiling((this.Deadline - DateTime.UtcNow).TotalSeconds)) }), Color.DimGray)
            : (this.GetResult(poll), Color.DarkGreen)
        );

        // get layout
        const int padding = 24;
        const int lineGap = 4;
        SpriteFont font = Game1.smallFont;
        var blocks = lines
            .Select(line =>
            {
                string text = Game1.parseText(line.Text, font, MaxTextWidth);
                return (Text: text, line.Color, Size: font.MeasureString(text));
            })
            .ToArray();
        int width = (int)blocks.Max(block => block.Size.X) + (padding * 2);
        int height = (int)blocks.Sum(block => block.Size.Y + lineGap) - lineGap + (padding * 2);

        // draw below the top-left corner, where the game shows the mine level
        Vector2 position = new(16, 96);
        IClickableMenu.drawTextureBox(e.SpriteBatch, (int)position.X, (int)position.Y, width, height, Color.White);
        position += new Vector2(padding);
        foreach (var block in blocks)
        {
            Utility.drawTextWithShadow(e.SpriteBatch, block.Text, font, position, block.Color);
            position.Y += block.Size.Y + lineGap;
        }
    }

    private void Log(string key, object? tokens = null) => this.Context.Monitor.Log(this.Context.Translate(key, tokens), LogLevel.Info);
}
