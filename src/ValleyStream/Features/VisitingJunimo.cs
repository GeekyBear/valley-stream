using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.TerrainFeatures;
using ValleyStream.Persistence;

namespace ValleyStream.Features;

/// <summary>A Junimo visiting the player. It only exists in memory and is drawn as a temporary sprite, so it's never part of the save.</summary>
internal sealed class VisitingJunimo
{
    /// <summary>How far from the player the Junimo wanders, in tiles.</summary>
    private const int WanderRadius = 3;

    /// <summary>How far the player can get before the Junimo hurries after them, in tiles.</summary>
    private const int FollowDistance = 6;

    /// <summary>How far the player can get before the Junimo hops to them by magic, in tiles.</summary>
    private const int TeleportDistance = 14;

    /// <summary>How far from the player the Junimo looks for dry crops, in tiles.</summary>
    private const int HelpRadius = 6;

    /// <summary>How many crops a Junimo waters in each visit.</summary>
    private const int MaxWatered = 3;

    private const float WalkSpeed = 2f;
    private const float RunSpeed = 4.5f;
    private const float Gravity = 0.5f;

    /// <summary>The length of one beat of the dance, in seconds.</summary>
    private const float Beat = 0.35f;

    /// <summary>How many beats the dance lasts.</summary>
    private const int DanceBeats = 16;

    /// <summary>The music note emote in the game's emote sheet, which has four frames.</summary>
    private const int MusicNoteEmote = 56;

    /// <summary>How far the Junimo steps to each side while dancing, in pixels.</summary>
    private const float ShuffleDistance = 12f;

    /// <summary>The heart in the game's cursors texture, which the game shows when petting animals.</summary>
    private static readonly Rectangle HeartArea = new(211, 428, 7, 6);

    /// <summary>The walking frames for each direction, in the order the Junimo turns while spinning: down, right, up, left.</summary>
    private static readonly (int Frame, bool Flip)[] SpinFrames = { (0, false), (16, false), (32, false), (16, true) };

    private readonly AnimatedSprite Sprite = new("Characters\\Junimo", 0, 16, 16);
    private readonly bool CanHelp;

    private Vector2? Target;
    private Vector2? CropToWater;
    private int Watered;
    private float IdleSeconds;
    private float ActionSeconds;
    private Action ActionKind = Action.None;

    /// <summary>How long the current dance has lasted, in seconds.</summary>
    private float DanceSeconds;

    /// <summary>The last beat of the dance which was handled.</summary>
    private int LastBeat = -1;

    /// <summary>How far the Junimo is drawn to the side while dancing, without moving it.</summary>
    private float OffsetX;
    private float TargetOffsetX;
    private float JumpOffset;
    private float JumpVelocity;
    private bool Flip;

    /// <param name="visit">The visit, as saved.</param>
    /// <param name="location">Where the Junimo appears.</param>
    /// <param name="tile">The tile where it appears.</param>
    /// <param name="color">Its color.</param>
    /// <param name="seconds">How long it stays.</param>
    /// <param name="canHelp">Whether it waters a few dry crops.</param>
    public VisitingJunimo(JunimoVisit visit, GameLocation location, Vector2 tile, Color color, int seconds, bool canHelp)
    {
        this.Visit = visit;
        this.Location = location;
        this.Position = TileToFeet(tile);
        this.Color = color;
        this.SecondsLeft = seconds;
        this.CanHelp = canHelp;
        this.Drawable = new JunimoSprite(this);
    }

    private enum Action
    {
        None,
        Wave,
        Dance
    }

    public JunimoVisit Visit { get; }

    /// <summary>Where the Junimo is.</summary>
    public GameLocation Location { get; private set; }

    /// <summary>The pixel position of its feet.</summary>
    public Vector2 Position { get; private set; }

    public Color Color { get; set; }

    /// <summary>How long until it goes home.</summary>
    public float SecondsLeft { get; set; }

    /// <summary>Whether it's gone, so it should be removed from the location.</summary>
    public bool IsGone { get; private set; }

    /// <summary>The sprite added to the location to draw it.</summary>
    public TemporaryAnimatedSprite Drawable { get; }

    /// <summary>The tile the Junimo is standing on.</summary>
    public Vector2 Tile => new((int)(this.Position.X / Game1.tileSize), (int)(this.Position.Y / Game1.tileSize));

    /// <summary>The pixel position above its head, for the name tag. It's higher while dancing, to make room for the music note.</summary>
    public Vector2 HeadPosition => this.Position + new Vector2(this.OffsetX, -(Game1.tileSize + this.JumpOffset + (this.IsDancing ? 52 : 0)));

    private bool IsDancing => this.ActionKind == Action.Dance;

    /// <summary>Make it appear with a puff of smoke.</summary>
    public void Appear()
    {
        // waving plays the sound
        Utility.addSmokePuff(this.Location, this.Position - new Vector2(32, 64));
        this.Hop();
        this.Wave();
    }

    /// <summary>Make it disappear.</summary>
    /// <param name="effects">Whether to show a puff of smoke and play a sound.</param>
    public void Disappear(bool effects = true)
    {
        if (this.IsGone)
            return;

        if (effects)
        {
            Utility.addSmokePuff(this.Location, this.Position - new Vector2(32, 64));
            this.Location.playSound("junimoMeep1");
        }
        this.IsGone = true;
    }

    /// <summary>Move it next to the player in another location.</summary>
    public void MoveTo(GameLocation location, Vector2 tile)
    {
        this.Location = location;
        this.Position = TileToFeet(tile);
        this.Target = null;
        this.CropToWater = null;
        Utility.addSmokePuff(location, this.Position - new Vector2(32, 64));
    }

    public void Wave()
    {
        this.ActionKind = Action.Wave;
        this.ActionSeconds = 1.6f;
        this.Location.playSound("junimoMeep1");
    }

    /// <summary>Start the dance, unless it's already dancing.</summary>
    public void Dance()
    {
        if (this.IsDancing)
            return;

        this.ActionKind = Action.Dance;
        this.ActionSeconds = Beat * DanceBeats;
        this.DanceSeconds = 0;
        this.LastBeat = -1;
        this.Location.playSound("junimoMeep1");
    }

    /// <summary>Update its movement and animation. Only call this while the player is in the same location.</summary>
    /// <param name="time">The game time.</param>
    /// <param name="player">The player it's visiting.</param>
    /// <param name="advanceTimer">Whether its visit time should pass.</param>
    public void Update(GameTime time, Farmer player, bool advanceTimer)
    {
        float elapsed = (float)time.ElapsedGameTime.TotalSeconds;
        if (advanceTimer)
            this.SecondsLeft -= elapsed;

        this.UpdateJump();
        this.OffsetX = MathHelper.Lerp(this.OffsetX, this.IsDancing ? this.TargetOffsetX : 0, 0.3f);

        // teleport if the player is too far, like on a horse
        Vector2 playerFeet = player.getStandingPosition();
        float distance = Vector2.Distance(this.Position, playerFeet) / Game1.tileSize;
        if (distance > TeleportDistance)
        {
            this.MoveTo(this.Location, this.FindOpenTile(player.Tile) ?? player.Tile);
            return;
        }

        // wave or dance
        if (this.ActionKind != Action.None)
        {
            this.ActionSeconds -= elapsed;
            if (this.IsDancing)
                this.UpdateDance(time, elapsed);
            else
                this.Sprite.Animate(time, 44, 4, 150); // arms up

            if (this.ActionSeconds <= 0)
            {
                this.ActionKind = Action.None;
                this.Flip = false;
            }
            return;
        }

        // hurry after the player
        if (distance > FollowDistance && this.CropToWater is null)
            this.Target = this.FindOpenTile(player.Tile) is { } tile ? TileToFeet(tile) : playerFeet;

        // walk to a target
        if (this.Target is { } target)
        {
            if (this.MoveTowards(time, target, distance > FollowDistance ? RunSpeed : WalkSpeed))
            {
                this.Target = null;
                this.IdleSeconds = 0.5f + (Game1.random.NextSingle() * 1.5f);
                if (this.CropToWater is { } crop)
                    this.WaterCrop(crop);
                else if (Game1.random.NextDouble() < 0.3)
                    this.Hop();
            }
            return;
        }

        // wait a moment, then choose where to go next
        this.Sprite.Animate(time, 8, 4, 100);
        this.IdleSeconds -= elapsed;
        if (this.IdleSeconds > 0)
            return;

        if (this.CanHelp && this.Watered < MaxWatered && this.FindDryCrop(player.Tile) is { } dryCrop)
        {
            this.CropToWater = dryCrop;
            this.Target = TileToFeet(dryCrop);
        }
        else if (this.FindOpenTile(player.Tile) is { } tile)
            this.Target = TileToFeet(tile);
        else
            this.IdleSeconds = 1;
    }

    /// <summary>Draw the Junimo in the world.</summary>
    public void Draw(SpriteBatch spriteBatch)
    {
        if (this.IsGone || Game1.eventUp || !object.ReferenceEquals(Game1.currentLocation, this.Location))
            return;

        float layerDepth = Math.Max(0, this.Position.Y / 10000f);
        Vector2 feet = Game1.GlobalToLocal(Game1.viewport, this.Position + new Vector2(this.OffsetX, 0));

        // shadow, which shrinks while jumping
        float shadowScale = 2.5f - (this.JumpOffset / 40f);
        spriteBatch.Draw(Game1.shadowTexture, feet, Game1.shadowTexture.Bounds, Color.White * 0.6f, 0f, new Vector2(Game1.shadowTexture.Bounds.Center.X, Game1.shadowTexture.Bounds.Center.Y), Math.Max(1f, shadowScale), SpriteEffects.None, Math.Max(0, layerDepth - 0.0001f));

        // body
        this.Sprite.UpdateSourceRect();
        spriteBatch.Draw(this.Sprite.Texture, feet - new Vector2(0, this.JumpOffset), this.Sprite.SourceRect, this.Color, 0f, new Vector2(8, 15), Game1.pixelZoom, this.Flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, layerDepth);

        // music note bubble while dancing, like villagers' emotes
        if (this.IsDancing)
        {
            Texture2D emotes = Game1.emoteSpriteSheet;
            int frame = MusicNoteEmote + ((int)(this.DanceSeconds * 6) % 4);
            Rectangle source = new(frame * 16 % emotes.Width, frame * 16 / emotes.Width * 16, 16, 16);
            Vector2 bubble = feet - new Vector2(0, Game1.tileSize + this.JumpOffset - 4);
            spriteBatch.Draw(emotes, bubble, source, Color.White, 0f, new Vector2(8, 16), 3f, SpriteEffects.None, Math.Min(1f, layerDepth + 0.0001f));
        }
    }

    /// <param name="strength">The starting speed upwards. The default is a small hop.</param>
    private void Hop(float strength = 5f)
    {
        if (this.JumpOffset <= 0)
            this.JumpVelocity = strength;
    }

    private void UpdateJump()
    {
        if (this.JumpVelocity == 0 && this.JumpOffset <= 0)
            return;

        this.JumpOffset += this.JumpVelocity;
        this.JumpVelocity -= Gravity;
        if (this.JumpOffset <= 0)
        {
            this.JumpOffset = 0;
            this.JumpVelocity = 0;
        }
    }

    /// <summary>Animate the dance, which is a short routine in four parts of four beats each.</summary>
    private void UpdateDance(GameTime time, float elapsed)
    {
        this.DanceSeconds += elapsed;
        int beat = Math.Min(DanceBeats - 1, (int)(this.DanceSeconds / Beat));
        bool isNewBeat = beat != this.LastBeat;
        this.LastBeat = beat;

        switch (beat / 4)
        {
            // 1. spin: face each direction in turn, hopping on every beat
            case 0:
                this.SetFrame(SpinFrames[beat % 4]);
                if (isNewBeat)
                    this.Hop(3.5f);
                break;

            // 2. shuffle: step from side to side, with hearts
            case 1:
                bool toRight = beat % 2 == 1;
                this.TargetOffsetX = toRight ? ShuffleDistance : -ShuffleDistance;
                this.Flip = !toRight;
                this.Sprite.Animate(time, 16, 8, 70);
                if (isNewBeat && toRight)
                    this.AddHearts(1);
                break;

            // 3. fast spin, with sparkles in the Junimo's color
            case 2:
                this.TargetOffsetX = 0;
                this.SetFrame(SpinFrames[(int)(this.DanceSeconds / (Beat / 2)) % 4]);
                if (isNewBeat && beat == 8)
                    this.AddSparklesAround();
                break;

            // 4. finale: a big jump with arms up, and a burst of hearts and sparkles
            default:
                this.Flip = false;
                this.Sprite.Animate(time, 44, 4, 120);
                if (isNewBeat && beat == 12)
                {
                    this.Hop(8f);
                    this.Location.playSound("junimoMeep1");
                }
                if (isNewBeat && beat == 13)
                {
                    this.AddHearts(3);
                    this.AddSparklesAbove();
                }
                break;
        }
    }

    /// <summary>Show a single frame, like a pose.</summary>
    private void SetFrame((int Frame, bool Flip) pose)
    {
        this.Sprite.CurrentFrame = pose.Frame;
        this.Flip = pose.Flip;
    }

    /// <summary>Add hearts which float up from the Junimo and fade.</summary>
    private void AddHearts(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 position = this.Position + new Vector2(this.OffsetX - 10 + Game1.random.Next(-16, 17), -(Game1.tileSize * 3 / 4) - this.JumpOffset);
            this.Location.temporarySprites.Add(new TemporaryAnimatedSprite("LooseSprites\\Cursors", HeartArea, 2000f, 1, 0, position, false, false, 1f, 0.012f, Color.White, 3f, 0f, 0f, 0f)
            {
                motion = new Vector2((Game1.random.NextSingle() - 0.5f) * 1.2f, -1.2f - (Game1.random.NextSingle() * 0.6f)),
                delayBeforeAnimationStart = i * 120
            });
        }
    }

    /// <summary>The center of the Junimo's body, in pixels, where the sparkles are placed around.</summary>
    private Vector2 BodyCenter => this.Position + new Vector2(this.OffsetX, -(Game1.tileSize / 2f) - this.JumpOffset);

    /// <summary>Add sparkles which trace a U around the Junimo, from the top of one side to the top of the other.</summary>
    private void AddSparklesAround()
    {
        const int count = 12;
        const float halfWidth = 72; // pixels from the center to each side
        const float depth = 60; // how far the bottom of the U is below the center
        const float armHeight = 56; // how high the sides of the U go above the center

        // walk along the U: up the left side, around the bottom, and up the right side
        float arm = armHeight;
        float curve = MathF.PI * ((halfWidth + depth) / 2); // approximate length of the bottom half-ellipse
        float total = arm + curve + arm;
        for (int i = 0; i < count; i++)
        {
            float distance = total * i / (count - 1);
            Vector2 point;
            if (distance <= arm)
                point = new Vector2(-halfWidth, -armHeight + distance);
            else if (distance <= arm + curve)
            {
                float angle = MathF.PI * (1 - ((distance - arm) / curve)); // from left (π) to right (0)
                point = new Vector2(halfWidth * MathF.Cos(angle), depth * MathF.Sin(angle));
            }
            else
                point = new Vector2(halfWidth, -(distance - arm - curve));

            this.AddSparkle(this.BodyCenter + point + Jitter(6), delay: i * 45);
        }
    }

    /// <summary>Add a burst of sparkles above the Junimo, spread over an area about three tiles wide and two high.</summary>
    private void AddSparklesAbove()
    {
        const int columns = 4;
        const int rows = 3;
        const float width = 192;
        const float height = 120;
        const float lift = 72; // how far above the body center the middle of the area is

        // one sparkle in each cell of a grid, so they're spread out instead of bunched together
        float cellWidth = width / columns;
        float cellHeight = height / rows;
        Vector2 topLeft = this.BodyCenter - new Vector2(width / 2, lift + (height / 2));
        int[] order = Enumerable.Range(0, columns * rows).OrderBy(_ => Game1.random.Next()).ToArray();
        for (int i = 0; i < order.Length; i++)
        {
            int cell = order[i];
            Vector2 cellCenter = topLeft + new Vector2(((cell % columns) + 0.5f) * cellWidth, ((cell / columns) + 0.5f) * cellHeight);
            this.AddSparkle(cellCenter + Jitter(cellWidth / 3), delay: i * 50);
        }
    }

    /// <summary>Add one of the game's sparkles, in the Junimo's color.</summary>
    /// <param name="center">Where to center the sparkle, in pixels.</param>
    /// <param name="delay">How long to wait before showing it, in milliseconds.</param>
    private void AddSparkle(Vector2 center, int delay)
    {
        const int spriteSize = 64;
        this.Location.temporarySprites.Add(new TemporaryAnimatedSprite(Game1.random.Next(10, 12), center - new Vector2(spriteSize / 2f), this.Color, 8, false, 50f)
        {
            layerDepth = 1f,
            interval = 100f,
            delayBeforeAnimationStart = delay
        });
    }

    /// <summary>Get a small random offset, so the sparkles don't look too regular.</summary>
    private static Vector2 Jitter(float amount)
    {
        return new Vector2((Game1.random.NextSingle() - 0.5f) * 2 * amount, (Game1.random.NextSingle() - 0.5f) * 2 * amount);
    }

    /// <summary>Walk towards a position, and return whether it was reached.</summary>
    private bool MoveTowards(GameTime time, Vector2 target, float speed)
    {
        Vector2 offset = target - this.Position;
        if (offset.Length() <= speed)
        {
            this.Position = target;
            return true;
        }

        offset.Normalize();
        this.Position += offset * speed;

        // the same walking animations as the game's Junimos
        if (Math.Abs(offset.X) > Math.Abs(offset.Y))
        {
            this.Flip = offset.X < 0;
            this.Sprite.Animate(time, 16, 8, 50);
        }
        else
        {
            this.Flip = false;
            this.Sprite.Animate(time, offset.Y < 0 ? 32 : 0, 8, 50);
        }

        return false;
    }

    /// <summary>Find a random open tile near a tile, or <c>null</c> if there's none.</summary>
    private Vector2? FindOpenTile(Vector2 center)
    {
        for (int attempt = 0; attempt < 15; attempt++)
        {
            Vector2 tile = center + new Vector2(Game1.random.Next(-WanderRadius, WanderRadius + 1), Game1.random.Next(-WanderRadius, WanderRadius + 1));
            if (tile != center && this.Location.isTileOnMap(tile) && this.Location.isTilePassable(tile))
                return tile;
        }

        return null;
    }

    /// <summary>Find a crop near a tile which needs water, or <c>null</c> if there's none.</summary>
    private Vector2? FindDryCrop(Vector2 center)
    {
        foreach ((Vector2 tile, TerrainFeature feature) in this.Location.terrainFeatures.Pairs)
        {
            if (feature is HoeDirt dirt && dirt.crop is not null && dirt.needsWatering() && !dirt.isWatered() && Vector2.Distance(tile, center) <= HelpRadius)
                return tile;
        }

        return null;
    }

    private void WaterCrop(Vector2 tile)
    {
        this.CropToWater = null;
        if (!this.Location.terrainFeatures.TryGetValue(tile, out TerrainFeature? feature) || feature is not HoeDirt dirt || !dirt.needsWatering() || dirt.isWatered())
            return;

        dirt.state.Value = HoeDirt.watered;
        this.Watered++;
        this.Location.playSound("wateringCan");
        this.Location.temporarySprites.Add(new TemporaryAnimatedSprite(13, tile * Game1.tileSize, Color.White, 10, Game1.random.NextBool(), 70f, 0, Game1.tileSize, ((tile.Y * Game1.tileSize) + 32) / 10000f - 0.01f));
        this.Hop();
    }

    private static Vector2 TileToFeet(Vector2 tile) => (tile * Game1.tileSize) + new Vector2(Game1.tileSize / 2f, Game1.tileSize - 8);

    /// <summary>Draws the Junimo as part of the location, so it's sorted with the other things in the world.</summary>
    private sealed class JunimoSprite : TemporaryAnimatedSprite
    {
        private readonly VisitingJunimo Junimo;

        public JunimoSprite(VisitingJunimo junimo)
        {
            this.Junimo = junimo;
        }

        /// <summary>The visit updates the Junimo, so only report whether to remove it.</summary>
        public override bool update(GameTime time) => this.Junimo.IsGone;

        public override void draw(SpriteBatch spriteBatch, bool localPosition = false, int xOffset = 0, int yOffset = 0, float extraAlpha = 1f)
        {
            this.Junimo.Draw(spriteBatch);
        }
    }
}
