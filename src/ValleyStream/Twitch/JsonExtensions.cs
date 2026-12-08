using System.Text.Json;

namespace ValleyStream.Twitch;

/// <summary>Helpers for reading Twitch JSON.</summary>
internal static class JsonExtensions
{
    public static string GetRequiredString(this JsonElement element, string name)
    {
        return element.GetProperty(name).GetString() ?? throw new JsonException($"The '{name}' field is null.");
    }

    /// <summary>Whether an exception means the JSON was invalid or didn't have the expected fields.</summary>
    public static bool IsFormatError(Exception ex)
    {
        return ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException;
    }
}
