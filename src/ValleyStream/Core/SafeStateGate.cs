using StardewModdingAPI;
using StardewValley;

namespace ValleyStream.Core;

/// <summary>Decides whether the game is in a safe state to apply an event.</summary>
internal static class SafeStateGate
{
    /// <summary>Whether an event can be applied now. If not, it should wait.</summary>
    public static bool IsSafe()
    {
        return
            Context.IsWorldReady
            && Context.IsMainPlayer
            && Context.IsPlayerFree
            && Game1.activeClickableMenu is null
            && Game1.currentMinigame is null
            && Game1.farmEvent is null
            && !Game1.dialogueUp
            && !Game1.eventUp
            && !Game1.isFestival()
            && !Game1.fadeToBlack
            && !Game1.IsFading()
            && !Game1.isWarping
            && !Game1.newDay
            && !Game1.showingEndOfNightStuff;
    }
}
