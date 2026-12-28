# Valley Stream

*[Leer en español](README.es.md)*

A Stardew Valley mod (SMAPI) which lets Twitch viewers take part in the streamer's game in a cozy way, without ever breaking the save.

- **Letters:** viewers send you letters, which arrive in your mailbox the next morning.
- **Polls:** chat votes on what you do next, with the results on screen.
- **Animal names:** your next farm animal is named after a viewer.
- **Gifts:** viewers send items from a list you choose.
- **Junimo visits:** when someone subscribes, a Junimo with their name visits your farm.

It works with channel points, bits and chat commands. It connects directly to Twitch, with no third-party service.

**Status:** 0.10.0 beta. See the [changelog](CHANGELOG.md).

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

### Approvals

Letters and names wait for your approval if they have a word from `BlockedWords`, or if you turn on `RequireApproval`. When something is waiting, a message appears in the game.

Press `F7` to review it. The menu shows one letter or name at a time, and tells you if it has blocked words. The content is hidden until you click `Show`, since your viewers may see that screen. To read it off stream, use `vs_mail list` or `vs_names list` in the SMAPI window.

Rejecting asks you to click twice, since it can't be undone. Approved letters arrive the next morning.

Option: `Review.MenuKey` (the key).

### Polls

Press `F8` in the game to write and start a poll, or to end the current one. Viewers vote in chat with `!1`, `!2`, etc. Each viewer has one vote, and can change it until the poll ends.

Options: `ChatPolls.Enabled`, `MenuKey` (the key) and `ResultSeconds` (how long the result is shown).

### Animal names

With the `Name an animal` reward, the next farm animal you buy or which is born is named after the viewer. Animals you already have never change.

Options: `AnimalNaming.Enabled`, `RewardName` and `RequireApproval`.

### Chat gifts

With the `Send a gift` reward, or 100 or more bits in a single message, a random item from your list arrives by mail.

Options: `ChatGifts.Enabled`, `RewardName`, `MinBits` and `ItemIds`.

### Junimo visits

When a viewer subscribes, resubscribes or gifts subs, a Junimo with their name appears next to you. It wanders around, hops and waves for about a minute, and leaves a small gift when it goes home. Someone who gifts subs gets one Junimo, labeled with how many they gifted.

- Up to 3 Junimos visit at once, and the rest wait their turn. Junimos waiting are kept if you close the game.
- They only visit outdoors, never in the mines or during menus, cutscenes or festivals. If you go inside, they wait for you to come back out.
- They're never saved: they go home before you sleep, and come back the next day if their visit was interrupted. Removing the mod can't break your save.
- A viewer's Junimo is always the same. Its color depends on the sub tier, or viewers can choose it in chat with `!junimo blue` (or `green`, `purple`, `pink`, `red`, `orange`, `yellow`, `teal`, `white`, `gray`).
- Viewers with a visiting Junimo can make it wave with `!wave` or dance with `!dance`.
- Every Junimo which visited is in the Junimo album, in a new tab of the Collections menu.
- Press `F9` to hide the name tags, for clean screenshots.

Subs need an affiliate or partner channel. Channels which aren't affiliates can turn on Junimos for first follows instead. If you connected Twitch before this feature existed, enter `vs_login` again to approve the new permissions.

| Option | What it does |
|---|---|
| `JunimoVisits.Enabled` | Turns Junimo visits on or off. |
| `Subs`, `GiftedSubs`, `Follows` | What sends a Junimo. Follows are off by default. |
| `VisitSeconds` | How long each Junimo stays. |
| `MaxVisible` | How many Junimos can visit at once, from 1 to 3. |
| `LeaveGift`, `WrapGift`, `GiftItemIds` | The gift: whether there is one, whether it's in a gift box, and the possible items. |
| `HelpWithCrops` | If `true`, each Junimo waters up to 3 dry crops near you. |
| `ChatColors`, `ChatReactions` | Whether viewers can choose colors, and wave or dance. |
| `NameTagKey` | The key which shows or hides the name tags. |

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
| `vs_junimos list` | Shows the Junimos visiting and waiting. |
| `vs_junimos home` | Sends the visiting Junimos home now, with their gifts. |
| `vs_junimos clear` | Removes the Junimos waiting their turn. |

These simulate viewers, so you can try the mod without Twitch:

| Command | What it does |
|---|---|
| `vs_test_mail <user> <text>` | Simulates a letter. |
| `vs_test_vote <user> <number>` | Simulates a vote. |
| `vs_test_name <user>` | Simulates an animal name request. |
| `vs_test_gift <user> [bits]` | Simulates a gift with channel points, or with bits if you specify them. |
| `vs_test_junimo <user> [sub\|resub\|gift\|anongift\|follow] [number] [tier]` | Simulates a Junimo visit. The number is the months for a resub, or the subs gifted. |
| `vs_test_event <chat\|cheer\|redeem> <user> <text>` | Simulates any Twitch event. |
| `vs_hello` | Shows a test message in the game. |

## Multiplayer

The mod only works for the host. If you join someone else's game, it turns itself off and tells you. Any channel point or bit requests you get in the meantime are kept for your own save.

Twitch doesn't resend redemptions made while the game is closed, so it's a good idea to pause the rewards when you aren't playing.

## Privacy

Your Twitch session is saved in SMAPI's global data (`%appdata%\StardewValley\.smapi\mod-data`), outside the mod folder. Don't share that file: it gives read access to your chat, redemptions, bits, subs and followers.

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
