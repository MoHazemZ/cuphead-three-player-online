# Third-party notices

This source repository contains the online mod source, compatibility-plugin source, and custom artwork. It excludes the game's assemblies and decompiled source. Copy-paste release archives are described separately below.

## Used at build time (downloaded by NuGet, not stored in this repository)

| Component | License | Source |
|---|---|---|
| BepInEx.Core 5.4 | LGPL-2.1 | https://github.com/BepInEx/BepInEx |
| HarmonyX | MIT | https://github.com/BepInEx/HarmonyX |
| MonoMod (HarmonyX dependency) | MIT | https://github.com/MonoMod/MonoMod |
| Microsoft .NET Framework 3.5 reference assemblies | MIT | https://github.com/microsoft/dotnet |

## Used at run time, but not part of this repository

- **BepInEx 5.4.23.5** (LGPL-2.1, with HarmonyX/MonoMod, MIT), the mod loader the player installs.
  A release package that bundles BepInEx must include BepInEx's `LICENSE` file and a link to its source.
- **Steamworks.NET** (MIT) and the Steamworks SDK, **Rewired**, and **Unity**, which ship with Cuphead.
  The mod calls them from the player's own installed copy of the game and does not redistribute them.

## Cuphead

Cuphead is © StudioMDHR Entertainment Inc. This is an unofficial, fan-made mod. It is not affiliated
with, endorsed or sponsored by StudioMDHR. It requires a legitimate copy of the game. The build
references the player's own installed game assemblies; no game files, decompiled game code or game
assets are part of this source repository. The screenshots in `docs/images` show Cuphead gameplay
(© StudioMDHR) recorded with the mod, to illustrate what it does.

## Copy-paste release contents

The copy-paste archives include the mod loader, both plugins, custom textures and modified compatibility files under Cuphead_Data. The archives require an existing Cuphead installation. The original source licenses and bundled loader license notices are retained.

## Xillo23 / CupheadOnlineCoop

Native menu adaptation: https://github.com/Xillo23/CupheadOnlineCoop, MIT. Copyright (c) 2026 Cuphead Online Co-op contributors. Full license in licenses/Xillo23-CupheadOnlineCoop-MIT.txt. The adaptation covers Text cloning and insertion/navigation of a virtual native menu entry; networking remains this project's implementation.
