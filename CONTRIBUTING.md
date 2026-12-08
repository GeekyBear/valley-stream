# Contributing

## Principles

1. **Never break the save.** No deaths, lost items, softlocks or irreversible changes. When in doubt, the request waits.
2. **Nothing touches the game from another thread.** Twitch events go into a queue (`EventQueue`), and requests are applied in the game loop, one at a time and only when `SafeStateGate` allows it.
3. **The streamer is in control.** Every feature can be turned off and configured.
4. **Twitch is separate from the game.** The code in `Twitch/` doesn't use Stardew Valley or SMAPI.

## Structure

| Folder | Contents |
|---|---|
| `Config/` | Options and the config menu. |
| `Twitch/` | Sign-in, connection and event models. |
| `Core/` | Queues, safe state, word filter, and converting events into requests. |
| `Features/` | One class per feature. |
| `Persistence/` | Saved data. |
| `i18n/` | Text in English (`default.json`) and Spanish (`es.json`). |

## Conventions

- Code, identifiers and comments are in English.
- Text shown to the player goes in `i18n/`, in both languages.
- All viewer text goes through `LetterText` and `WordFilter` before it's used. The game runs commands it finds in letters, so this is a security matter.
- Twitch tokens never go in the logs or the mod folder. The client ID is public, and there's no client secret.
- In the logs, use `Trace` for detail, and `Warn` and `Error` only for real problems.
- Each feature has a `vs_test_...` command to try it without Twitch.

## Before sending a change

1. Compile with `dotnet build`, with the game closed and no warnings.
2. Try the change in the game with a test save.
3. In the pull request, say what changes and how you tested it.
