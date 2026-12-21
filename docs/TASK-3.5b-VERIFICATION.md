# Task 3.5b · Model C decision report

**Keep C as the new-game default. Its implementation passes the technical checks. Its economy needs design review.** Profitable shipping persists, yet work and paid meals become scarce. A merchant can succeed while the towns lose purchasing power. No protected price, wage, kit, household curve, grant, geography, starting stock, fee, deadline or Mint term was changed.

## One-page assessment

The same ten Full Sandbox starts used a passive Merchant, StockOnly, Ascension 0 and active rivals. Percentages are medians of the ten world rates over all 720 days. Late counts are totals for D661–720. A reproduces the repaired 3.5a game, B only covers ordinary payment shortfalls, and C combines demand limits, settlement and feasible public work.

| Same seeds | A | B | C |
|---|---:|---:|---:|
| Food minimum covered | 53.77% | 71.78% | 34.13% |
| Everyday minimum covered | 0.125% | 10.29% | 3.02% |
| Employment | 32.24% | 60.28% | 5.80% |
| Productive share of assigned work | 40.27% | 45.36% | 98.79% |
| Late NPC firms selling by ship | 0/50 | 50/50 | 46/50 |
| Profitable late circuits / completed | 0/3 | 375/375 | 128/149 |
| New NPC sites | 0 | 2 | 12 |
| Net change in tracked coins | 0 | +428,154.49 | −77,975.42 |

**Trade persists.** Across 100 Full neutral C worlds, 432/510 NPC firms sold from ships late, up from 0/510 historically. There were 2,363 receipts in 94 worlds, 39,540.7904 coins of late realised ship margin after fees, and 1,504 profitable circuits among 1,777 completed. Margin excludes wages and unsold cargo. Six worlds had no late ship sale.

**Households can spend earnings, but too few get them.** Median employment was 5.72%. Median Food coverage fell from 99.99% in the first 60 days to 19.64% in the last 60. Eleven worlds went the whole run without Everyday purchases, improved from 54 historically. Late median Everyday coverage was only 0.00023%. Just four worlds ever bought Luxury goods. Every matched C world had lower Food coverage and employment than A.

**Industry is possible and difficult.** NPCs built 98 sites in 44 worlds. All produced, 43 recorded a matching warehouse sale, and in 80 cases the owner recovered its pre-build cash at some point. Only 37 sites met all three conditions. No new NPC hulls appeared in this cohort. The research policies built twice in 30 runs, up from zero. Only one recovered its cash. Missing materials blocked 1,268 of 1,350 investment reviews, including 1,058 missing Tools.

**Two trades explain the change.** On seed 42, [a rival bought three Ore](experiments/task-3.5b/ore.json) for 55.20 and sold them four days later for 75.264 after fees. The buyer made Iron that day. On [D171 of the forced Fish run](experiments/task-3.5b/FOCUS.md), the town had no Fish or Bread. It quoted 29 but wanted zero. Households had neither cash nor a wage payment. The first crate sold on D184 and the other on D351. The town's 1,253.4077 civic coins did not finance this offer.

**Playability.** A visible quantity, smaller executable order, proceeds after fees and reason make the immediate decision legible. The player can still be surprised by arrival conditions and by new discretionary demand after a first fill. No human enjoyment or usability finding is implied by the automated checks.

### Three decisions for review, in order

1. **Should basic needs support more paid work when households run out of money?** Test the interaction between feasible jobs, local staple production, relief and household income first. Tracked money fell in 99 of 100 worlds. The paired comparison cannot isolate which C rule drives that decline.
2. **Should firms be able to secure a complete construction kit?** Compare a time-limited, paid material hold with today's open-market procurement before considering any cheaper bill or starting supply. A delivery now creates no right to keep the goods for a future build.
3. **How should small towns pay for the last crate?** The 5,933 indivisible fills included 3,186.078 excess crates priced at 102,108.0554 coins, 6.63% of ordinary payouts. Decide whether to retain full payment or test another settlement rule. Any change must still permit access to a first crate.

These are unimplemented proposals. [Full comparisons and paired reversals](experiments/task-3.5b/RESULTS.md), [individual cases](experiments/task-3.5b/windows.csv) and [technical acceptance](experiments/task-3.5b/ACCEPTANCE.md) support the assessment.

---

## Money, prices and supply in the 100 neutral worlds

Across 984 towns the [account ledgers](experiments/task-3.5b/accounts.csv) reconcile in subunits. Opening civic balances were counted once. Contract escrow remains finite and inside the accounting boundary. This cohort used no Mint exchanges. These are aggregate coin amounts.

| Money entering or leaving finite accounts | Amount |
|---|---:|
| Gross ordinary sales, including retained fees | +1,539,921.4841 |
| Public industrial payroll | +241,398.4620 |
| Companies buying goods, including market kit lines | −1,054,170.6583 |
| Households buying goods | −1,603,675.7382 |
| **Change** | **−876,526.4504** |

The overall contraction accompanied a sharp shift in who held cash. Household savings fell from 1,216,186 to 159,953.1964 coins across the panel. NPC cash rose from 434,574 to 847,176.6935. No NPC firm reached zero cash. [Company records](experiments/task-3.5b/actors.csv) provide the individual balances and late sales.

The [cash-flow map](experiments/task-3.5b/SETTLEMENT.md) separates transfers and capital from market flows. Median combined household savings per world went from 8,601.5387 at D60 to 1,078.5034 at D720. Median full-run Food and Everyday coverage were 35.74% and 3.17%. The median productive share of hired work reached 98.87%, while total employment remained low. Nearly all assigned work can be productive even when few people work. The separate integrated [Bakery trial](experiments/task-3.5b/bakery.json) ended with 0.0001 coins after wages of 1,331.8067.

Actual Everyday production was 51,365.9652 reference points against 1,124,726.4 minimum need. Paid consumption was 43,887.8271 and nominal desire 1,500,542.3887. Both basic floors were covered on 11,601 town-days, including only 114 of 59,040 in the last 60 days. Of 984 towns, 839 went seven consecutive days without basic Food at least once. At the close, 429 were still in such a stretch. The opportunity to spend savings therefore seldom translated to discretionary demand. In the Core ten, median Food, Everyday and employment were 33.45%, 1.80% and 4.98%. Late ship sales reached 41/50 NPC firms. Core uses a separate layout.

Of 27,630,720 daily port-good price samples, all 214,560 bids at the configured ceiling lacked a one-crate buyer. No marginal price inversions were observed. A high marginal bid can coexist with no support for a delivery. There was repeated Tool turnover in C, including the loss-making case below. Across all 150 C cases, the conservative screen found no proven resales of goods with zero end use. The [traffic data](experiments/task-3.5b/traffic.csv) establish minimum resales and real aggregate uses. They cannot establish profit on each individual resold unit, or exclude every possible exploitation strategy.

## What changed in play

Start `unity/Assets/Scenes/ArchipelagoLab.unity`, press Play and choose **New Run**. Grand Commission and Sandbox both use C, with Full as the standard profile. Core uses the same settlement and hiring rules. The player has no economics switch. The [player guide](PLAYER_GUIDE.md), [Harbor guide](HARBOR.md) and [automation guide](AUTOMATION.md) explain the offer, warehouse and route controls.

* **At the dock** the offer combines real uses and stock with delivery precision, prices and fees. A remote offer can change while sailing. An oversized exact manual order fails unchanged. Enter the indicated smaller quantity. Automated commands use the largest qualifying prefix, then follow their Skip or Wait rule.
* **At work** public employers compete for the same workers as private sites. The public plan needs feasible inputs, room for every output and a local use or reachable outlet. Public wages enter the household account when workers are hired. Private employers still pay for assigned idle staff. Households use actual income and savings. They can still lack money even when merchants can find a buyer.
* **In the town accounts** a town's old balance is a finite civic fund. Ordinary accepted sales issue gross once. Only the seller's net is spendable by the company. Retail and market purchases remove money. The Mint still costs 400, takes four days and converts one delivered Silver per four days into 95 supplier coins and 25 Crown coins, up to 16 times. Authorities and accepted orders have finite funds.
* **On reload** schema 12 stays A with its original accounting. New C and experimental B saves use schema 13, with model and policy settings checked. The player host rejects B. Wrong identities and malformed state are rejected before replacing the current world. See [save compatibility](SAVES.md).

### The stock and wages assumptions

Ten days is a provisional planning horizon. Shared Food and Everyday budgets, alternate goods, active recipes, feasible labour and transport, paid bills, funded commitments and free space bound the offer. An inferred build is conditional. It never gives the owner a reservation. The [demand and staffing notes](experiments/task-3.5b/DEMAND.md) explain how one Grain stock serves Food and a Mill without being counted twice. They also document the conservative NPC route change when a full stack would take several customers to clear.

One whole ship crate may close a positive fractional gap. Local warehouses trade to the actual subunit. In the 40-resident floor-only test, one Pottery covers the 16 points needed for ten days and blocks a second seller. In a separate Windows player run with enough Food, covering Everyday let households budget extra purchases. Total forecast demand rose from 0.4444 to 1.2388 Pottery. The town bought a second crate and refused a third. The most extreme controlled offer paid 92.9907 of 93 coins for excess Shoes. The excess remained on the shelf and blocked further Everyday sales for forty days. The excess cost is measured at the time of sale. A later real use can consume some of it.

## Evidence behind the verdict

### Did liquidity prevent real trade?

On the [same day-96 stock](experiments/task-3.5b/d96.json) in seed 42, six Fish grossed 111.8038 across the inventory edges. Model A's town had 8.7591 and could not pay for even the first crate. B covered exactly 103.0447. The seller would get 109.5677 after fees. C refused for a different reason. Existing stock of 3.2126 Fish already covered 1.9911 of assigned use. This was an isolated quote on one snapshot.

Starting fresh, the [original repaired control](experiments/task-3.5b/original-fish.json) sold six on D82 and one on D100 on the partial branch. B's first three six-crate deliveries cleared on D74, D88 and D102. In C the first available crate cost 30.5403 and returned 28 after fees on D87. Repeating the trip at any price lost 48.0614 over 47 Fish and 19 loads. A mixed Merchant on the same C seed made 643.1785 trading income, sold ten products to five towns and made its last sale on D718. See [attempts](experiments/task-3.5b/fish.csv), [welfare at both ends](experiments/task-3.5b/welfare.csv) and [the focused studies](experiments/task-3.5b/FOCUS.md).

B shows the risk of removing the cash test alone. In Full neutral seed 2, no Jewelry was used. By D720, 51.7678 crates had been produced from zero opening stock. Firms had sold 62. Even subtracting the fees for all firms and goods leaves a 1,700.4817 coin gain in this category. This establishes profitable repeat sales over a finite experiment. [Replay through D540](experiments/task-3.5b/resale-B.json) records the first checkpoint showing excess turnover. B and C differ in staffing, pay, demand and settlement. Their difference cannot isolate any one change.

### Do residents benefit from jobs and supply?

At reference prices 40 residents need eight coins daily for the floors. Ten paid jobs at 0.50 leave three coins missing. Twenty at 0.80 leave eight after the floors. The spending tests establish that actual income can support discretionary purchases when stock and wealth permit them. Neither a quote nor a forecast counts as spending.

The [historic 1.43%](experiments/task-3.5b/denominator.json) measures Everyday **production** of 16,050.423 reference points divided by a 1,125,255.6 minimum over 28,131,390 resident-days. Actual purchases supplied 15,861.8889. Nominal desire is a separate wealth-dependent measure. A fully supplied Pottery Shop could make 0.8 crates daily, or 28.8 points for 720 residents. In C seed 7, town 004 made 5.872 Pottery in 720 days and sold it all. The site recorded 283 Clay-limited days and 433 Logs-limited days. Town 005 received no Clay despite regional stock. The separate Tailor intervention needed both supplied inputs and the next-day switch to Clothing. See [Pottery](experiments/task-3.5b/pottery.csv) and [Tailor](experiments/task-3.5b/tailor.csv).

### Can a firm enter industry?

In the [seed 42 paid script](experiments/task-3.5b/timber.json), A and B paid for a Lumber Camp. Both showed rising early book value and declining cash. Without a sale rule neither recovered its outlay. C's second Ore came six days after the merchant left the smelter. The D63 bill lacked two Planks and a Tool. The neutral C rival that built a Lumber Camp on D145 paid 419.6085 and recovered cash on D226 without a matching pool sale. On the Merchant start an NPC Fishery built on D181 sold on D220 and recovered cash on D289. Cash can recover through other businesses.

Two C integrated Farm cases entered, produced and sold. Seed 99 paid 470.9421 on D160 and first regained pre-entry cash on D208. Seed 4 paid 565.6085 on D384 and never recovered by D720. Cash fell from 2,521.5011 before entry to 2,076.9367 while Company Value rose from 3,047.9280 at D365 to 3,694.7879 at D720. See [investment records](experiments/task-3.5b/investments.json) and [entry decisions](experiments/task-3.5b/entry.csv). The integrated seed 2 procurement loop bought back a Tool and ultimately lost 8.1644 on the round trip. The comparison retains that policy limitation.

### Can a player understand a refusal?

The observed Harbor showed a suggested one-crate net of 48.3466 on a four-Pottery order. On the ordinary Industrial 42 start a rival delivered Planks at Highhaven by D5. The panel said “Buys 0 now” and “Already enough in stock” beside a still-positive bid. The remote footer warned that another delivery could get there first. Inventory and the offer make that local rejection inspectable. A new customer cannot infer a guaranteed arrival price or future demand from the current quote. Predicting how long households will remain short of income is particularly difficult. [Windows evidence and coverage](experiments/task-3.5b/unity.md) separate real rendering, targeted UI events, fixture setup and outstanding human interaction.

## Human playtest plan

Use Full, StockOnly, Ascension 0, rivals active and fresh starts. Keep a day-zero checkpoint per exercise, alternate who tries each branch first and record guesses before showing the outcome.

1. **Trade** on Sandbox Merchant 42. Compare a Fish-only rule with a freely chosen mixed route through D180. At each departure record expected volume, net, return date and cash at risk. Compare with actual fees, margin, time spent waiting and retained cargo.
2. **Town development** on Sandbox Merchant 7. Compare passive observation with importing Clay and Logs to a Pottery town. Check jobs, wages, actual purchases and the next missing input at D30, D60 and D90. Ask whether the player can explain the change and finance another shipment.
3. **Competition** on Sandbox Industrial 42. Inspect the remote Planks offer at Highhaven before and after the D5 delivery. Replay from the same start. Predict whether a load would sell, try a different destination or quantity, and explain what the route will do with unsold stock. Include physical mouse, keyboard or controller use on each tester's normal display.

## Verification and reproduction

### Technical status

All list entries below use the corrected simulation SHA-256 `E58ABA39258A545F3D7B08491D63A414E8B32288F52F74D655E658E375E902FE` and Demo `DE21B8652AB4C8A437C77988595D970F45DE604053668220AE7A46583418E5B1` where applicable. See the [run checks](experiments/task-3.5b/checks.json), [acceptance matrix and commands](experiments/task-3.5b/ACCEPTANCE.md), [Unity record](experiments/task-3.5b/unity.md) and [implementation checkpoint](experiments/task-3.5b/PROGRESS.md).

* .NET 10.0.402 locked restore and Release build passed with zero warnings and errors. The final complete suite passed **1,107/1,107** with no skips, including 48 in the targeted run. The targeted cases are a subset. World generation, Grand Commission, NPC companies, adaptive logistics, expanding economy and circulation passed their six Demo checks. The archived checks retain the rules they exercise.
* Portable host scenarios for 8, 10 and 12 towns passed. Short Core and Full replays started C without a model flag. Python passed 78 tests. Data/schema validation, 156 generated reference files, strict documentation, staging, freshness and whitespace checks passed.
* Licensed Unity 6000.6.6f1 imported isolated project copies. EditMode passed 76/76, PlayMode 99/99. A Windows Mono development player passed 376/376 automated checks across 1366×768 and 1920×1080 at Compact, Default, Large and Extra Large. The 88 rendered captures support visual inspection. The tests used real controls with targeted events and separate setup calls. They include a partial itinerary sale with a voyage save and reload, a stale order, rival competition, warehouse sales, household and job displays, Industry, and a Silver exchange. Physical input, desktop focus, high-DPI composition and human play remain unverified.
* The [fixed panel](experiments/task-3.5b/panel.json) completed 20 A, 20 B and 150 C cases, **190/190 through D720**, 136,800 world-days, 2,470 checkpoints, no omitted cases. C includes the matched ten. All 20 A control saves matched the [preserved original](experiments/task-3.5b/control.json) byte for byte. The Full neutral C seed 42 replay with reversed insertion order, midway reload and observation changes matched the panel. See [opening identities](experiments/task-3.5b/identities.csv), [strict resume checks](experiments/task-3.5b/resume.json), [negative controls](experiments/task-3.5b/damaged.json) and [22 deterministic regenerated tables](experiments/task-3.5b/regenerated.json).
* Separately, [12 passive campaign starts](experiments/task-3.5b/campaign.json) reached D720. The [controlled active Merchant](experiments/task-3.5b/commission.json) succeeded at D60 after 338.7518 in purchased inputs, 17.45 wages, 461.521 private capital and 400 for the Mint. It closed with 777.2772 and all four goals. Its idle control failed at D720 with zero goals. The active witness uses a controlled paid materials fixture. The ordinary starts determine whether construction is accessible without that setup.

### Reproduce locally

After the locked build use the following PowerShell commands from the repository root with a fresh output directory. The [methods](experiments/task-3.5b/METHODS.md) also give full panel, pilot, archive, sharding, resume and regeneration commands. [Unity instructions](experiments/task-3.5b/unity.md) use an isolated runner. Only the comparison runner accepts an economics override.

```powershell
$demo='samples/SaltAndLedger.Demo/bin/Release/net10.0/SaltAndLedger.Demo.dll'
$p='work/35b/review'
dotnet $demo data/content.json --economy-35 --profile full --seed 42 --days 720 --trace 54 --replay --out "$p/c42"
foreach ($model in 'A','B','C') {
    dotnet $demo data/content.json --economy-35 --suite focus --model $model --out "$p/focus-$model"
}
dotnet $demo data/content.json --economy-35 --model B --seed 2 --days 540 --trace 527 --out "$p/resale-B"
dotnet $demo data/content.json --grand-commission --check
```

### Where to inspect the implementation

* `src/SaltAndLedger.Simulation` contains the policy and settings in `RunIdentity.cs`, the shared calculation in `RegionalDemand.cs` and `SaleQuote.cs`, the ledger in `SettlementFlows.cs`, and the staged transitions in `RegionalWorldState.cs`, `RegionalDailyProduction.cs` and the regional planning, automation and save files.
* `samples/SaltAndLedger.Demo` and `tools/economy35b_*.py` provide the research runner and reducers. The [predeclared comparison](experiments/task-3.5b/PANEL.md) fixes the horizon, policies, roster, timing and controls.
* `unity/Assets/SaltAndLedger/Runtime/ArchipelagoLab` contains the player interactions. `data/player-help.json` and `tools/generate_docs.py` feed the reference and in-game encyclopedia. The test sources live alongside the .NET, Python and Unity suites.

The [pre-change snapshot](experiments/task-3.5b/before.json) identifies the dirty local implementation and baseline binaries. All 110 previous study files, both earlier verification reports, the appendix and the eight protected data files retain their original SHA-256. Full still has 39 goods, 37 industries, 41 daily recipes and 12 optional rules. Core membership is unchanged. Earlier pilots, interrupted verification logs and corrected controls are retained separately. No historical working tree was reset, no balance changes were made and nothing was published.
