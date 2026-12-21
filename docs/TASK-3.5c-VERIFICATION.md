# Task 3.5c · Playtest handoff

**Keep Model C at C0, zero local income, for new games.** Full remains standard and Core supported. C3 pays 0.16 coins per resident-day in a separate development build. It passed selection but missed the one permitted confirmation. No replacement rate was tried.

## Decision

Late medians over ten Full Sandbox Merchant worlds per setting, D661–720. Gain is the median of ten paired Food differences from C0. It can differ from subtracting the displayed medians. A selling world had at least one NPC ship sale.

| Setting | Coins per resident-day | Food | Everyday | Both floors | Food gain | Improved | Selling worlds |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| **C0 · standard** | 0.00 | 17.36% | 0.64% | 0.17% | — | — | 10 |
| C1 | 0.08 | 23.53% | 0% | 0% | +6.17 pp | 8 | 9 |
| C2 | 0.12 | 29.21% | 0% | 0% | +12.22 pp | 9 | 9 |
| C3 · preferred | 0.16 | 29.25% | 0% | 0% | +12.99 pp | 8 | 9 |
| C4 | 0.20 | 33.31% | 0% | 0% | +17.50 pp | 7 | 9 |

**Confirmation on 101–110.** Food rose from 22.69% to 27.79%. Nine pairs improved and nine C3 worlds had a late seller. The median paired change in days meeting both floors was zero. The paired Food gain of **5.83 points missed the required 10**. All 70 main cases completed 50,400 days. The [predeclared rule](experiments/task-3.5c/PANEL.md) prefers C3 among qualifying arms and returns to C0 if confirmation fails.

**Biggest risk.** Neither setting sustains both basics. In confirmation only four of 5,820 late C0 town-days met both floors. C3 had none and late selling firms fell from 49 of 51 to 36. On seed −42 the last C3 ship sale was D185 and the last Food purchase D200. By D208 eight towns had 13,878.3688 coins in household savings and no Food. Six towns held Flour while both Bakery towns lacked it. This is a reproducible passive stall. Whether a player can recognize and repair it remains open.

**Logistics.** On C3 seed 42, one paid Iron Ore diversion using an existing ship brought the first complete Lumber Camp kit forward from D32 to D18. The same-owner extra ship yielded a kit only on D90. A kit window is an opportunity to build. It does not imply a purchase. All 459 observed itinerary sales and 68 demand blocks in the focused comparison agreed with the dock. There was no basis for a general planner change or fleet increase.

**Verdict.** The milestone is ready for manual playtesting. The economy remains unhealthy. All 1,134 .NET tests, 83 Python tests, six Demo checks, 78 Unity EditMode and 100 PlayMode tests passed. One additional C3 PlayMode test and 504 Windows checks passed. Both clean players launched. Automated interaction leaves physical input, desktop scaling and the experience of choosing a route for human review.

## Start playing

Standard Windows Mono player

```text
E:\Programming\salt-and-ledger\unity\Builds\ArchipelagoLab\Windows-35c\SaltAndLedger.ArchipelagoLab.exe
```

Optional C3 development comparison. Use fresh starts or its own slots. Its title identifies the trial and assumes you have not copied in foreign saves.

```text
E:\Programming\salt-and-ledger\unity\Builds\ArchipelagoLab\Windows-35c-C3\SaltAndLedger.ArchipelagoLab.exe
```

For the Editor, run `python tools/prepare_unity.py` from the repository root using the project environment. Open `unity` in Unity 6000.6.6f1, open `Assets/Scenes/ArchipelagoLab.unity` and press Play. New games use C0. There is no income selector. The ten-day market forecast continues to describe town demand even near the commission deadline. Reaching a terminal result freezes actual payments. The [build instructions](experiments/task-3.5c/unity.md) reproduce the separate development copy.

## Playtest card · 25 minutes

Use the **standard** executable. Start a fresh **New Run → Unlimited sandbox** for each exercise, choose **Normal** (Ascension 0), **Stock-sensitive baseline** and Full defaults. Enter the seed, select the company and choose **Begin voyage**. These opportunities came from automated game commands. Your impressions of timing, pricing clarity and effort still need human play. The [step-by-step card](experiments/task-3.5c/PLAYTEST.md) includes prices, warehouse settings and space for notes.

1. **Merchant Company 42 · eight minutes.** On D2 buy one Plank in Alderhaven and sail to Highhaven. Recheck the D11 offer after a rival sale. Bring three Logs back on D17, reaching Alderhaven D26. The recorded round trip cleared 21.8574 coins. Can you spot the rival and judge what to do with leftover cargo?
2. **Merchant Company 7 · seven minutes.** Buy four Clay at Brinehaven D3 and sell to Dunhaven D6. Watch the Pottery Shop on D7. Six workers produced 0.8 Pottery and households bought 0.225. Can you tell which input to ship next?
3. **Industrial Consortium 42 · ten minutes.** Inspect the missing Tool for a Lumber Camp in Dunhaven. Set Alderhaven's Bakery store to buy Flour and Logs up to one each and sell Bread down to zero. Sail to Brinehaven for three Flour on D4 and return to unload D8. Compare Bread, payroll and cash on D13. The full D90 attempt lost 115.2191 in operations. Can you tell when supplying the Bakery or building elsewhere is worth the cost?

Confusing ____________________   Interesting ____________________   Tedious ____________________

## Evidence for review

- [Fixed protocol](experiments/task-3.5c/PANEL.md), [paired results and reversals](experiments/task-3.5c/RESULTS.md), [selection by seed](experiments/task-3.5c/income-windows.csv) and [fresh confirmation](experiments/task-3.5c/confirm-windows.csv).
- [Income and employment examples](experiments/task-3.5c/HOUSEHOLDS.md), [logistics and production chains](experiments/task-3.5c/LOGISTICS.md) and [bounded stall replay](experiments/task-3.5c/stall.json).
- [Builds and verification](experiments/task-3.5c/ACCEPTANCE.md), [experiment replay and resume](experiments/task-3.5c/METHODS.md), [original source](experiments/task-3.5c/before.json), [study lock](experiments/task-3.5c/freeze.json), [checkpoint](experiments/task-3.5c/PROGRESS.md) and [commit checklist](experiments/task-3.5c/CHECKLIST.md).
- Historical reports remain as measured for [3.5](TASK-3.5-VERIFICATION.md), [3.5a](TASK-3.5a-VERIFICATION.md) and [3.5b](TASK-3.5b-VERIFICATION.md).
