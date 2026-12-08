# Valley Stream

*[Leer en español](README.es.md)*

A Stardew Valley mod (SMAPI) which lets Twitch viewers take part in the streamer's game in a cozy way, without ever breaking the save.

- **Letters:** viewers send you letters, which arrive in your mailbox the next morning.
- **Polls:** chat votes on what you do next, with the results on screen.
- **Animal names:** your next farm animal is named after a viewer.
- **Gifts:** viewers send items from a list you choose.

It works with channel points, bits and chat commands. It connects directly to Twitch, with no third-party service.

**Status:** 0.9.0 beta. See the [changelog](CHANGELOG.md).

## Requirements

- Stardew Valley 1.6.9 or later and [SMAPI](https://smapi.io) 4.1 or later
- [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) (optional)

## Install

1. Install SMAPI.
2. Download the mod from the [releases page](https://github.com/GeekyBear/valley-stream/releases) and unzip it into `Stardew Valley/Mods`.
3. Run the game using SMAPI.

## Connect to Twitch

1. Open the game through SMAPI.
2. Enter `vs_login` in the SMAPI window, open the link it shows, and approve the code.

The mod reconnects by itself from then on. Don't show the SMAPI window on stream while you connect: a viewer could use the code to connect their own account.

Channel points and bits need an affiliate or partner channel. Polls and chat mode work on any channel.

## Features

### Viewer letters

1. In Twitch, create a channel point reward named `Send a letter`, and turn on the option which asks the viewer for text. You set its cost and cooldown there.
2. Each redemption arrives as a letter the next morning, signed by the viewer and sometimes with a gift. You can read old letters again in the Collections tab, where they have a purple envelope and are shown after the game's own letters.

| Option | What it does |
|---|---|
| `ViewerMail.Enabled` | Turns letters on or off. |
| `ViewerMail.RewardName` | The name of the reward in Twitch. |
| `ViewerMail.RequireApproval` | If `true`, every letter waits for your approval. |
| `ViewerMail.GiftChance` | The percentage of letters with a gift, from 0 to 100. |
| `ViewerMail.GiftItemIds` | The IDs of the possible gifts. |
| `BlockedWords` | Letters and names with these words wait for your approval. |

### Polls

Press `F8` in the game to write and start a poll, or to end the current one. Viewers vote in chat with `!1`, `!2`, etc. Each viewer has one vote, and can change it until the poll ends.

Options: `ChatPolls.Enabled`, `MenuKey` (the key) and `ResultSeconds` (how long the result is shown).

### Animal names

With the `Name an animal` reward, the next farm animal you buy or which is born is named after the viewer. Animals you already have never change.

Options: `AnimalNaming.Enabled`, `RewardName` and `RequireApproval`.

### Chat gifts

With the `Send a gift` reward, or 100 or more bits in a single message, a random item from your list arrives by mail.

Options: `ChatGifts.Enabled`, `RewardName`, `MinBits` and `ItemIds`.

### Chat mode

For channels without channel points. It's off by default; turn it on with `ChatMode.Enabled`.

| Command | What it does |
|---|---|
| `!letter <text>` or `!carta` | Sends a letter. |
| `!name` or `!nombre` | Names the next animal after the viewer. |
| `!gift` or `!regalo` | Sends a gift. |

Each viewer can use one command every 10 minutes, with 30 seconds between commands from anyone. You can change the times and the command names.

## Configuration

With Generic Mod Config Menu, you can edit every option in the game, and changes apply when you save them. Without it, edit `Mods/ValleyStream/config.json`, which is created the first time you open the game, and restart the game.

## Console commands

Enter these in the SMAPI window.

| Command | What it does |
|---|---|
| `vs_login` | Connects your Twitch account. |
| `vs_mail list` | Shows the letters waiting for your approval. |
| `vs_mail approve <number\|all>` | Approves letters. They arrive the next day. |
| `vs_mail reject <number\|all>` | Rejects letters. |
| `vs_names list`, `approve` or `reject` | Same as `vs_mail`, for animal names. |
| `vs_poll <seconds> "<question>" "<option 1>" "<option 2>"` | Starts a poll, with 2 to 4 options. |
| `vs_poll stop` | Ends the poll and shows the result. |

These simulate viewers, so you can try the mod without Twitch:

| Command | What it does |
|---|---|
| `vs_test_mail <user> <text>` | Simulates a letter. |
| `vs_test_vote <user> <number>` | Simulates a vote. |
| `vs_test_name <user>` | Simulates an animal name request. |
| `vs_test_gift <user> [bits]` | Simulates a gift with channel points, or with bits if you specify them. |
| `vs_test_event <chat\|cheer\|redeem> <user> <text>` | Simulates any Twitch event. |
| `vs_hello` | Shows a test message in the game. |

## Multiplayer

The mod only works for the host. If you join someone else's game, it turns itself off and tells you. Any channel point or bit requests you get in the meantime are kept for your own save.

Twitch doesn't resend redemptions made while the game is closed, so it's a good idea to pause the rewards when you aren't playing.

## Privacy

Your Twitch session is saved in SMAPI's global data (`%appdata%\StardewValley\.smapi\mod-data`), outside the mod folder. Don't share that file: it gives read access to your chat, redemptions and bits.

## Compile the mod

You need the .NET 6 SDK or later. With the game closed, run this from the root of the repo:

```
dotnet build
```

This copies the mod to `Mods/ValleyStream` in the game folder, and creates a zip in `src/ValleyStream/bin/Debug/net6.0/`.

If it can't find the game, specify the path: `dotnet build -p:GamePath="D:\path\to\Stardew Valley"`.

## Contribute

Read [CONTRIBUTING.md](CONTRIBUTING.md) before sending a change.

## License

[MIT](LICENSE)
