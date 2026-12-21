# Task 3.5c Unity verification

**Both Windows players passed their launch checks.** The standard build keeps C0. C3’s median paired gain in late Food coverage was 5.825 percentage points in the confirmation panel, below the required ten. An isolated development player lets you try C3 without changing the standard game or sharing its saves.

## Launch

Run one of these local Windows Mono players. Keep the executable and its supporting files together.

| Build | Verified executable |
| --- | --- |
| Standard C0 | `E:\Programming\salt-and-ledger\unity\Builds\ArchipelagoLab\Windows-35c\SaltAndLedger.ArchipelagoLab.exe` |
| Isolated C3 | `E:\Programming\salt-and-ledger\unity\Builds\ArchipelagoLab\Windows-35c-C3\SaltAndLedger.ArchipelagoLab.exe` |

To run the ordinary scene, use `python tools/prepare_unity.py` from the checkout, open the `unity` project in Unity 6000.6.6f1, open `Assets/Scenes/ArchipelagoLab.unity` and press **Play**. The first screen is the main menu. An existing replacement for the bundled generation configuration can change the opening. Use the bundled Full configuration to reproduce these observations.

Both players were built from separate projects without the test observer. We checked all 341 files in each local copy against the compiler output and launched the two executables shown here. Each opened a hidden D3D11 window at 1366×768, reached the main menu at day 0 with eight ports and seven ships, accepted a normal window-close request and exited with code 0. No script errors or assertions were logged. The longer interactions below used a dedicated observer build. The standard and trial players use the same Windows launcher. Their different application assemblies and company/product pairs identify them.

## What to inspect

Harbor, the market list and **Compare towns** lead with **Buys now**. For a delivery you have yet to collect, the comparison shows net proceeds for a single ship crate. A dash replaces the net amount when a buyer will take none. The reason is visible beside the offer. The commodity tooltip keeps the theoretical marginal bid separate from a real receipt. A remote estimate can change before the ship arrives.

Harbor prices a sale from your actual holdings. When there is no transferable draft, **For** prices a sample delivery. **Try** identifies a smaller feasible quantity and the net after fees. The manual arrow cannot execute an oversized order. Local stores sell exact fractions. Delivery from a ship can cover a final fraction with one whole crate. A Sell order in the route planner shows the current buyer, constrained by hold size, price and order minimum, before you finish the other stops. It still needs a dock and actual cargo at execution.

Economy shows local income, earned wages, actual spending, current savings and industrial employment. **People & money** adds the saved income per resident and cumulative receipts. **Needs & coverage** separates missing stock and unaffordable goods. Existing zero-rate saves keep that rate across load and retry. The selection screen has no new settings.

## Ordinary starts

Use **Sandbox**, choose **Merchant Company** or **Industrial Consortium**, enter the seed, leave **Ascension 0** and **Stock-sensitive baseline** selected and choose **Begin voyage**. The map uses the bundled Full configuration, ordinary inventories and active firms. Short direct checks at 0.00 and 0.16 agreed on the actions below. The Windows player used the normal setup menu for the first Industrial run and direct ordinary starts for the repeated Industrial run and both Merchant journeys. The scripted decisions are distinct from the inventory fixtures described later.

| Start | Paid action | Follow-up |
| --- | --- | --- |
| Merchant 42 | On D4 one Plank in Alderhaven cost 31. Four days later Brinehaven paid 32 less 0.64 for an actual gain of 0.36. | A two-crate order would have lost 1.26 at dispatch quotes. Two cost 63, with 61.74 net on offer. After the one-crate sale, none of Brinehaven’s seven goods with a full crate in stock had an immediate offer at Alderhaven. |
| Merchant 7 | On D2 three Clay in Brinehaven cost 29. Dunhaven paid 35 less 0.70 on D5. | Dunhaven’s Pottery went from waiting for Clay to a full workday on D6. It hired six workers for 2.25, the town spent 8.10 on Everyday goods and 0.575 Pottery remained. On D7 Clay limited work again. |
| Industrial 42 | Alderhaven’s private Bakery paid 2.70 on D3 without Flour or output. One Flour bought on **Market ↔ Store** cost 28.6666. | A full workday on D4 cost 2.55 in wages and took Bread stock to three. Local demand was zero. Returning to production did not guarantee a sale. |

## Separate C3 playtest

The [development setup](unity/trial.py) works only on an independent copy under ignored storage. It applies the supported 1,600-subunit rate to new identities and passes the setup rate through the preview. It also labels C3 in the setup details. Saved identities still govern load and retry. The [build entry point](unity/BuildC3.cs) sets company `SaltAndLedgerPlaytests`, product `SaltAndLedger-35c-C3` and a distinct application identifier before calling the project’s ordinary build. The standard build keeps company `DefaultCompany` and product `unity`.

On Windows the trial has a separate `%USERPROFILE%\AppData\LocalLow\SaltAndLedgerPlaytests\SaltAndLedger-35c-C3\Runs` folder. This also separates exported reports, text preferences and local world configuration. Use the C3 player for new starts and its own saves. Manually copying an older save into this folder is outside the three-slot UI. The experiment’s run heading assumes C3 even if a manually imported identity carries another rate. The saved rate still determines settlement. No model or rate selector was added. The [isolated PlayMode test](unity/C3TrialTests.cs) exercises the trial’s own setup and preview, first settlement, reload and retry.

## Windows and Editor checks

The licensed Editor was Unity 6000.6.6f1, controlled by Unity CLI 1.0.0-beta.16. Warm-up imports ran on disposable copies of the previous verification’s Library cache. The test and build projects then imported the staged simulation, updated resources and application sources. All three Windows Mono development players use simulation DLL `F4709670BD3808A48161FEEDE316A72E86BE8A7E521BD766C3CB118EEC4E8F43`.

The [Editor results](unity/tests.json) show **78 of 78 EditMode tests** in 202.562 seconds and **100 of 100 PlayMode tests** in 1,299.046 seconds. Neither suite skipped a test. The tests cover the rate on saved runs, daily balances through continuation, retries, preview identity, demand depth, fees and excessive minimums.

With other instances open, the EditMode package relay found port 9002 occupied and connected on 9003. Licensing logged some 404 responses to entitlement queries and also logged successful license updates and entitlement resolution. The Editor imported, tested and built all requested projects. Unity’s compiler service recorded intermittent pipe disconnects and the CLI emitted pre-warm messages on its error stream. We checked the CLI JSON, build output, NUnit case results and player exits separately. Only the isolated verification projects’ background helpers needed normal CPU priority. No existing Editor or relay was stopped.

The [Windows matrix](unity/matrix.csv) passed **504 of 504 assertions**, 63 per layout, with zero failures, script errors or layout concerns. The player ran Compact, Default, Large and Extra Large in both 1366×768 and 1920×1080. Both processes exited 0. All [observations](unity/checks.json) agreed across the eight layouts after excluding panel width, panel height, text size and scroll offset. There were 112 renders. We inspected selected captures at each resolution, including 1366×768 Extra Large for the corrected town picker, offer, comparison and stock labels.

The extra PlayMode test in the isolated C3 project passed in 10.969 seconds. It used the ordinary Industrial 42 start with 55 residents. The menu and preview agreed on the experimental rate, no money arrived on D0 and the town received 8.80 on D1. A reload preserved that income and retry restarted at D0 with the rate unchanged.

The [build identities](unity/build.json) cover the normal player, the observer and the isolated C3 trial. All 57 ordinary application files matched their counterparts in the Editor and build copies. We also matched 27 test sources, the project version and package manifests. The observer build added only its observer source. The isolated trial changed the four documented startup and preview files and included an Editor build entry point. Regenerating the four summaries under a separate output directory reproduced their bytes exactly.

### What the player exercised

The [observer](unity/Unity35cProbe.cs) tested the normal menu, Town Economy, scrolling and selecting all 39 goods, an exact fractional purchase, a rejected whole transfer, stale proposals, route drafting, partial fills, a paid top-up, a late rival, production and a limited Mint exchange. A separate unassisted Industrial 42 start showed `merchant_002` deliver one Plank to Highhaven on D5, closing the open order. A Merchant 42 journey had shown Highhaven willing to pay 36.26 net on D4 and zero on D8. The lower-paying Brinehaven offer stayed profitable.

The Industrial 42 D1 build attempt used the actual second Bakery quote. The kit needed four Planks available for 138, plus 425 in construction cash. The kit still lacked three crates of Bricks and one of Tools. The button correctly blocked construction. This is separate from resupplying the existing Bakery on D3.

An initial Industrial 42 opening showed 55 residents, zero local income, wages of 3, spending of 6.3554 and savings of 1,096.6446 after one day. Six of 27 workers found industrial employment. The Everyday basket had a 2.2 stock shortage and no cash shortfall.

The controlled Pottery cases fixed population at 40 and starting Pottery and Silver at four per town. A four-crate draft showed **Try 1** for 48.3466 after fees. A store could sell 0.1 against a fractional limit of 0.4444. A competing warehouse sale invalidated the earlier quote. The discretionary remainder opened one further purchase after the basic needs were covered, then the town declined both Pottery and Soap. A second version used C3, bought real cargo and sold one crate automatically. The ship was already sailing with three Pottery and one Silver when the D1 credit entered the accounts. Economy showed local income 6.4, wages 6.5, spending 17.1725 and savings 796.2208. The private slot reload matched the session text exactly, retained the pending itinerary and paid nothing twice. The vessel continued to the commissioned Mint. A separate stocked Tailor diagnostic exercised a paid workshop’s next-day recipe change.

### Earlier evidence

The preliminary C0 Windows build passed 252 checks across four scales at 1366×768. Its 52 captures remain in `work/35c/unity/runtime1-1366x768`. Inspection identified an ambiguous bare stock number and a town name wrapping onto its own final character at Extra Large. The final UI labels stock, emphasizes the sale offer and widens the town picker at the larger text sizes. In the final observer run the paid voyage fixture additionally verifies C3 income and captures that screen. Only the final passes count toward the accepted matrix.

## Isolation and repeatability

Run `python tools/prepare_unity.py` from the checkout, then `powershell -File docs/experiments/task-3.5c/unity/run.ps1`. The [runner](unity/run.ps1) uses fresh, separate licensed Unity projects under ignored storage. It compiles both playable builds without the [observer](unity/Unity35cProbe.cs). A third project runs both Editor suites and adds the observer only for its Windows development build. This machine disallows direct PowerShell script files. We issued the equivalent commands interactively without changing the machine’s execution policy. With the printed directory as `WORK`, run `python docs/experiments/task-3.5c/unity/record.py WORK WORK/summary` to [extract summaries](unity/record.py).

The accepted local suites ran from separate `edit` and `play` copies. The build, clean and trial projects each had one worker. The main Editor suites each had two. These local runs began with the same staged files and used the command forms in the runner. The local extraction command was

```powershell
.venv/Scripts/python -X utf8 docs/experiments/task-3.5c/unity/record.py work/35c/unity docs/experiments/task-3.5c/unity --tests edit1.xml play1.xml --project build --buildlog build2.log --cleanlog clean1.log --triallog trial1.log --trialtest trial-test.xml --prefix runtime2-
```

The automated player opens a hidden D3D11 window at each requested size. A same-size render texture captures the actual UI Toolkit panel. The observer changes fields, submits NavigationSubmit and NavigationCancel events, checks hit targets, scrolls and compares on-screen amounts with simulation results. It uses direct controller calls for some new starts and navigation. Rival searches, stale-order creation and fixture preparation use the real session. Save slots are private to each run. Logs, binaries, project copies, renders and raw saves remain in ignored storage.

Physical keyboard and mouse input, controller mapping, operating-system focus and desktop high-DPI composition require a human pass. Model observations and automated interaction cannot tell us whether the choices are understandable or enjoyable.
