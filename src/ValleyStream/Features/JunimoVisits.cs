using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;
using ValleyStream.Config;
using ValleyStream.Core;
using ValleyStream.Persistence;
using ValleyStream.Twitch;

namespace ValleyStream.Features;

/// <summary>Junimos with the names of viewers who subscribed visit the player.</summary>
/// <remarks>
/// The Junimos only exist in memory and are drawn as temporary sprites, so they're never part of the save, and removing the mod can't break it.
/// Visits waiting their turn are saved in the mod data, so they aren't lost if the game closes.
/// </remarks>
internal sealed class JunimoVisits
{
    private const string DataName = "junimo-visits";

    /// <summary>The most visits which can wait their turn. Follows stop being queued well before this.</summary>
    private const int MaxQueued = 200;

    /// <summary>The most visits which can wait their turn before follows are ignored, so follow bots can't fill the queue.</summary>
    private const int MaxQueuedForFollows = 10;

    /// <summary>The time between two Junimos appearing.</summary>
    private static readonly TimeSpan TimeBetweenArrivals = TimeSpan.FromSeconds(3);

    /// <summary>The time each viewer must wait between chat commands.</summary>
    private static readonly TimeSpan CommandCooldown = TimeSpan.FromSeconds(5);

    private readonly FeatureContext Context;
    private readonly ModConfig Config;
    private readonly List<VisitingJunimo> Visitors = new();
    private readonly Dictionary<string, DateTime> LastCommands = new();

    private JunimoVisitsData Data = new();
    private DateTime NextArrival;
    private bool ShowNameTags = true;

    public JunimoVisits(FeatureContext context, ModConfig config)
    {
        this.Context = context;
        this.Config = config;
    }

    /// <summary>The Junimos which visited, for the album.</summary>
    public IEnumerable<JunimoRecord> Album => this.Data.Junimos.Where(junimo => junimo.Visits > 0);

    /// <summary>Register the game events and console commands.</summary>
    public void Register()
    {
        IModEvents events = this.Context.Helper.Events;
        events.GameLoop.SaveLoaded += this.OnSaveLoaded;
        events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        events.GameLoop.DayEnding += (_, _) => this.SendAllHome();
        events.GameLoop.Saving += (_, _) => this.SendAllHome();
        events.Display.RenderedWorld += this.OnRenderedWorld;
        events.Input.ButtonsChanged += this.OnButtonsChanged;
        this.Context.OnSaveClosed(() =>
        {
            this.RemoveAll();
            this.Data = new JunimoVisitsData();
            this.LastCommands.Clear();
        });

        this.Context.Helper.ConsoleCommands.Add("vs_junimos", this.Context.Translate("command.junimos.description"), this.OnJunimosCommand);
    }

    /// <summary>Add a visit to the queue. Only call this when the game is in a safe state.</summary>
    public void QueueVisit(ViewerRequest request)
    {
        string? login = request.UserLogin?.ToLowerInvariant();
        bool isFollow = request.Reason == VisitReason.Follow;

        // A follow only brings a Junimo the first time, so unfollowing and following again does nothing.
        if (isFollow && (login is null || this.Data.Queue.Count >= MaxQueuedForFollows || this.GetRecord(login) is not null || this.IsQueuedOrVisiting(login)))
            return;
        if (this.Data.Queue.Count >= MaxQueued)
        {
            this.Context.Monitor.Log($"Too many Junimos are waiting, so the visit from {login ?? "an anonymous gifter"} was skipped.", LogLevel.Warn);
            return;
        }

        string name = this.Context.GetSafeName(request);
        if (name.Length > 0 && this.Context.Filter.IsBlocked(name))
        {
            this.Context.Monitor.Log($"The name of the viewer '{login}' has blocked words, so their Junimo won't show it.", LogLevel.Info);
            name = "";
        }

        this.Data.Queue.Add(new JunimoVisit
        {
            Login = login,
            UserName = name,
            Reason = request.Reason,
            Tier = request.Tier,
            Count = request.Count
        });
        this.Save();
        this.Context.Monitor.Log($"Queued a Junimo visit from {login ?? "an anonymous gifter"} ({request.Reason}).", LogLevel.Trace);
    }

    /// <summary>Handle Junimo chat commands. This must be called from the game loop.</summary>
    public void HandleChat(ChatMessageEvent chat)
    {
        JunimoVisitsConfig options = this.Config.JunimoVisits;
        if (!options.Enabled || chat.User is null || !StardewModdingAPI.Context.IsWorldReady || !StardewModdingAPI.Context.IsMainPlayer)
            return;

        string[] parts = chat.Text.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !parts[0].StartsWith('!'))
            return;

        string command = parts[0][1..];
        string login = chat.User.Login.ToLowerInvariant();
        bool isColor = options.ChatColors && IsCommand(options.ColorCommands, command) && parts.Length > 1;
        bool isWave = options.ChatReactions && IsCommand(options.WaveCommands, command);
        bool isDance = options.ChatReactions && IsCommand(options.DanceCommands, command);
        if (!isColor && !isWave && !isDance)
            return;

        DateTime now = DateTime.UtcNow;
        if (this.LastCommands.TryGetValue(login, out DateTime last) && now - last < CommandCooldown)
            return;
        this.LastCommands[login] = now;

        if (isColor)
            this.SetColor(login, parts[1]);
        else
        {
            foreach (VisitingJunimo junimo in this.Visitors.Where(junimo => junimo.Visit.Login == login))
            {
                if (isWave)
                    junimo.Wave();
                else
                    junimo.Dance();
            }
        }
    }

    /// <summary>Change the color of a viewer's Junimo, if they have one.</summary>
    private void SetColor(string login, string colorName)
    {
        string? color = JunimoColors.Parse(colorName);
        if (color is null)
            return;

        // Only viewers with a Junimo can choose its color, so anyone in chat can't fill the data.
        JunimoRecord? record = this.GetRecord(login);
        if (record is null)
        {
            JunimoVisit? visit = this.Data.Queue.Concat(this.Visitors.Select(junimo => junimo.Visit)).FirstOrDefault(visit => visit.Login == login);
            if (visit is null)
                return;
            record = this.AddRecord(visit);
        }

        record.Color = color;
        this.Save();

        foreach (VisitingJunimo junimo in this.Visitors.Where(junimo => junimo.Visit.Login == login))
        {
            junimo.Color = this.GetColor(junimo.Visit);
            junimo.Wave();
        }
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        if (!StardewModdingAPI.Context.IsMainPlayer)
            return;

        this.RemoveAll();
        this.Data = this.Context.Store.Load<JunimoVisitsData>(DataName);
        if (this.Data.Visiting.Count > 0)
        {
            this.Data.Queue.InsertRange(0, this.Data.Visiting);
            this.Data.Visiting.Clear();
            this.Save();
        }
        this.NextArrival = DateTime.UtcNow + TimeBetweenArrivals;
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (StardewModdingAPI.Context.ScreenId != 0 || !StardewModdingAPI.Context.IsWorldReady || !StardewModdingAPI.Context.IsMainPlayer)
            return;

        JunimoVisitsConfig options = this.Config.JunimoVisits;
        GameLocation location = Game1.currentLocation;
        bool canBeHere = CanVisit(location);
        bool isPlaying = StardewModdingAPI.Context.IsPlayerFree && !Game1.eventUp;

        // update the visitors
        foreach (VisitingJunimo junimo in this.Visitors.ToArray())
        {
            if (junimo.IsGone)
            {
                this.Visitors.Remove(junimo);
                continue;
            }

            // follow the player to places where Junimos can visit, and wait for them otherwise
            if (!object.ReferenceEquals(junimo.Location, location))
            {
                if (!canBeHere || !SafeStateGate.IsSafe())
                    continue;

                junimo.Location.temporarySprites.Remove(junimo.Drawable);
                junimo.MoveTo(location, FindArrivalTile(location));
            }

            if (!location.temporarySprites.Contains(junimo.Drawable))
                location.temporarySprites.Add(junimo.Drawable);

            if (isPlaying)
            {
                junimo.Update(Game1.currentGameTime, Game1.player, advanceTimer: true);
                if (junimo.SecondsLeft <= 0 && SafeStateGate.IsSafe())
                    this.SendHome(junimo);
            }
        }

        // start the next visit
        if (options.Enabled && canBeHere && this.Data.Queue.Count > 0 && this.Visitors.Count < options.MaxVisible && DateTime.UtcNow >= this.NextArrival && SafeStateGate.IsSafe())
            this.StartVisit(location);
    }

    private void StartVisit(GameLocation location)
    {
        JunimoVisitsConfig options = this.Config.JunimoVisits;
        JunimoVisit visit = this.Data.Queue[0];
        this.Data.Queue.RemoveAt(0);

        // remember the viewer's Junimo, unless it already arrived before the visit was interrupted
        if (!visit.HasArrived && visit.Login is not null)
        {
            JunimoRecord record = this.GetRecord(visit.Login) ?? this.AddRecord(visit);
            if (visit.UserName.Length > 0)
                record.UserName = visit.UserName;
            if (visit.Tier.Length > 0)
                record.Tier = visit.Tier;
            if (record.Visits == 0)
                record.FirstVisitDay = SDate.Now().DaysSinceStart;
            record.Visits++;
            if (visit.Reason == VisitReason.GiftedSubs)
                record.GiftedSubs += visit.Count;
            if (visit.Reason == VisitReason.Resub)
                record.Months = Math.Max(record.Months, visit.Count);
        }

        bool isReturn = visit.HasArrived;
        visit.HasArrived = true;
        this.Data.Visiting.Add(visit);
        this.Save();

        VisitingJunimo junimo = new(visit, location, FindArrivalTile(location), this.GetColor(visit), options.VisitSeconds, options.HelpWithCrops);
        this.Visitors.Add(junimo);
        location.temporarySprites.Add(junimo.Drawable);
        junimo.Appear();
        this.NextArrival = DateTime.UtcNow + TimeBetweenArrivals;

        if (!isReturn)
            this.Context.Announce(this.GetArrivalKey(visit), new { user = this.GetDisplayName(visit), count = visit.Count });
    }

    /// <summary>End a visit, and leave the gift if enabled.</summary>
    private void SendHome(VisitingJunimo junimo)
    {
        JunimoVisitsConfig options = this.Config.JunimoVisits;
        if (options.LeaveGift)
        {
            // the viewer already paid, so use the default items if the streamer's list has no valid ones
            string? itemId = this.Context.ChooseItem(options.GiftItemIds) ?? this.Context.ChooseItem(new JunimoVisitsConfig().GiftItemIds);
            if (itemId is not null)
                LeaveGift(junimo, ItemRegistry.Create(itemId), options.WrapGift);
        }

        junimo.Disappear();
        this.Visitors.Remove(junimo);
        this.Data.Visiting.Remove(junimo.Visit);
        this.Save();
    }

    /// <summary>Send every Junimo home right away, before the day ends. Their visits continue the next day, without counting again.</summary>
    private void SendAllHome()
    {
        if (this.Visitors.Count == 0)
            return;

        this.Data.Queue.InsertRange(0, this.Data.Visiting);
        this.Data.Visiting.Clear();
        this.Save();

        foreach (VisitingJunimo junimo in this.Visitors)
        {
            junimo.Disappear(effects: false);
            junimo.Location.temporarySprites.Remove(junimo.Drawable);
        }
        this.Visitors.Clear();
    }

    /// <summary>Remove the Junimos without effects, when the save is closed or reloaded.</summary>
    private void RemoveAll()
    {
        foreach (VisitingJunimo junimo in this.Visitors)
            junimo.Location.temporarySprites.Remove(junimo.Drawable);
        this.Visitors.Clear();
    }

    /// <summary>Draw the name tags above the world, so trees and roofs don't hide them.</summary>
    private void OnRenderedWorld(object? sender, RenderedWorldEventArgs e)
    {
        if (!this.ShowNameTags || Game1.eventUp || StardewModdingAPI.Context.ScreenId != 0)
            return;

        foreach (VisitingJunimo junimo in this.Visitors)
        {
            if (junimo.IsGone || !object.ReferenceEquals(junimo.Location, Game1.currentLocation))
                continue;

            string name = GameFont.RemoveMissing(this.GetDisplayName(junimo.Visit), Game1.smallFont);
            string? label = junimo.Visit.Reason == VisitReason.GiftedSubs && junimo.Visit.Count > 0
                ? GameFont.RemoveMissing(this.Context.Translate("junimo.tag.gifted", new { count = junimo.Visit.Count }), Game1.smallFont)
                : null;

            Vector2 position = Game1.GlobalToLocal(Game1.viewport, junimo.HeadPosition);
            if (label is not null)
                position = DrawCentered(e, label, position, 0.75f, Color.White * 0.9f);
            DrawCentered(e, name, position, 1f, junimo.Color);
        }
    }

    /// <summary>Draw text centered above a position, and return the position above the text.</summary>
    private static Vector2 DrawCentered(RenderedWorldEventArgs e, string text, Vector2 bottom, float scale, Color color)
    {
        Vector2 size = Game1.smallFont.MeasureString(text) * scale;
        Vector2 position = new(bottom.X - (size.X / 2), bottom.Y - size.Y);
        Utility.drawTextWithShadow(e.SpriteBatch, text, Game1.smallFont, position, color, scale, layerDepth: 1f);
        return new Vector2(bottom.X, position.Y + 4);
    }

    private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
    {
        KeybindList key = this.Config.JunimoVisits.NameTagKey;
        if (!StardewModdingAPI.Context.IsWorldReady || !key.JustPressed() || Game1.activeClickableMenu is not null)
            return;

        this.Context.Helper.Input.SuppressActiveKeybinds(key);
        this.ShowNameTags = !this.ShowNameTags;
        this.Context.ShowHudMessage(this.Context.Translate(this.ShowNameTags ? "junimo.tags-shown" : "junimo.tags-hidden"));
    }

    /// <summary>Handles the <c>vs_junimos</c> console command.</summary>
    private void OnJunimosCommand(string command, string[] args)
    {
        if (!this.Context.CheckCanUse())
            return;

        string action = args.Length > 0 ? args[0].ToLowerInvariant() : "list";
        switch (action)
        {
            case "list":
                string Describe(JunimoVisit visit) => $"{this.GetDisplayName(visit)} ({visit.Reason})";
                this.Context.Monitor.Log(this.Context.Translate("command.junimos.list", new
                {
                    visiting = this.Visitors.Count > 0 ? string.Join(", ", this.Visitors.Select(junimo => Describe(junimo.Visit))) : "-",
                    waiting = this.Data.Queue.Count > 0 ? string.Join(", ", this.Data.Queue.Select(Describe)) : "-",
                    album = this.Album.Count()
                }), LogLevel.Info);
                break;

            case "home":
                foreach (VisitingJunimo junimo in this.Visitors.ToArray())
                    this.SendHome(junimo);
                this.Context.Monitor.Log(this.Context.Translate("command.junimos.sent-home"), LogLevel.Info);
                break;

            case "clear":
                int count = this.Data.Queue.Count;
                this.Data.Queue.Clear();
                this.Save();
                this.Context.Monitor.Log(this.Context.Translate("command.junimos.cleared", new { count }), LogLevel.Info);
                break;

            default:
                this.Context.Monitor.Log(this.Context.Translate("command.junimos.description"), LogLevel.Info);
                break;
        }
    }

    /// <summary>Whether Junimos can visit the player in a location.</summary>
    private static bool CanVisit(GameLocation? location)
    {
        return
            location is not null
            && location.IsOutdoors
            && location is not MineShaft and not VolcanoDungeon
            && !location.IsTemporary
            && !Game1.isFestival();
    }

    /// <summary>Find a tile near the player where a Junimo can appear.</summary>
    private static Vector2 FindArrivalTile(GameLocation location)
    {
        Vector2 center = Game1.player.Tile;
        for (int attempt = 0; attempt < 20; attempt++)
        {
            Vector2 tile = center + new Vector2(Game1.random.Next(-2, 3), Game1.random.Next(-2, 3));
            if (tile != center && location.isTileOnMap(tile) && location.isTilePassable(tile))
                return tile;
        }

        return center;
    }

    /// <summary>Leave a gift next to the Junimo, in a gift box if possible.</summary>
    private static void LeaveGift(VisitingJunimo junimo, Item item, bool wrap)
    {
        GameLocation location = junimo.Location;
        if (wrap)
        {
            foreach (Vector2 tile in Utility.getAdjacentTileLocations(junimo.Tile).Prepend(junimo.Tile))
            {
                // skip tilled soil and other terrain, so the box never covers a crop
                if (location.isTileOnMap(tile) && !location.objects.ContainsKey(tile) && !location.terrainFeatures.ContainsKey(tile) && location.CanItemBePlacedHere(tile))
                {
                    location.objects.Add(tile, new Chest(new List<Item> { item }, tile, giftbox: true));
                    return;
                }
            }
        }

        // drop it next to the player, so it's picked up right away if there's room
        Game1.createItemDebris(item, Game1.player.getStandingPosition(), -1, location);
    }

    private string GetArrivalKey(JunimoVisit visit)
    {
        return visit.Reason switch
        {
            VisitReason.Resub when visit.Count > 1 => "junimo.arrived.resub",
            VisitReason.GiftedSubs when visit.Count > 1 => "junimo.arrived.gifted-many",
            VisitReason.GiftedSubs => "junimo.arrived.gifted-one",
            VisitReason.Follow => "junimo.arrived.follow",
            _ => "junimo.arrived.sub"
        };
    }

    private string GetDisplayName(JunimoVisit visit)
    {
        if (visit.UserName.Length > 0)
            return visit.UserName;
        return this.Context.Translate(visit.Login is null ? "junimo.anonymous" : "junimo.unnamed");
    }

    private Color GetColor(JunimoVisit visit)
    {
        JunimoRecord? record = visit.Login is null ? null : this.GetRecord(visit.Login);
        return JunimoColors.Get(record?.Color, visit.Tier.Length > 0 ? visit.Tier : record?.Tier ?? "", isAnonymous: visit.Login is null);
    }

    private JunimoRecord? GetRecord(string login) => this.Data.Junimos.FirstOrDefault(junimo => junimo.Login == login);

    private JunimoRecord AddRecord(JunimoVisit visit)
    {
        JunimoRecord record = new() { Login = visit.Login!, UserName = visit.UserName, Tier = visit.Tier };
        this.Data.Junimos.Add(record);
        return record;
    }

    private bool IsQueuedOrVisiting(string login)
    {
        return this.Data.Queue.Any(visit => visit.Login == login) || this.Visitors.Any(junimo => junimo.Visit.Login == login);
    }

    private void Save() => this.Context.Store.Save(DataName, this.Data);

    private static bool IsCommand(IEnumerable<string> names, string command)
    {
        return names.Any(name => string.Equals(name?.Trim().TrimStart('!'), command, StringComparison.OrdinalIgnoreCase));
    }
}
