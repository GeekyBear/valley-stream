using ValleyStream.Core;

namespace ValleyStream.Persistence;

/// <summary>The saved list of viewer requests.</summary>
internal sealed class PendingRequestData
{
    public List<ViewerRequest> Requests { get; set; } = new();
}

/// <summary>Holds viewer requests until the game is in a safe state. They're saved immediately, so they aren't lost if the game closes first.</summary>
internal sealed class PendingRequests
{
    private const string DataName = "pending-requests";

    private readonly ModDataStore Store;
    private PendingRequestData Data = new();

    public PendingRequests(ModDataStore store)
    {
        this.Store = store;
    }

    /// <summary>Load the requests from the last time the game was open.</summary>
    public void Load() => this.Data = this.Store.LoadShared<PendingRequestData>(DataName);

    public void Add(ViewerRequest request)
    {
        this.Data.Requests.Add(request);
        this.Save();
    }

    /// <summary>Apply the oldest request, if any, and then remove it.</summary>
    public void ApplyNext(Action<ViewerRequest> apply)
    {
        if (this.Data.Requests.Count == 0)
            return;

        ViewerRequest request = this.Data.Requests[0];
        try
        {
            apply(request);
        }
        finally
        {
            // remove it even if it failed, so it can't block the others
            this.Data.Requests.RemoveAt(0);
            this.Save();
        }
    }

    private void Save() => this.Store.SaveShared(DataName, this.Data);
}
