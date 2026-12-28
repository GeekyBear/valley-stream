# Changelog

## Unreleased

- **Review menu:** press `F7` to approve or reject letters and animal names in the game, without the SMAPI window. The content is hidden until you choose to see it, and the menu tells you if it has blocked words. The `vs_mail` and `vs_names` commands still work.

## 0.10.0 (beta)

- **Junimo visits:** when a viewer subscribes, resubscribes or gifts subs, a Junimo with their name visits the farm for a minute and leaves a small gift. Optionally also for first follows, and optionally it waters a few crops. Viewers choose its color with `!junimo <color>` and make it wave or dance in chat. Junimos which visited are in a new album tab in Collections, and `F9` hides their name tags. They're never saved, so removing the mod can't break a save.
- New commands: `vs_junimos` and `vs_test_junimo`.
- The mod now asks Twitch for permission to read subs and followers. If you connected before, enter `vs_login` again to use Junimo visits.
- SMAPI now also checks Nexus Mods for updates.

### Known limitations

- Subs, resubs and gifted subs were tested with simulated events, but not yet on an affiliate channel. The same goes for channel points and bits.

## 0.9.0 (beta)

First public version.

- **Viewer letters:** a channel point reward sends a letter which arrives the next morning, signed by the viewer and sometimes with a gift. Old letters are in the Collections tab, with a purple envelope.
- **Polls:** start one with `F8`, and viewers vote in chat.
- **Animal names:** a reward names your next farm animal after the viewer.
- **Chat gifts:** a reward or bits send a random item from your list.
- **Chat mode:** chat commands with cooldowns, for channels without channel points.
- **Moderation:** a word filter, and optional manual approval for letters and names.
- Options in the game through Generic Mod Config Menu.
- English and Spanish.

### Known limitations

- Channel points and bits were tested with simulated events, but not yet on an affiliate channel.
- Twitch doesn't resend redemptions made while the game is closed.
- In multiplayer, the mod only works for the host.
