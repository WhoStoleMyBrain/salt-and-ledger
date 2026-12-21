# Task 3.5b Unity verification

**Passed.** The licensed Editor ran 76 EditMode and 99 PlayMode tests with no failures or skips. The Windows Mono development player passed 376 checks across eight layouts. These results cover the technical behavior of Model C. They do not measure human enjoyment or resolve balance questions.

## Windows Mono results

The [development build](unity/build.json) succeeded. The simulation DLL staged by `tools/prepare_unity.py` and the Managed copy in this Windows player are byte-identical with SHA-256 `E58ABA39258A545F3D7B08491D63A414E8B32288F52F74D655E658E375E902FE`.

**Automated interaction.** Both launches exited 0. [Eight layouts](unity/matrix.csv) passed the same [47 assertions](unity/checks.json) each, 376 in total. The player reported zero script errors and zero geometry or hit-test concerns. Both 1366×768 and 1920×1080 used Compact, Default, Large and Extra Large with computed Play label sizes 14, 17, 21 and 25. Every pass started at the main menu, selected Industrial Sandbox on seed 42, advanced a day, paused, saved and exactly reloaded. In the unmodified run the public Bakery reported “No current demand” and the town showed both wages and retail spending. The D1 Food purchase cost 6.3554 coins. Everyday had a stock shortfall of 2.2 reference satisfaction. The user could inspect all 39 goods without changing the state.

The company paid 8.0445 for 0.8 Grain. Loading one whole unit without topping up was correctly blocked. A two-stop route used the owned stock and bought the additional 1.2 for 13.2, matching the preview. Missing materials blocked an ordinary construction attempt. In a separate supplied diagnostic a paid Tailor switched from Dye fine garments to Sew silk garments at the next day boundary.

**Rival delivery.** In an unedited Industrial 42 start, Highhaven (town_008) would buy one crate of Planks. On D5 merchant_002 supplied it. The player saw five crates in stock, a 36-coin marginal bid, “Buys 0 now” and “Already enough in stock”. The remote quote also warned of rival deliveries. A positive bid alone is insufficient to plan a profitable voyage.

**Partial delivery and exact continuation.** In the small-town fixture below, a four-crate Pottery draft at Alderhaven showed a disabled arrow and “Try 1 · net 48.3466”. A separate stale click after a competing warehouse sale was rejected. In a fresh copy of the fixture a route sold one of four crates and left immediately with the other three and one Silver. Gross 49.3332 less fee 0.9866 gave 48.3466 net. The observer paused automation, saved during the voyage to slot 2, reloaded byte-for-byte identical session text and continued to Dunhaven (town_004) on D13. The commissioned Mint consumed one physical Silver, credited 95 to the supplier and 25 to the treasury, and blocked an immediate repeat.

**Visual inspection.** The 88 nonblank panel renders remain in `work/35b/unity/runtime3-1366x768` and `work/35b/unity/runtime3-1920x1080`. I checked the oversized order, smaller quote and disabled control at all eight settings. I also reviewed the rival, filled, Harbor, needs, industry, Tailor and Mint states at 1366×768 Compact and the filled, route and map screens at 1366×768 Extra Large. Compact Harbor, needs and partial renders matched the earlier inspected frames byte for byte. The price and reasons were legible in the sampled states. The smallest window with Extra Large text needs scrolling, including to see details after a limit wraps. The observer confirmed all 39 rows were reachable. I did not inspect every scroll position, vessel, world or platform.

## Editor results and investigation

The [earlier attempts](unity/triage.json) remain separate. EditMode first passed 74 of 75 tests. The original departure assertion depended on a particular merchant leaving on day one. That assertion remains on legacy A. A second Model C test follows a real merchant departure through the D5 delivery. The subsequent complete licensed EditMode run passed 76 of 76 in 162.86 seconds.

The first PlayMode pass used an intermediate simulation (`A291BB05…`) from before the last unsupported-configuration guard. It passed 82 of 94 tests. One failure was a Unity package relay connection error during startup. The other eleven assumed historical behavior. Old arbitrary resale, overlapping ship markers, price-limit precedence, fixed staffing and closed cash assertions remain on their applicable control. The new tests check that C market payments leave circulation, arrival can find no demand, a competing substitute closes, a warehouse can reach a demand limit before its minimum price is tested and public work shows a demand constraint in place of payer cash. No diagnostic suppression was added.

A direct stocked replay using `work/35b/unity/stocked` explains two changed timelines. Both are explicitly supplied Industrial 42 starts with construction materials. With two Grain bought through Harbor, a fully staffed private Mill used the second crate by D2, then continued paying wages through D4 while short of Grain. The separate starter Bakery was out of Flour on D3. A legal Sawmill next to the Bakery shared the same four Logs, leaving 2.35 after D1, 0.7 after D2 and none by D3. On D4 the two shortfalls were Logs and Flour. The corresponding historical A tests still require the earlier production counts.

The final [Editor suites](unity/tests.json) used the same staged simulation, application code, styles and data as the player. PlayMode passed 99 of 99 in 765.10 seconds. The five added cases exercise the legacy counterparts of changed C expectations. The 720-day click-through test took 94.10 seconds and the full layout reachability test took 102.28 seconds. Both Editor commands exited 0 with no skips. The first run’s Unity package relay error did not recur.

The local extraction command was `python docs/experiments/task-3.5b/unity/record.py work/35b/unity docs/experiments/task-3.5b/unity --tests edit2.xml play2.xml --project build --buildlog build3.log --prefix runtime3-`. A second extraction to `work/35b/unity/record-final` produced byte-identical tests, build, checks and matrix files. The extractor explicitly refused the failed EditMode run. The accepted test sources, runtime sources, staged resources, observer and simulation in those manifests match the checkout. The player was compiled before the last test-only revisions. Editor test files are tracked per suite, separately from application inputs.

## What changed during verification

The first Windows run passed the Economy and Harbor checks and then caught a missing route warning. Drafting a Sell order at stop 2 while stop 1 was empty left the detailed itinerary quote unavailable. The destination’s current limit can already be read independently of earlier orders. The inline draft now shows that limit and the risk of a rival delivery even when another stop is incomplete. An edit of the remote command in the PlayMode suite and the player probe cover this case. The first run used preliminary DLL `06fee890…`, stored under `work/35b/unity/build1-evidence`. Its player evidence remains in `work/35b/unity/runtime1-1366x768`.

The next run on the final DLL passed the route warning, rival delivery and stale sale checks. A test expected saturation after the first whole Pottery crate. The observed second offer prompted a direct replay. The port had enough Food for the basic basket. As soon as Everyday was also covered, a finite discretionary purchase became possible. We corrected the test, leaving the economy unchanged. The screen at `work/35b/unity/runtime2-1366x768/1366x768-Compact-failure.png` shows the stock of 1.11, **Buys 1 now** and the second net price of 45.9532. The corresponding build inputs and assemblies are in `work/35b/unity/build2-evidence`.

### Reproducing the Pottery result

The [player probe](unity/Unity35bProbe.cs) uses Industrial Sandbox, Full, seed 42, town_001 on D0. For this diagnostic only it sets minimum and maximum population to 40 and starting Pottery and Silver to four crates per town. The direct replay in `work/35b/unity/sandbox/Program.cs` and `work/35b/unity/pottery.txt` repeats the same case with and without the Silver override. The values agree. All reported amounts below are crates or coins, with calculations in integer subunits. At 41/100 prosperity the town has 2.05 initial wealth. The floor is 40 × 10 × 0.04 = 16 reference satisfaction, or 0.4444 Pottery. Once both floors are covered, Everyday desire is 40 × 10 × (0.05 + 0.03 × 2.05) = 44.6, or 1.2388 Pottery at reference 36. Industrial, municipal, construction and incoming claims were zero.

| Completed action | Forecast household Pottery | Town stock | Remaining | Ship limit | Ship cargo | Warehouse | Company cash |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Buy four, unload one | 0.4444 | 0 | 0.4444 | 1 | 3 | 1 | 1008.0004 |
| Sell 0.1 from warehouse | 0.4444 | 0.1 | 0.3444 | 1 | 3 | 0.9 | 1012.9004 |
| Another warehouse sale of 0.01 | 0.4444 | 0.11 | 0.3344 | 1 | 3 | 0.89 | 1013.3904 |
| Sell one from ship | 1.2388 | 1.11 | 0.1288 | 1 | 2 | 0.89 | 1061.5214 |
| Sell another from ship | 1.2388 | 2.11 | 0 | 0 | 1 | 0.89 | 1107.4746 |
| Attempt a third ship sale | 1.2388 | 2.11 | 0 | 0 | 1 | 0.89 | 1107.4746 |

The second crate paid 45.9532 net. The last 0.8712 excess blocked another Pottery crate and a competing Soap delivery. The ship still held one crate and the warehouse held 0.89. This example shows why “buys now” can change even on the same day. The separate floor-only simulation test isolates indivisible delivery without discretionary purchases.

## What the player sees

New Sandbox and Grand Commission games use the ten-day Model C rule. The last game’s rules never become a new-game preference. Schema 12 saves can continue with the original market funding rules. A comparison-only B save is refused before replacing the current world. There is no model selector.

Harbor shows each town’s current buying limit beside market stock. With goods available it quotes the attainable net after fees. A “Try 1” offer leaves the original four-crate draft intact and disabled. Changing the quantity explicitly and clicking again sells the smaller amount. An automated route can fill a smaller quantity within its minimum. Unfilled cargo stays aboard. Selling from a warehouse uses the exact fractional limit. The current ship limit can include a last whole crate. Inspection of another port gives a quote for current conditions only. The route and commodity details warn about rivals and the dock rechecks the order.

The trading rows, details, town comparison, itinerary quotation and controls use the simulation’s demand and settlement previews. Economy separates finite civic money from wages and actual household spending. It reports assigned public jobs, pay and reasons for inactivity alongside next-day projections. Industry retains private affordability and paid-idle warnings. A commissioned Mint describes Silver as a finite conversion opportunity. The player guide, Harbor and automation notes, generated reference and staged encyclopedia explain the new rules.

## Reproduction and isolation

Run `python tools/prepare_unity.py` from the checkout, then `powershell -File docs/experiments/task-3.5b/unity/run.ps1`. The [runner](unity/run.ps1) copies Assets, Packages and ProjectSettings to a unique ignored directory, runs the complete suites, builds a Windows Mono development player through the project’s own build method and launches two automated player sessions. The [observer](unity/Unity35bProbe.cs) is added only in the isolated build copy. The normal scene and normal player contain no test component. With the printed directory as `WORK`, `python docs/experiments/task-3.5b/unity/record.py WORK WORK/summary` regenerates [the summaries](unity/record.py) from a successful reproduction.

Local verification used Unity 6000.6.6f1 and the installed Unity CLI 1.0.0-beta.16. Separate isolated copies under `work/35b/unity` used disposable copies of the previous verification’s Library cache. Busy background compiler and asset workers on these copies needed normal CPU priority during verification. The user’s running Editor state, recovery files, personal save slots and prior experiment files were left alone. All test player slots have unique local directories. Shared reports omit private save and licence data.

The development player runs a hidden D3D11 window at the requested dimensions. The observer targets the real UI Toolkit panel to a same-size render texture and reads its pixels. It sends targeted NavigationSubmit and NavigationCancel events, changes fields, scrolls and tests panel hit targets and bounds. It uses controller and session calls for fixture setup, advancing to the first qualifying rival, creating a stale order and staging the separate sale route. This exercises the real scenes and command handlers. It leaves physical keyboard, mouse wheel, controller, operating-system focus and desktop high-DPI composition for manual checks.
