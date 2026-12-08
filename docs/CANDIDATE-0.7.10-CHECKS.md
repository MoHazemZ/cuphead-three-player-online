# Cuphead 3P 0.7.10 local checks

Built for Windows x64 GOG Cuphead 1.3.4 + DLC, Unity 2017.4.9f1, BepInEx 5.

- Written: host card input/early Ready gate and host-only optional Ready setting (default off); scene discovery/alpha/camera cleanup; stable client layout/canvas sorting; UDP receive endpoint reuse; atlas-clone title fix; native zero-size overflow text capture; Rose card names and full custom front artwork.
- Compiled: production C# plugin against the actual game Mono assemblies; portable project Build.ps1 also succeeded.
- Launched: three isolated game copies with disposable save directories; the installed game folder was not modified.
- Observed: actual Beppi cards allow host Back and difficulty changes regardless of opener; blocked Ready/missing-character starts stay Active and retain their callback. Ready-on and host-direct starts load actual Simple/Regular Beppi. Both guests see the boss/title sprite. Rose front artwork and power/EX labels display on guests for Rose in P1/P2/P3. Native locked items and browsing loadouts remain intact; Cookie super-name previews on the power-selection back match their actual variant.
- Gameplay regression: late map join/three-seat cap, map/equipment/shop Back, unique choices, weapon aim/travel, own/enemy projectile protection, independent teammate/bullet opacity, death/revival, private settings, plane and DLC Glumstone/Chalice scene transitions passed.
- UDP loopback: 64 host and 64 guest peer-isolation rounds, malformed opener rejection and independent reply routing passed on .NET 10 using the exact UDP source. Actual game Mono UDP was also exercised by the three-process simulated network run.
- Simulated network: 2% and 5% packet loss with jitter/duplication passed; a 15-second P2 datagram blackout reconnected while P3 stayed connected. Lost moving-sprite appearance and material refresh at 1/2/3-frame intervals recovered. Ready policy remained synchronized after reconnect.
- Archive: ZIP CRC and real RAR test/extraction passed. Both have identical 44-file payloads, with the online DLL and README changed plus one new Rose card PNG compared with 0.7.9. Game assemblies, GOG/DLC compatibility files and gameplay sprite sheets are unchanged. No test probe, saves or user configuration is shipped.

## Discovery-only timing samples

Median milliseconds per discovery operation, 3 alternating repeats of 4 iterations in actual game Mono. These are not FPS or whole-frame measurements.

| Scene | Old global scans | Scene-scoped lists |
| --- | ---: | ---: |
| scene_level_old_man | 9.524 | 0.697 |
| scene_level_tutorial | 3.535 | 0.135 |
| scene_map_world_2 | 5.670 | 0.400 |

Client checks: 200 unchanged ticks performed zero layout calls; rect/clip changes, re-show, sprite/fill/material, text/font, kind rebuild, parent reparent/resize and dirty-canvas grouping passed. Scene discovery membership/order and same-frame spawn/enable/reparent/destroy matched the old scans; six CanvasGroup alpha cases passed in each sampled scene.

The full gameplay suite used build 916636519d62bbfd663548c9866c51bbe30dc742109383b3227f70220b7de171. Subsequent display-only alias/atlas/art changes received the focused final card/all-seat tests. Final packaged DLL: 033424c396c5b62598356f1445b8930a0ea26532338e733f32c3ffedfad9f124.

## Unrun or limited

- Real internet and the friend’s PC remain unverified; simulated network tests do not prove those conditions.
- Actual physical keyboard retest was inconclusive; the successful key tests are scripted/raw-Escape checks in the actual native game menus.
- With Astral Cookie, the front Super summary retains the base themed alias; the power-selection back shows the Cookie variant. Gameplay and unlocks remain native.
- Not every boss, screen size or Steam transport was exercised.
- Timing samples do not establish a universal FPS improvement.


## Later plum palette update

The front-card PNG was recolored with built-in imagegen to plum paper, rose-pink trim and cream labels. Dimensions remain 1183 x 1329. PNG decoding, ZIP CRC, RAR extraction/payload parity and a per-file comparison passed; only the card PNG differs from the delivered orange-palette package. The DLL is unchanged. The recolor was visually inspected as a texture; the game was not relaunched for this color-only update. Current checksums are in SHA256SUMS-0.7.10.txt and the accompanying card-update records. Earlier in-game screenshots show the orange palette.
