using StardewModdingAPI.Events;
using StardewValley;
using ValleyStream.Config;
using ValleyStream.Core;
using ValleyStream.Persistence;

namespace ValleyStream.Features;

/// <summary>Names the next new farm animal after a viewer. Never renames animals the player already had.</summary>
internal sealed class AnimalNaming
{
    private const string DataName = "animal-names";

    private readonly FeatureContext Context;
    private readonly ModConfig Config;
    private readonly ReviewQueue<AnimalNameRequest> Review;

    /// <summary>The animals already seen, so new ones can be detected.</summary>
    private readonly HashSet<long> KnownAnimals = new();

    private AnimalNamingData Data = new();

    public AnimalNaming(FeatureContext context, ModConfig config)
    {
        this.Context = context;
        this.Config = config;
        this.Review = new ReviewQueue<AnimalNameRequest>(
            context,
            "vs_names",
            titleKey: "review-menu.animal-name",
            getMenuKey: () => config.Review.MenuKey,
            getItems: () => this.Data.Requests,
            describe: request => request.UserName,
            onApproved: _ => { },
            save: this.Save
        );
    }

    /// <summary>Get the names waiting for approval.</summary>
    public IEnumerable<ReviewEntry> GetWaiting() => this.Review.GetEntries();

    /// <summary>Register the game events and console commands.</summary>
    public void Register()
    {
        IGameLoopEvents events = this.Context.Helper.Events.GameLoop;
        events.SaveLoaded += this.OnSaveLoaded;
        events.Saved += this.OnSaved;
        events.OneSecondUpdateTicked += this.OnOneSecondUpdateTicked;
        this.Context.OnSaveClosed(() =>
        {
            this.Data = new AnimalNamingData();
            this.KnownAnimals.Clear();
        });

        this.Review.Register();
    }

    /// <summary>Use a viewer's name for the next new animal. Only call this when the game is in a safe state.</summary>
    public void QueueName(ViewerRequest viewerRequest)
    {
        string name = this.Context.GetSafeName(viewerRequest);
        if (name.Length == 0)
            return;

        bool hasBlockedWords = this.Context.Filter.IsBlocked(name);
        AnimalNameRequest request = new()
        {
            Number = this.Review.GetNextNumber(),
            UserName = name,
            IsApproved = !this.Config.AnimalNaming.RequireApproval && !hasBlockedWords,
            HasBlockedWords = hasBlockedWords
        };
        this.Data.Requests.Add(request);
        this.Save();

        if (request.IsApproved)
            this.Context.Announce("animal.queued", new { user = name });
        else
            this.Review.AnnounceWaiting(request);
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        // This is also raised when a split-screen player joins. Don't reset the animals then, or they'd all seem new.
        if (!StardewModdingAPI.Context.IsMainPlayer)
            return;

        this.KnownAnimals.Clear();
        foreach (FarmAnimal animal in GetAnimals())
            this.KnownAnimals.Add(animal.myID.Value);

        // If the player quit without saving, the names given that day are available again.
        this.Data = this.Context.Store.Load<AnimalNamingData>(DataName);
        foreach (AnimalNameRequest request in this.Data.Requests)
            request.AnimalId = null;
    }

    /// <summary>Forget the names which are now part of the save.</summary>
    private void OnSaved(object? sender, SavedEventArgs e)
    {
        if (this.Data.Requests.RemoveAll(request => request.AnimalId.HasValue) > 0)
            this.Save();
    }

    /// <summary>Name any new animals. This waits for a safe state, so it runs after the game's own naming menu.</summary>
    private void OnOneSecondUpdateTicked(object? sender, OneSecondUpdateTickedEventArgs e)
    {
        if (!SafeStateGate.IsSafe())
            return;

        foreach (FarmAnimal animal in GetAnimals())
        {
            if (!this.KnownAnimals.Add(animal.myID.Value) || !this.Config.AnimalNaming.Enabled)
                continue;

            AnimalNameRequest? request = this.Data.Requests.FirstOrDefault(request => request.IsApproved && request.AnimalId is null);
            if (request is null)
                continue;

            string name = GetUniqueName(request.UserName);
            animal.Name = name;
            animal.displayName = name;

            request.AnimalId = animal.myID.Value;
            this.Save();
            this.Context.Announce("animal.named", new { name });
        }
    }

    private void Save() => this.Context.Store.Save(DataName, this.Data);

    private static List<FarmAnimal> GetAnimals()
    {
        List<FarmAnimal> animals = new();
        Utility.ForEachLocation(location =>
        {
            animals.AddRange(location.animals.Values);
            return true;
        });
        return animals;
    }

    /// <summary>Add a number to a name if needed, since the game doesn't allow two animals with the same name.</summary>
    private static string GetUniqueName(string name)
    {
        string result = name;
        for (int i = 2; Utility.areThereAnyOtherAnimalsWithThisName(result); i++)
            result = $"{name} {i}";
        return result;
    }
}
