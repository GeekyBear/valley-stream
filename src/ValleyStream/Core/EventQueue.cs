using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace ValleyStream.Core;

/// <summary>Passes messages from background threads to the game loop.</summary>
/// <typeparam name="T">The message type.</typeparam>
internal sealed class EventQueue<T>
    where T : class
{
    private readonly ConcurrentQueue<T> Items = new();

    /// <summary>Add a message. This can be called from any thread.</summary>
    public void Enqueue(T item) => this.Items.Enqueue(item);

    /// <summary>Get the next message. This should only be called from the game loop.</summary>
    public bool TryDequeue([NotNullWhen(true)] out T? item) => this.Items.TryDequeue(out item);
}
