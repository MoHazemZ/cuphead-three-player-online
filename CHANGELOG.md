# Changes from v0.7.4 to v0.9.1

v0.9.1 targets Windows x64 GOG Cuphead 1.3.4 with The Delicious Last Course, Unity 2017.4.9f1 and BepInEx 5. Install the same release on every participating PC. The maximum remains three players. Two-player hosting is still available.

## v0.9.1

- A standing or locked mouse-aim dash follows the visible facing. F10 adds an independent **Dash toward cursor** option for P1, P2 and P3. It starts off. Dashes keep their native distance, timing and cooldown.
- Mercy's new idle uses 15 poses with fixed boots and a blink. Corrected 293 sprite positions or sizes across 49 animation groups and removed walking poses from two map idle loops.
- The ki scythe appears on regular, pink-contact and Whetstone parry frames on foot. Only the Whetstone charm grants its usual axe hit.
- F11 pink glow survives restarts and retries. Fixed lost offline projectile tracking and a filter that hid Lobber, Spread and fully charged shots. Only video settings need Apply.
- Online pause freezes Mercy's animation clock and applies the game's paused music and effects mix. The boss bar hides while paused so the pause message stays readable. A returning guest enters after play resumes.
- With the optional disconnect hold off, a timed-out guest leaves the fight in either room size. The host continues playing while the guest's seat is reserved for up to 60 seconds. A voluntary departure frees the seat immediately.
- Late arrivals start with the gameplay audio mix and hear the host's selected map track. Only the joining guest receives the missed music cue.
- Protocol 11 is unchanged. Use 0.9.1 on all PCs for the new pointer controls.

## v0.9.0 — Mercy's ki scythe and online rooms

- Mercy folds his arms, animates on the plum equipment card and celebrates with a rose-pink energy scythe. His Whetstone spin uses eight new drawings. Boss entrances, defeats and revivals have their own effects. F11 includes optional pink shot glow. Keep the same powers, damage, weapon names and timing.
- Hosts can choose a three-second countdown after the last pause closes and a temporary hold if a guest drops out of a fight. The native pause menu can interrupt the countdown. Both switches start off.
- Add room passwords, host approval, a lock that hides the listing, and a temporary reconnect ticket. Access settings last for the room. Use a trusted network.
- Test the selected IP port before joining. Review the last 30 seconds of replies, timing variation and missed checks in F8. Save the history with local F9 diagnostics.
- Adjust P2 and P3 sprite update rates separately. Auto is opt-in. Guests can turn on short movement smoothing for teammates in F11. The receiving player requests a current scene after delays during a transition.
- Add a boss damage share column to optional team statistics. Move multiplayer results labels clear of the stats table.
- Protocol 11 requires everyone to update together. The four new sheets are included in the full download.

## v0.8.9 — Room recovery, menu input and rendering

- Protect a reconnecting player's seat by matching the previous peer address and name. Keep duplicate join detection tied to the advertised player number after P3 becomes P2.
- Keep the last picture on a same-scene reconnect until the new camera is ready. Start the two-second timeout for missing artwork after receiving the camera.
- Ignore acknowledgements for unsent data. Bound the reliable queue, retransmission window, receive work and field lengths. Reject malformed updates before changing cached sprite or UI state.
- Refresh every tracked sprite and graphic in a 30-capture cycle. Preserve the first guest's scene when a second guest joins, and release temporary atlas and material resources when the scene ends.
- Split long public UI labels into ordered parts. Keep a newer card position when delayed text arrives. Keep private equipment data separate.
- Restore Left and Right navigation on the native character selector. Cache per-slot Mercy preferences and keep the mod usable if the optional portrait cannot load.
- Let X and Z work inside typed hostnames. Reserve Esc for Back and pause. Show the configured online key on the waiting screen.
- Align the native health panels after P3 promotion, keep the local arrow and its label clear of the boss and connection displays, and fit player names around the marker.
- Check backup contents before publishing a new snapshot. Validate both plugin assemblies and include backup regression tests in CI.

[Local verification](docs/RELEASE-0.8.9-CHECKS.md)

## v0.8.8 — Mercy, lobby recovery, rendering and backups

- Renamed Rose to Mercy in character selection, the native player labels, equipment artwork, arsenal heading, results and team statistics. Existing player slots, game powers and sprite identifiers stay compatible.
- Reject incompatible guests individually. Preserve the waiting room and any existing reconnect window even if another join arrives immediately.
- Keep a disconnected player's character reserved while they reconnect. Reclaim a connected guest's lost map controller and avoid sending duplicate character updates to P3.
- Check message boundaries before acknowledging or applying a datagram. Ignore duplicate latency replies and drain empty UDP packets.
- Keep delayed frames from restoring hidden cameras, sprites and equipment graphics. Preserve removal updates when another guest finishes loading. Clear stale loading state on exit.
- Anchor the rescue marker to the ghost. Normal floor and plane tracking are unchanged.
- Publish a complete backup after all saves have copied. Separate backups made within a second and skip unrelated and mixed-content folders during cleanup.

[Local verification and limits](docs/RELEASE-0.8.8-CHECKS.md)

## v0.8.7 — Online recovery and local display

- Automatically show surviving teammates after the local ghost floats out of parry range. This F11 option starts on and preserves both the saved opacity and projectile settings. Hide the local arrow while the ghost is out of play.
- Add optional teammate nameplates, a ping and missed-check display and synchronized victory statistics for up to three players. Each screen controls these independently.
- Add boss bar position, size, opacity, number and marker controls. A host can set a custom three-player boss multiplier with optional death and revival scaling.
- Save the last successful UDP address and seat for manual reconnect. Provide a Clear shortcut button in F8.
- Separate handshakes from initial game state, discard retired join attempts, release stale pending UDP peers and bound how much incoming traffic one connection can process in a frame. Stop searching the reliable queue once messages fall beyond the selective acknowledgement window.

## v0.8.6 — Party management and boss health

- The native Controls screen shows the local player's profile online. Restore Defaults and conflict replacement apply locally. Offline, the list stops at P3.
- The host can remove P2 and P3 individually from the pause menu or F8. Confirming P2 removal promotes an active P3 without resetting their character, controls or inventory. Removing P3 leaves P2 in place.
- The host can enable harder three-player boss fights and optionally adjust effective health on death and revival. Normal one- and two-player fights retain the original calculation.
- A local display switch adds a smooth HP bar with remaining and maximum effective HP, percentage and the next available phase threshold.
- Install this build on all PCs. Protocol 10 carries seat changes and boss readings.

## v0.8.5 — Rose animation and results

- Adjusted the size and alignment of 260 frames, including jumps, rolls, running shots, parries, map walks and plane EX attacks.
- Linked 87 missing frame names to existing art, including alternate character animations and revive poses. The DLC swap keeps Rose in the closing portal until the native shatter.
- Preserved the beam effect separately from the character casting it. Guests can retry sprite lookups as textures load.
- Results show the selected heroes with seat numbers. With Rose and one friend, P1 appears on the left. With three players, P1 and P2 share the left side of the scorecard and P3 appears on the right. Guests no longer receive the hidden glow layer's extra text.
- Fixed cleanup after a failed UDP bind and on debug logging shutdown. Direct IP connections now explain when an IPv4 address is required.

## v0.8.4 — Independent map menus

- Open the game’s equipment card, item grid and checklist privately. The card follows your selected character.
- Enter Porkrind’s store independently, including the DLC store. Other players can shop at the same time or keep moving on the map.
- See when a teammate is shopping or equipping. Only the host validates and saves changes to each player’s inventory.
- Each PC has its own in-game pause menu. The party stays paused until all players continue.
- Keep original colors for P3, align prompts with local input and restore missing letters in descriptions.
- All PCs need the new version for protocol 9.

## v0.8.3 - Find sessions, private game menus and movement

- Find IP sessions on LAN and Radmin VPN in Join Game or F8. Each listing shows a temporary code and open seats. P3 uses the host's second port. Stale listings expire, and hosts can turn off listing.
- Open a separate native game menu on each computer. Friends see a pause notice. Play resumes when everyone closes their pages. Guests can leave individually. Only the host can retry or change the shared scene.
- Mouse aim uses native eight-way directions and muzzle positions on foot. Running keeps shots facing forward. Stop or hold Lock to turn. Planes retain original firing and facing.
- The marker tracks the floor during jumps and follows the aircraft in flight. It hides while a game menu is open.
- Equipment cards follow the character each player picked. Rose keeps the illustrated card and uses the game's original weapon, charm and Super names and descriptions.
- P1 gets a shop description and price as soon as an item is selected. Everyone sees item changes during that first turn. Guests also see whose turn it is in the shop and equipment menu.

## v0.8.2 — Aiming, player marker, pause and Rose

- Esc and Pause use the game's original level menu. F10 and F11 remain private. Esc closes an open mod page before it can reach the game.
- A single cursor visibility rule handles fullscreen, windowed mode and private settings. The pink and white crosshair is adjustable in F10 and F11.
- Ground aiming uses the player's center for facing, native pose and shot direction. The muzzle stays between the player and close targets. Plane peashots and basic lasers follow the cursor, with leftward plane facing.
- The adjustable F11 marker has a high-contrast arrowhead, shaft and numbered badge under the local player.
- Rose's equipment front uses the active UI sprite and restores the original plate when another character takes a turn.
- Full Copy-Paste ZIP and RAR with the multiplayer base, loader, GOG compatibility, Rose animations and updated guide. Protocol 8 and the three-seat limit are unchanged.

## v0.8.1 — Connection generations, diagnostics and build checks

- Protocol 8 adds a per-datagram connection generation, validated before ACK/data handling. Every PC must update; protocol 7 builds cannot join.
- New nonce-correlated joins/Welcome, immediate same-peer handover and bounded recent-generation replay rejection; returning player input/pause resets independently and stale input uses each peer's own clock.
- Per-player F8 traffic rates reset on link replacement/disconnect; P3 remains correctly measured without P2.
- P2/P3 copy controls with exact-port tagged P3 invites; preserved plain/base address support and corrected character/update wording.
- Focused F9/F8 local diagnostics export with bounded plugin logs and pattern redaction; configurable key and preserved native/private shortcuts.
- Update checker and repository links target this project.
- Primary build runs HookCheck before packaging; explicit portable game/loader references, linked-source protocol/session tests and CI workflow.
- Plum Rose artwork, game assemblies, animation sheets, DLC files and gameplay balance retained.
- The exact update-package DLL passed a three-copy gameplay regression and local UDP loss/jitter/reconnect simulation. See [v0.8.1 verification results](docs/RELEASE-0.8.1-CHECKS.md); real internet and a friend's PC remain unverified.
- GitHub provides the mod-only Plugin-Update ZIP; each player needs an existing Cuphead GOG 1.3.4 + DLC installation. The complete local copy-paste archive bundles game data and is not uploaded.

## v0.8.0 — Boss-card controls, optional Ready, performance and Rose card

Promotes the tested local 0.7.10 candidate, with the full plum Rose card. The version constant is the only production source change during promotion.

- Host difficulty selection and Esc/Back work on native cards opened by P1, P2 or P3.
- Ready/missing-character checks run before the native card consumes its level-entry callback, avoiding a stuck Loading state.
- F8 host-only Require everyone Ready toggle, off by default. Host-only confirmation starts directly when off; Ready-on retains all-player gating.
- Captures native overflowing equipment text with zero-size rectangles, restoring guest power/EX labels.
- Restores guest boss/level title sprites by resolving atlas clone names against original asset names.
- Rose equipment uses a full custom front-card texture replacing Cuphead, plus the existing portrait on the native power-selection back, with themed names and original item/effect descriptions; gameplay and unlocks remain native.
- Reusable scene-scoped discovery refreshed each capture, per-capture ancestor alpha/camera classification reuse, unchanged client UI layout suppression, grouped dirty-canvas sorting and UDP endpoint reuse.
- Retains protocol 7, three seats, custom art, DLC compatibility, local display options and earlier fixes.
- Complete RAR/ZIP downloads and checksums accompany the GitHub release.

## v0.7.9 — Performance cleanup

- Removed per-float temporary arrays and temporary UTF-8 byte arrays in the serializer, preserving bytes and protocol 7.
- Reused per-connection unreliable payload storage, with independent peer ownership and unchanged reliable retransmit storage.
- Reused input/camera writers, visibility/arrow lists and arrow style; cached fixed reflection metadata and reused shop labels/menu-state comparisons.
- Retained existing input/gameplay/animation timing, send cadence, dynamic sprite discovery, periodic recovery, native Escape behavior, three seats, all character assets and GOG DLC files.
- Exact-source wire/lifetime tests, target-Mono operation benchmarks, scripted three-player gameplay/menu/visibility/revival/DLC checks and fresh protocol-7 simulated loss/reconnect checks passed.
- The full package changes only the online plugin and README relative to v0.7.8. Overall frame performance remains inconclusive; [measurements and limits](docs/PERFORMANCE.md).

## v0.7.8 — Escape / Back routing

- Esc backs through ONLINE CO-OP, Join Game, Player 2/Player 3 and address pages to the native title menu. While editing an address, the first Back finishes editing.
- Save and player selection retain native Back behavior, including a connected guest's Back input.
- On the root world map, Esc opens the original map pause menu. In an open native map menu, equipment card, shop or map dialog, it performs Back instead of opening YOUR SETTINGS.
- Equipment detection now checks its independent active state. Back follows the existing three-player equipment sequence through each connected player's turn.
- Esc closes an already-open F8 lobby or private settings page first. That key press is consumed until release, preventing a second menu from opening underneath.
- Guests use the displayed host scene and native-menu state to distinguish root-map pause from submenu Back. Native map Pause input can be relayed by P1, P2 and P3.
- Private pause during levels remains available. F10 and F11 remain private settings shortcuts on maps and in levels. Native map menus are shared; private controls/display pages stay local.
- Protocol remains 7. Three-seat limits, custom character, DLC compatibility, native health HUD, visibility controls and previous network fixes are retained.

## v0.7.7 — Local player and projectile visibility

Open F11, or F8 > My display, and scroll to the visibility controls.

- **Hide teammates:** hide other living players only on your screen, including map avatars. Your own character remains visible.
- **Teammate opacity:** independently set a slider or type any valid percentage from 0 to 100, including decimals.
- **Always show teammates needing revival:** enabled by default. Other players' death ghosts and revive/join visuals remain at native opacity even when living teammates are hidden or set to 0%. Disable it to apply normal teammate hiding/fading to those visuals too. Your own ghost remains visible. After revival, the living teammate returns to your selected setting.
- **Hide friends' bullets and weapon effects:** hide owned shots/effects from other seats while keeping your own shots visible.
- **Friends' bullet opacity:** separate slider and typed 0–100% percentage. It does not change your own shots or enemy attacks.
- Hide toggles override the corresponding opacity value. Every PC saves its own preferences; your friend's settings do not change your screen.
- Defaults preserve 40% teammate opacity and 100% friend-shot opacity, with hide toggles off and revival visibility on. Native damage flashes/fades are preserved.
- Rendering filters do not disable damage, collision, parrying or revival and do not hide enemy attacks or world sprites. Per-camera changes are restored after rendering, so one viewer's preference does not alter the visuals streamed to others.
- Explicit shot ownership covers weapon/projectile factories, including iterator factories and Lobber's separate explosion effect. Enemy-tagged projectiles are excluded; stale shot metadata is pruned.
- Protocol changed from 6 to **7** to carry shot-owner and revive metadata. Older-protocol clients cannot join; update all PCs together.
- Added a 207-case friend-test checklist and results template covering multiplayer combinations. These are manual test aids, not a claim that every case passed.

## v0.7.6 — Packet-loss recovery and network controls

- Continuously changing sprites and UI receive periodic full refreshes. A lost one-time appearance/UI field can recover while position or other fields continue changing, without reconnecting.
- Material-property refresh scheduling now counts transmitted updates. The previous rendered-frame schedule skipped some material IDs at lower send rates; recovery now runs at every supported rate.
- Hosts can choose **World updates: Every frame / Every 2 frames / Every 3 frames** in F8. The selection saves and can change during a session.
- Lower update rates can reduce upload traffic at the cost of motion smoothness. They do not eliminate network latency or guarantee a fix for lag spikes.
- F8 shows the **latest measured ping** alongside smoothed RTT, the reliable-message backlog, and separate P3 ping/backlog information for a three-player host.
- Existing automatic reconnect and character reservations remain. Protocol stayed at 6 for this update; v0.7.7 later advanced it to 7.

## v0.7.5 — Native online menus and original health HUD

- Added **ONLINE CO-OP** directly below START on the title screen, using the game's native fonts, selection colors and sounds.
- **HOST GAME:** choose two or three players, then use the original save and P1 character selector.
- **JOIN GAME:** choose Player 2 or Player 3, edit or paste the host's base IP/hostname and port, then Connect. P3 automatically uses the next UDP port; both guests enter the same base address.
- Added connection feedback, editable IP entry, Paste IP and Back navigation. Gamepads navigate the actions; keyboard or clipboard supplies the address. Invalid pasted addresses display feedback.
- Save selection displays connection/waiting status and the host's LAN/VPN address. C copies the base address. F8 offers adapter selection and optional public-IP lookup.
- F8 opens/closes the native online submenu on the title screen. On save screens, maps and levels, it opens the lobby with host/join controls, unique character picks, Ready states, IP copying/pasting and Steam options where available.
- Restyled the F8 lobby and F10/F11 private settings with the paper-style theme. The old grey save-screen sidebar is hidden when the native menu is available.
- Restored the game's **original animated health sprites**, normal HUD scale and three-player positioning. Removed the plain Arial health boxes/color bars and inherited eight-player spacing. HP changes use native health animation/sprites.
- Retained only P1/P2/P3 as playable seats. Extra joining, debug overlay, difficulty/keyboard-player entries and unused coin counters remain disabled.
- Native menu adaptation credits [Xillo23/CupheadOnlineCoop](https://github.com/Xillo23/CupheadOnlineCoop); its MIT license is included. This project retains its own three-player networking.

## v0.7.4 baseline retained in v0.7.8

These features already existed in v0.7.4; they were not newly introduced by v0.7.5–v0.7.8.

- **Three-player online co-op by IP:** the host runs gameplay and saves progress. Guests join an already-running map automatically, including P3 connecting before P2. Two-player sessions remain supported.
- **Any seat can select Cuphead, Mugman or Rose:** the host validates unique character reservations, including simultaneous requests. F8 shows each seat's selection and Ready state. Changing/releasing a pick clears Ready; all connected seats must be Ready before entering a level from the map. Characters can be traded on the map by releasing and repicking. Reconnecting within the existing window keeps a pick when still available; otherwise a free pick is assigned and Ready must be set again. Session-owned selection is retained through retries and DLC transitions.
- **P1 custom-character selection:** Left/Right on the original orange player-selector row cycles all three characters; selection saves per slot and works solo or while hosting.
- **Custom Rose artwork:** 1,273 drawings across 115 action sheets, 1,181 alternate sprite bindings, and 353 revised drawings. Ground, map, plane, DLC character-event and solo-result artwork use the game's animation timing. The Whetstone axe-parry artwork becomes a rose energy scythe. Plane shrinking remains an intentional control. No new animation pack was added after v0.7.4.
- **DLC compatibility:** retained GOG initialization/compatibility files and custom DLC-event artwork.
- **F10 input customization:** primary/alternate keyboard and mouse bindings, gameplay/menu actions, function-key shortcuts, camera shortcuts and equipment-only Unequip. Custom keyboard mode is optional; native mappings remain available. Shift unequips in equipment without changing its gameplay Dash/shrink function.
- **Mouse aiming:** uses the gameplay viewport, corrects the ground muzzle ray and per-shot plane peashot offset, and displays a small rose crosshair. Plane peashot, peashot EX and basic laser follow the cursor; weapon-specific arcs, homing, spread and specials retain their behavior. Each guest aims independently.
- **Friendly-projectile filtering:** prevents friendly characters/firing hitboxes from incorrectly blocking player shots. Normal walls and enemies still stop applicable projectiles.
- **Per-player private settings:** shared gameplay pause with local controls/display pages; other players see who paused and can open their own pages. Resolution, fullscreen/windowed mode and VSync save locally. Gameplay resumes when all private pauses are released.
- **Player readability:** local-player arrow/number and per-viewer teammate fading. v0.7.7 expanded the visibility controls described above.
- **Text/icon fixes:** readable host shop item names/descriptions in the native board area, matching TrueType guest fonts, world-space/tutorial text replication, atlas-aware icon lookup, preserved UI draw order and removal of white missing-icon blocks. Scene transitions wait for pending asset loads before unloading bundles.
- **Connection tools:** F8 Copy/Paste IP, adapter selection, optional public IPv4 lookup through ipify, status/traffic information and automatic reconnect attempts for up to 60 seconds. Default base UDP ports are 27960 for P2 and 27961 for P3. Direct internet play requires a reachable host route; no automatic LAN discovery or router port forwarding was added.
- **Save handling:** host-owned progress and configurable changed-save backups, retaining up to ten snapshots by default when starting online sessions.
- **Camera controls:** host F6/F7 zoom on maps and Run & Gun stages; Home resets. F8/F10 open their menus without changing camera size.
- **Distribution:** full copy-paste RAR/ZIP with README, loader, both plugins, custom artwork and compatibility files; source build script and attribution/license notices.

## Verification and remaining limits

- Each version compiled against the supported game assemblies. The repository build script also compiled the online/GOG compatibility plugins.
- v0.7.5: three local processes exercised map/ground/plane/DLC tutorial loads and original HP animation/scale; native menu and private-settings screenshots were inspected.
- v0.7.6: three local processes exchanged real mod traffic through simulated delay/jitter/loss. Checks included 2% and 5% loss profiles, a 15-second P2 blackout/reconnect while P3 remained connected, moving-sprite field recovery, and material recovery at all send rates. These are historical protocol-6 checks, not fresh protocol-7 reliability results.
- v0.7.7: three local views checked independent opacity/hiding, own-shot visibility, enemy exclusions, Lobber effects, real death/parry/revival, plane rendering and a DLC Glumstone load. The full weapon/EX/super/effect matrix was not exhaustively played.
- v0.7.8: real Escape was observed backing out of the host Join P2 lobby. Three-instance scripted checks passed guest save Back, native map pause/Back for each seat, equipment turns and local overlay/settings closure. Physical guest/map/equipment and full keyboard-profile checks remain unverified.
- Full RAR and ZIP payloads were independently extracted/compared, ZIP CRC and RAR integrity passed, and no QA probe is shipped. v0.7.8 changes only the online plugin and README relative to the v0.7.7 full package; character/DLC payloads are retained.
- Real internet/ISP/Wi-Fi/NAT behavior, a long multiplayer soak, every boss/weapon/DLC combination and physical gamepad coverage remain unverified. This is an experimental pre-1.0 release.
- Client rendering remains sprite/UI-based; this update does not add replication of every non-sprite effect. The inherited update checker still queries the original upstream repository, so use this repository's release page for these 3P packages.
