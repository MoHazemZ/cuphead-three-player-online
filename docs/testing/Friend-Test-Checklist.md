**Cuphead 3P 0.7.8 — two-person manual test plan**

Use this with Friend-Test-Results.csv. The results sheet contains 207 cases; mark PASS, FAIL or SKIP and record the exact setup. Prioritize HIGH cases. A result in one combination does not prove every cross-product of all options.

**Prepare**

Both install the complete 0.7.8 package; all peers should use the same release (protocol 7). Start with a backup/expendable save. Keep a known starting configuration, record who hosts and whether the guest is P2/P3, and change one setting at a time when reproducing a failure. Cosmetic 100% means native opacity: normal damage flashing and animation fades still happen.

First do a short pass: you host/friend P2, swap hosts, then repeat with the guest as P3 in Host 3 Players. In each pass enter a level, shoot together, change character on the map, die/revive, retry, visit shop/equipment and load one DLC boss. Check the visibility matrix before spending a long time on a full campaign run.

**Seat and character combinations — 36 valid lobby combinations**

There are three connection setups: Host 2 Players + guest P2; Host 3 Players + guest P2 with P3 empty; Host 3 Players + guest P3 with P2 empty. Run each with you hosting and with your friend hosting. For each of those six setups, test these six ordered choices:

| Host P1 | Guest P2 or P3 |
|---|---|
| Cuphead | Mugman |
| Cuphead | Rose |
| Mugman | Cuphead |
| Mugman | Rose |
| Rose | Cuphead |
| Rose | Mugman |

For each: correct portrait/pick on both screens; both Ready; map join; enter tutorial; move/jump/shoot; retry; return to map. This gives 36 quick tests, not 36 complete boss playthroughs. Also test simultaneous claims of the same free character, releasing/trading picks, and trying to enter when either player is unready. Picking a character inside an active level is intentionally locked.

**Visibility — all eight toggle combinations**

Set teammate opacity to 40% and friend-bullet opacity to 25%. Test the table on both PCs, with different settings on the other PC to expose accidental synchronization. All percentages below are relative to the normal animation opacity. Your own character, bullets and ghost must remain native; enemy attacks/HUD must not disappear.

| Hide teammates | Hide friend bullets | Show revive | Friend body | Friend bullets | Friend ghost |
|---|---|---|---|---|---|
| Off | Off | Off | 40% | 25% | 40% |
| Off | Off | On | 40% | 25% | 100% |
| Off | On | Off | 40% | 0% | 40% |
| Off | On | On | 40% | 0% | 100% |
| On | Off | Off | 0% | 25% | 0% |
| On | Off | On | 0% | 25% | 100% |
| On | On | Off | 0% | 0% | 0% |
| On | On | On | 0% | 0% | 100% |

Kill only one player at a time. Revive or retry before killing the other. Retry between rows if repeated deaths make the ghost too fast. If a row intentionally makes the ghost 0%, use retry rather than treating the hidden ghost as a failed revive-visibility feature. After an actual revival, the living character must return to that row's body opacity.

Then use the numeric grid in the CSV: body 0, 1, 17.25, 40, 99, 100 crossed with bullets 0, 1, 12.5, 50, 99, 100. Both hide toggles off. Check typing, sliders, reopening the menu, scene changes and restarting. Test invalid/blank input, exact decimals, and comma-decimal input. Invalid input should preserve the last valid value with guidance; opening the menu should not silently change a saved value. Hide overrides its percentage; Show revive overrides body hiding/fading for revive visuals.

**Weapons — the biggest remaining visibility risk**

Test every available normal shot AND EX for Peashooter, Spread, Chaser, Lobber, Charge, Roundabout, Converge, Twist-Up and Crackshot. For each, inspect friend shots at 100%, 25% and hidden; take turns owning/firing the weapon and repeat the guest as P3. Watch travelling bullets, muzzle flashes, impact sprites, split/child shots, lingering trails and explosions. Your own shots must remain visible even if the other PC hides them.

Pay particular attention to Lobber EX explosions, Crackshot secondary shots/turret, Charge EX, Roundabout returning shots, Spread EX and supers. The entire weapon/EX/super matrix was not covered by the local automated run. Test ordinary beam, ghost and invincibility supers plus every available Chalice super. Check that an attack-type ghost is distinct from the actual death/revive ghost. Test plane peashots, bombs, EX and super separately. Homing, spread, arcs and bombs keep their normal attack patterns; they are not all supposed to fly like a straight Peashot.

Have ordinary Peashots cross through/overlap a teammate while firing. They should not be blocked by that teammate. Enemy/world collisions and special weapon behavior should otherwise remain native.

**Menus, controls and private settings**

Shop: both shopper turns; every item name, icon and description; buying; passing turn; leaving/reopening. Equipment: shot A/B, charm, super, Shift unequip, Esc Back, reopen/retry. Esc must not unexpectedly open private pause from a shop/equipment Back action.

Pause during a level: guest alone; host alone; both at once; one resumes while the other remains paused; guest disconnects while paused. The other PC sees who paused rather than the private menu. Shared play resumes after all private menus close. Input, graphics and visibility changes remain local.

v0.7.8 Escape regression: on each PC, test Join P2/P3 address -> player choice -> online root -> native main menu; guest Back on save/player selection; root-map Esc opening native pause and a second Esc closing it; equipment Back through every seat; F8/F10/F11 closure without a second menu opening. Repeat with custom keyboard mode on/off and a remapped Back binding. Native map menus are shared; F10/F11 remain private. These focused regressions supplement the 207-case CSV.

Input: native/custom keyboard on/off on each PC; every primary/alternate binding; clear/cancel capture; rebind/restart. Mouse aim on/off crossed with custom keyboard on/off gives four combinations per PC. Test aiming while running away from the cursor, jumping, crouching, firing upward/downward, locking and switching weapons. If available, test controller/keyboard, keyboard/controller and controller/controller.

Display: different resolutions on the PCs, windowed/fullscreen, resizing, wide/letterboxed aspect ratios, cursor near all corners, arrow on/off, alt-tab while buttons were held and then released. The local arrow should identify your character, not a projectile. Intentional shrinking and native damage flashing are not opacity bugs.

**Custom character and DLC**

Rose should be tested as P1/P2/P3. Check idle/blink, turn, start/stop running, eight-direction shots, crouch, jump phases, air dash, EX, parry/scythe, Smoke Bomb, hit, death, ghost, revival, map walking, plane shrink/restore, victory/results and retry. Film a strange frame with the exact action/direction and compare the same action as Cuphead/Mugman.

Check DLC island travel, Astral Cookie on/off for each pick, Chalice movement/parry/supers, a normal DLC boss and the DLC plane boss. The Chalice tutorial deliberately hides players during portions of its scripted intro; use an active boss for a straightforward living-player visibility comparison.

**Internet and spike-lag tests**

Use separate internet connections for the real internet pass and swap hosts. Play the same short section at Every frame, Every 2 frames and Every 3 frames. Lower rates may intentionally look less smooth; they should not cause permanent freezing, bad sprites, broken control or lost revival.

Check a 2-5 second guest interruption, then about 15 seconds, restoring the connection afterward. Test P2 and P3 separately. Also test normal Disconnect, abrupt guest close/rejoin, host stop, abrupt host close, reconnect during loading/shop/equipment, and alt-tab/minimize. A much longer outage (about 90 seconds) should exceed the reconnection window and fail cleanly, leaving a usable menu/fresh join path. The reconnection window starts when loss is detected, not necessarily at the first missing packet.

Run a 30-60 minute ordinary play session. Record whether a spike affects only the guest picture, only control response, or the host too. Note time, scene, characters, weapons, update rate, visibility settings, and F8's smoothed/latest ping, pending-message count and up/down traffic on both PCs. Temporary freezes during an intentional outage are expected; persistent corruption or failure to recover is the problem to report.

**Third-client coverage**

Two clients cannot verify P2 and P3 simultaneously. Add a third client for join order, simultaneous join, independent three-way visibility, one guest leaving/reconnecting while the other keeps playing, and all six Cuphead/Mugman/Rose permutations. A spare instance can fill the seat; running extra copies changes CPU/bandwidth load, so label that setup when reporting performance.

**Report a failure**

Use: Case ID; 0.7.8 on both?; host PC; guest seat; characters; level; weapon/EX; exact visibility values; update rate; steps; expected; actual; whether host also stuttered; latest ping/backlog; clip/screenshots from both views. Copy each game's BepInEx/LogOutput.log before reopening. Record a short clip beginning before the failure if possible. Example: “WEP-XX — I host, friend P3/Rose, Lobber EX, friend bullets hidden, explosion remains visible on my screen; own bullets unaffected.”

Start a separate record for each symptom. Do not change five settings at once while trying to reproduce it.
