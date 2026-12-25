<p align="center"><img src="Media/banner.jpg" alt="Tidewick: the keeper and a dog named Moti in front of the lighthouse at night" width="100%"></p>

# Tidewick

**Every day, the sea goes out. Every evening, it comes home.**

A cozy open-world adventure on a warm coast inspired by India, by **Aritra Bera**. You are the new keeper of a lighthouse whose
sea drains away every day. At low water you walk through a drowned village. At high water you sail over its roofs. Whatever you
leave on the seabed, the sea changes and gives back.

![The same street, first on foot at low water, then by boat at high water](Media/one-place-two-worlds.gif)

**Status:** version 0.9, played on macOS and Windows. Coming soon, free, to [itch.io](https://ariitra.itch.io).

> This repository is a **showcase**: pictures, and a selection of the game's C# and shaders. Scenes, models, audio, story texts and
> project settings are not included, so it is meant to be read, not opened as a Unity project.

## My part

- **Creative direction:** the look, the feel and the story. I played the game as it grew, and decided what stayed, what changed and what went.
- **The keeper:** I modelled the main character in Blender.

The game was made with Unity, Blender and **generative AI tools**. The AI tools were used to make the code, texts, models, textures, music and
sounds, under my direction. That includes the code in this repository.

![The keeper in Blender: from the front, as a wireframe, and from the back](Media/keeper.jpg)

## The game

| | |
| :---: | :---: |
| ![The keeper and Moti on the wet seabed below the lighthouse](Media/the-sea-is-gone.jpg)<br>**The sea is gone.** Walk where the fish were | ![A bottle garden glowing in the sand](Media/a-bottle-garden.jpg)<br>**Trade with the tide.** A broken bottle comes back as a garden |
| ![A cottage yard with hens and flower beds](Media/the-cottage-yard.jpg)<br>**Come home.** Hens, flowers and chai | ![A banyan tree full of glass lights at night](Media/the-banyan-at-night.jpg)<br>**Stay as long as you like.** Sea glass in the banyan |

- Five islands and the seabed between them, on foot and by boat
- 46 things that the sea can make
- Four islanders to bring home, and a story with two endings
- No fights, no hunger, nothing to lose. In the usual setting, the sea waits until you are back on land
- Moti, a village dog who shows the way, and waits when you fall behind

## Facts

| | |
| --- | --- |
| Engine | Unity 6.7 LTS, Universal Render Pipeline 17.7 |
| Packages | Input System, Cinemachine |
| Platforms | macOS (Apple silicon) and Windows 10/11 (64-bit) |
| Input | Keyboard and mouse, or a controller |
| Whole game | 185 runtime scripts, about 14,700 lines, and 530 automatic tests |
| Speed | 159 fps on average on a trip round the world, 115 fps at the slowest place. MacBook Air M3 with 8 GB, 1080p, measured in the build |

## How it fits together

Everything follows one clock. The height of the sea is a pure function of time, so sound, light, wet sand, floating kelp and the saved game can never
disagree about it.

```mermaid
flowchart LR
    Clock[TideClock] --> Sea[Water and wet ground]
    Clock --> Light[TideLighting]
    Clock --> Sound[Sea and music]
    Clock -- high water --> Exchange[Exchange: what the sea makes]
    Rules[Items and rules as data] --> Exchange
    Exchange --> Save[SaveService]
    Clock --> Save
    Ground[The ground] --> Way[WayFinder]
    Way --> Moti[Moti leads the way]
```

## Where to look first

- [`TideClock`](Scripts/Tide/TideClock.cs): the only source of sea height. Changing the tide's mode never makes the water jump, and a saved tide goes on exactly where it was.
- [`Exchange`](Scripts/Exchange/Exchange.cs): the sea changes things once, at high water. Items and rules are data, so new content needs no new code. Loading a save again cannot change the result.
- [`WayFinder`](Scripts/Moti/WayFinder.cs) and [`GuidingHabit`](Scripts/Moti/GuidingHabit.cs): how Moti finds a gentle way over rocks and stairs, a little in every frame, and when Moti shows it without being pushy.
- [`SaveService`](Scripts/Save/SaveService.cs): a crash cannot leave half a save. A damaged file is set aside, and the one before it comes back.
- [`RegionLoader`](Scripts/World/RegionLoader.cs): loads the islands one at a time in the background.
- [`PainterlyWater`](Shaders/PainterlyWater.shader), [`PainterlyGround`](Shaders/PainterlyGround.shader) and [`PainterlyGrass`](Shaders/PainterlyGrass.shader): the painted look, in HLSL for URP.
- [`TideClockTests`](Tests/TideClockTests.cs), [`ExchangeTests`](Tests/ExchangeTests.cs) and [`WayFinderTests`](Tests/WayFinderTests.cs): the rules of the game, as tests.

## Credits and licence

Work by others is listed in [CREDITS.md](CREDITS.md). Everything here is to be looked at and read: see [LICENSE.md](LICENSE.md) before reusing any of it.
