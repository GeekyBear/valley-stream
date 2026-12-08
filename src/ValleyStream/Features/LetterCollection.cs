using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace ValleyStream.Features;

/// <summary>Keeps viewer letters apart from the game's letters in the collections menu. This only changes the open menu, never the save.</summary>
internal sealed class LetterCollection
{
    /// <summary>The envelope icon in the game's cursors texture.</summary>
    private static readonly Rectangle EnvelopeArea = new(190, 423, 14, 11);

    private static readonly Color EnvelopeColor = new(190, 140, 255);

    private readonly FeatureContext Context;
    private readonly Func<IEnumerable<string>> GetLetterIds;
    private Texture2D? Envelope;

    /// <param name="context">The shared services.</param>
    /// <param name="getLetterIds">Get the mail IDs of the viewer letters, in the order they should be shown.</param>
    public LetterCollection(FeatureContext context, Func<IEnumerable<string>> getLetterIds)
    {
        this.Context = context;
        this.GetLetterIds = getLetterIds;
    }

    public void Register() => this.Context.Helper.Events.Display.MenuChanged += this.OnMenuChanged;

    private void OnMenuChanged(object? sender, MenuChangedEventArgs e)
    {
        if (e.NewMenu is not GameMenu menu)
            return;

        foreach (CollectionsPage page in menu.pages.OfType<CollectionsPage>())
        {
            if (page.collections.TryGetValue(CollectionsPage.lettersTab, out List<List<ClickableTextureComponent>>? letterPages))
                Arrange(letterPages, this.GetLetterIds(), () => this.Envelope ??= CreateEnvelope());
        }
    }

    /// <summary>Move viewer letters after the others, and change their icon.</summary>
    /// <param name="pages">The slots in each page. They keep their position, and only their content is moved.</param>
    /// <param name="viewerLetterIds">The mail IDs of the viewer letters, in the order they should be shown.</param>
    /// <param name="getEnvelope">Get the icon for viewer letters.</param>
    internal static void Arrange(List<List<ClickableTextureComponent>> pages, IEnumerable<string> viewerLetterIds, Func<Texture2D?> getEnvelope)
    {
        Dictionary<string, int> order = new();
        foreach (string id in viewerLetterIds)
            order.TryAdd(id, order.Count);

        ClickableTextureComponent[] slots = pages.SelectMany(page => page).ToArray();
        var letters = slots
            .Select(slot => (slot.name, slot.texture, slot.sourceRect, Order: order.TryGetValue(slot.name.Split(' ')[0], out int index) ? index : -1))
            .OrderBy(letter => letter.Order) // this keeps the original order for the game's letters, which are all -1
            .ToArray();

        for (int i = 0; i < slots.Length; i++)
        {
            bool isViewerLetter = letters[i].Order >= 0;
            slots[i].name = letters[i].name;
            slots[i].texture = isViewerLetter ? getEnvelope() : letters[i].texture;
            slots[i].sourceRect = isViewerLetter ? new Rectangle(0, 0, EnvelopeArea.Width, EnvelopeArea.Height) : letters[i].sourceRect;
        }
    }

    /// <summary>Create a colored copy of the game's envelope, so it matches any mods which change the interface.</summary>
    private static Texture2D CreateEnvelope()
    {
        Color[] pixels = new Color[EnvelopeArea.Width * EnvelopeArea.Height];
        Game1.mouseCursors.GetData(0, EnvelopeArea, pixels, 0, pixels.Length);

        for (int i = 0; i < pixels.Length; i++)
        {
            Color pixel = pixels[i];
            float brightness = ((pixel.R * 0.3f) + (pixel.G * 0.59f) + (pixel.B * 0.11f)) / 255f;
            pixels[i] = new Color((int)(EnvelopeColor.R * brightness), (int)(EnvelopeColor.G * brightness), (int)(EnvelopeColor.B * brightness), pixel.A);
        }

        Texture2D texture = new(Game1.graphics.GraphicsDevice, EnvelopeArea.Width, EnvelopeArea.Height);
        texture.SetData(pixels);
        return texture;
    }
}
