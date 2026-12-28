# Valley Stream roadmap

This is a plan, not a promise. Priorities can change with feedback from streamers.

## 0.10.x — Beta validation (now)
- Junimo visits, ahead of the original plan (see below).
- Test channel points, bits and subs on a real affiliate channel.
- Fix whatever comes up in those tests.

## 1.0 — Stable release
- Everything in the affiliate checklist confirmed.
- Published as a normal GitHub release (not a pre-release), so SMAPI update alerts work.

## Junimo visits ⭐ (in 0.10.0 beta)
When someone subscribes, a Junimo with their name visits the farm.

**Triggers**
- New sub, resub, and gifted subs (one Junimo per gifter, with a "gifted N subs" label).
- Follows, for channels that aren't affiliates (optional).
- Test command: `vs_test_junimo <name>`.

**Behaviour (configurable, default: visit + small gift)**
1. Visit only: wanders near the player for about 60 seconds, hops and waves, then leaves.
2. Visit + gift: leaves a small item from a configurable list when it leaves. Optionally wrapped as a "mystery gift".
3. Help (opt-in): waters a few crops. Harvesting was left out on purpose, because which crops to pick is the player's choice.

**Look**
- Uses the game's own Junimo sprites. No new art.
- Colour by sub tier, or the colour the viewer picked.
- Floating name tag, Junimo sounds and particles.

**Personality**
- Junimos remember their viewer: a resub brings back the same Junimo and colour.
- Viewers pick their colour in chat, e.g. `!junimo blue`.
- A Junimo album in Collections, next to the viewer letters.
- Hotkey to hide name tags for clean screenshots.
- Optional: chat reactions (`!wave`, `!dance`) for visiting Junimos.

**Safety rules**
- At most 3 Junimos at once; the rest wait in a queue.
- Junimos are never saved: they leave before sleeping or saving, so removing the mod never breaks a save.
- They only appear outdoors, never during menus, cutscenes, festivals or in the mines.
- Host only in multiplayer, for now.

## 1.1 — Community events
- Raids: a special letter or gift from the raiding community.
- Community bundle: chat pools channel points to unlock a reward.

## Later (depending on feedback)
- Multiplayer support for farmhands.
- More events: weather, NPC visits.
- An API so other mods can add their own events.
- Stardew Valley 1.7 compatibility (top priority as soon as it is released).

## Potential (ideas, not planned yet)
**Open farm visits (`!join` / `!visitar`)**
- Any viewer can visit the farm, even without a sub. Off by default.
- First version: reuses the Junimo visits, with their queue, limits and safety rules.
- Subs, resubs and gifted subs always go first in the queue. One visit per viewer per stream.
- Maybe later: visitors who look like villagers instead of Junimos.

**End-of-stream card**
- A card with the stream's letters, gifts and visitors, to show before ending the stream.
- Opened by the streamer with a hotkey or command, never on its own.
- Can be saved as a PNG.

**YouTube Live**
- Chat commands first (letters, votes, visits), then memberships and Super Chats.
- Only if streamers ask for it: it needs its own login and connection.

**Farm year in review**
- At the end of each in-game year: money earned, star crop, best friend in town, times passed out and "what kind of farmer you are".
- First version: 6 cards, English and Spanish, and a final image to share as a PNG.
- Works without connecting to Twitch, and can be turned off like every other feature.
- If Twitch is connected, an extra card for the community: letters, gifts and Junimo visits of the year.
- Shares its card and PNG code with the end-of-stream card.

Have an idea? Open an issue on GitHub or post on the Nexus page.
