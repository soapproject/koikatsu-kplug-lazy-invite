# KK_KPlugLazyInvite

A BepInEx plugin for **Koikatsu** that stops [kPlug](#requirements) from loading your whole card library every time an H scene starts.

讓 kPlug 的邀請選單改成**捲到哪、讀到哪**，進 H 場景不再等整個角色卡池載完。

> Unofficial add-on, not affiliated with kPlug or its author. kPlug is not included. kPlug itself is adult content.

## Why

When an H scene starts, kPlug builds its invite menu by fully loading every card in `UserData/chara/female`, even if you never open the menu. The larger the library, the longer the wait and the more memory it takes.

Most of that work is wasted. The menu only needs a picture and a name, but a modded card is usually mostly extended mod data, which matters only once the character is invited.

## What it does

- **Scene start:** only lists file names. No card is read.
- **Menu closed:** loads nothing, not even in the background.
- **Menu open:** reads and draws only the cards on screen, without their mod data.
- **Invite:** loads the full card, including mod data, right before the character is created.

`kPlug.dll` is not modified. Remove the plugin and everything is back to normal.

## What you may notice

- Cells show `…` until their card has been read, and can be clicked once it has.
- A card's character name is only known after reading it, so characters already in the scene disappear from the list when you scroll to them.
- Random invite still picks from the whole library.

## How it works

Everything is done with Harmony patches:

| kPlug method | Change |
|---|---|
| `InviteUI.Start`, `kFileParser.GetCardList` | Collect file paths instead of loading cards |
| `InviteUI.GirlCardTab`, `InviteUI.BoysTab` | Draw only the rows on screen |
| `InviteUI.Update` | Load the cards on screen within a time budget per frame, only while the menu is open |
| `Dealer.InviteCard` | For a random invite, pick a file first and then read it |
| `ToolCreate.AddGirlFromCard`, `ToolCreate.AddBuddyFromCard` | Load the full card before the character is created |
| `kFileParser.FindCardData` | Search by name without loading mod data |

Mod data is skipped by turning off `ExtendedSave.LoadEventsEnabled` while a card is read, which is what ExtensibleSaveFormat itself does for the character maker's card list.

## Requirements

- Koikatsu (`Koikatu.exe`) or Koikatsu Party (`Koikatsu Party.exe`) with BepInEx 5
- [ExtensibleSaveFormat](https://github.com/IllusionMods/BepisPlugins) (part of BepisPlugins)
- kPlug by Katarsys. Developed against **3.6.0**; it patches kPlug internals, so other versions may not work.

**Only tested in Free H on JP Koikatsu.** Story mode is implemented but has not been played through yet.

CharaStudio and kPlugVR are not supported (the plugin will not load in them).

## Install

Download `KK_KPlugLazyInvite.dll` from [Releases](https://github.com/soapproject/koikatsu-kplug-lazy-invite/releases) and put it in `BepInEx/plugins`.

## Build

Requires the .NET SDK. The game, with kPlug installed, must be present because the build references its DLLs.

```
dotnet build -c Release -p:GameDir="C:\Path\To\Koikatsu"
```

Copy `bin/Release/net35/KK_KPlugLazyInvite.dll` to `BepInEx/plugins`.

## Settings

| Setting | Default | |
|---|---|---|
| `Enabled` | `true` | Turn off to get kPlug's original behavior. Applies from the next H scene. |
| `Milliseconds per frame` | `10` | Time spent loading visible cards per frame while the menu is open. Lower it if scrolling stutters. At least one card is loaded per frame. |

To check that it works, look for this line in `output_log.txt`:

```
[Info   :kPlug Lazy Invite] Invite menu: <N> female and <N> male cards listed in <N> ms
```

## License

MIT
