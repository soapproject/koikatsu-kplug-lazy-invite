# KK_KPlugCardLazyLoad

A BepInEx plugin for **Koikatsu** that stops [kPlug](#requirements) from loading your whole card library every time an H scene starts.

讓 kPlug 的邀請選單改成**捲到哪、讀到哪**，進 H 場景不再等整個角色卡池載完。

> Unofficial add-on, not affiliated with kPlug or its author. kPlug is not included. kPlug itself is adult content.

## Why

When an H scene starts, kPlug builds its invite menu by fully loading every card in `UserData/chara/female`, even if you never open the menu. With a large library that takes a long time and a lot of memory.

Almost all of it is wasted: in the library this was made for (2050 cards, 57 GB), **98% of the data was extended mod data** that the menu never shows.

| On the same library | Time spent building the menu |
|---|---|
| Skipping mod data only (v1.0.0) | 29 s |
| Loading on demand (v1.1.0) | 19 ms |

Plain kPlug was not timed, but it does strictly more work than the first row.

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

## Requirements

- Koikatsu with BepInEx 5
- [ExtensibleSaveFormat](https://github.com/IllusionMods/BepisPlugins) (part of BepisPlugins)
- kPlug by Katarsys. Developed against **3.6.0**; it patches kPlug internals, so other versions may not work.

kPlugVR is not supported.

## Build and install

Requires the .NET SDK. The game, with kPlug installed, must be present because the build references its DLLs.

```
dotnet build -c Release -p:GameDir="C:\Path\To\Koikatsu"
```

Copy `bin/Release/net35/KK_KPlugCardLazyLoad.dll` to `BepInEx/plugins`.

## Settings

| Setting | Default | |
|---|---|---|
| `Enabled` | `true` | Turn off to get kPlug's original behavior. Applies from the next H scene. |
| `Milliseconds per frame` | `10` | Time spent loading visible cards per frame while the menu is open. Lower it if scrolling stutters. At least one card is loaded per frame. |

To check that it works, look for this line in `output_log.txt`:

```
[Info   :kPlug Card Lazy Load] Invite menu: 2050 female and 56 male cards listed in 19 ms
```

## License

MIT
