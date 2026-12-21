# Reproducing Task 3.5a

## Scope and versions

The starting point is the uncommitted local 3.5 implementation at bb646341140f2e73d4dccaa2cd783abf8e7b8f1b. A checkout of the commit alone omits that work. [Source digests](sources.json) identify the dirty inputs, including untracked sources, and the changes since then. The [stage contracts](cohorts.json) record ordered cases, commands, binary SHA-256 values, content, catalogue, Core and Full configurations, SDK, platform, elapsed time, CPU time and peak resident bytes. Generated world signatures are hashed per case. "Same build" for an isolated comparison means identical **simulation** DLL. The player revision additionally requires byte-identical Demo DLLs for the access and final sweeps. Observer or harness revisions are identified below.

Use the existing pinned .NET 10 SDK and locked dependencies. Measured SDK 10.0.402. All economy panels are real Sandbox Merchant runs on Ascension 0, StockOnly, active competitors, generator 4, daily content 4, valuation 2, circulation 1, storage 2, itinerary 1 and save schema 12. The player does nothing unless a policy is named. The single seed-48 contrast is excluded from paired estimates. It appears exactly once in the 100 neutral Full cases. Core regenerates the economy with different content. Within a seed, only identical profile and settings form a matched start.

The [archived 3.5 manifest](../task-3.5/manifest.json) is a historical reference. Its binaries predate the final local 3.5 edits. [Historical comparisons](historical.csv) show opening and generation equality by seed. The isolated comparisons use freshly run local controls. Frozen inputs include the old appendix, prices and targets, all jobs, bills, grants, household rules, fiscal flows, orders, geography, opening modes and review spacing. No household cash is treated as spendable market money.

## Rebuild and replay

Run from the repository root in PowerShell. Use a fresh output directory for a new experiment. The scripts use the existing Python environment. The daily panels do not require a Unity installation. Full sweeps stay outside ordinary CI.

```powershell
dotnet restore SaltAndLedger.sln --locked-mode
dotnet build SaltAndLedger.sln -c Release --no-restore
$lab = "work/reproduce35a"
$demo = "samples/SaltAndLedger.Demo/bin/Release/net10.0/SaltAndLedger.Demo.dll"
$ten = "-734282136,-42,42,99,1,2,3,4,5,6"
$eleven = "$ten,48"
```

The baseline builder applies a checked reverse delta to a new directory. It never writes to the original source directories. To use it outside the website open `tools/economy35a_baseline.py` in the repository. The archive restores the original simulation with the old host (`raw`), original simulation with neutral observers (`control`) and correctness-only simulation with the same observers (`fix`). The observer reconstruction uses current reporting fields, including new-site tracking. Compilation paths and later observer edits can change binary digests. Equality here is tested against authoritative saves. Keep the matching original DLL directories for resuming a partial run.

```powershell
foreach ($stage in "raw","control","fix") {
    $base = "$lab/source-$stage"
    .venv/Scripts/python tools/economy35a_baseline.py --stage $stage --target $base
    dotnet restore "$base/samples/SaltAndLedger.Demo" --locked-mode
    dotnet build "$base/samples/SaltAndLedger.Demo" -c Release --no-restore
    $old = "$base/samples/SaltAndLedger.Demo/bin/Release/net10.0/SaltAndLedger.Demo.dll"
    if ($stage -eq "raw") {
        dotnet $old data/content.json --economy-35 --suite baseline --profile full --policy neutral --seed 42 --days 720 --trace 54 --replay --out "$lab/before/food-42"
    } else {
        dotnet $old data/content.json --economy-35 --suite investigate --out "$lab/$stage-forks"
    }
    dotnet $old data/content.json --economy-35 --suite baseline --seeds $eleven --days 720 --workers 4 --out "$lab/$stage"
}
```

For the planner rerun and construction controls use the final host. The five freight tests include the four historical Tools branches. The Fish harness also runs the early labor-release comparison, the Tailor controls and independent scans. See [the fork protocol](forks/README.md) for precise daily exports, actor scope, cash bridges and costs.

```powershell
dotnet $demo data/content.json --economy-35 --suite baseline --seeds $eleven --days 720 --workers 4 --out "$lab/plan"
dotnet $demo data/content.json --economy-35 --suite investigate --out "$lab/plan-forks"
dotnet test SaltAndLedger.sln -c Release --no-build --filter "FullyQualifiedName~Economy35FreightTests|FullyQualifiedName~Procurement35aTests|FullyQualifiedName~ResearchExposure35aTests|FullyQualifiedName~Economy35PrecisionTests" --logger "console;verbosity=detailed" *> "$lab/witness.log"
dotnet $demo data/content.json --economy-35 --suite baseline --seed 6 --days 14 --trace 1 --replay --out "$lab/pottery"
dotnet $demo data/content.json --economy-35 --suite baseline --seed 7 --days 14 --trace 1 --replay --out "$lab/first-pottery"
dotnet $demo data/content.json --economy-35 --suite access --days 720 --workers 4 --out "$lab/measured/access"
dotnet $demo data/content.json --economy-35 --suite legacy --days 720 --workers 5 --out "$lab/legacy"
dotnet $demo data/content.json --economy-35 --suite campaign --out "$lab/campaign"
dotnet $demo data/content.json --economy-35 --suite baseline --seed 42 --days 720 --replay --trace 54 --out "$lab/replay-neutral"
dotnet $demo data/content.json --economy-35 --suite access --seed 42 --days 720 --workers 2 --replay --out "$lab/measured/replay-access"
dotnet $demo data/content.json --economy-35 --suite baseline --policy specialist --research --seed 42 --days 720 --replay --out "$lab/measured/replay-s"
dotnet $demo data/content.json --economy-35 --suite all --research --days 720 --workers 5 --out "$lab/confirmation"
```

The `--research` switch selects version 2 of Specialist, Integrated and Value. Merchant and Neutral keep their original code. Without that switch those three run version 1. `--suite legacy` enforces version 1. Each access case uses a dedicated access policy. A replay reverses insertion order, omits observation, reloads the world halfway and compares final canonical save hashes. The policy object survives that mid-run reload. It has no secret access to future decisions.

## Resume and reduce

For any interrupted panel, append `--resume` to its original command with the same directory, cases, binary and inputs. It reuses complete D720 rows and reruns incomplete cases from the beginning. The manifest rejects a different binary or roster. For example, the measured confirmation can be resumed on the local machine with

```powershell
dotnet work/35a/entry-bin/SaltAndLedger.Demo.dll data/content.json --economy-35 --suite all --research --days 720 --workers 5 --out work/35a/confirmation --resume
```

Individual outputs in `work/35a` are ignored, including bulky event logs, binaries and any saves. The retained case archives have no raw saves. Regenerate the summary tables from those archives, or recheck the independent fork output, using

```powershell
.venv/Scripts/python tools/economy35a_reduce.py
.venv/Scripts/python tools/economy35a_review.py
.venv/Scripts/python tools/economy35a_forks.py --check
```

To collect the original local raw observations again, add `--source work/35a` to both reduction commands. The review step also requires the independent local baseline replays and CI checks. The first reducer accepts `--through plan` or `--through legacy` for a partial study. Use a separate output location when collecting an independent reproduction so that earlier evidence stays intact.

## Reading the evidence

All CSV monetary, inventory and reference-satisfaction totals are in ten-thousandths unless a heading says otherwise. Work uses millionths of a day. Percentages are on a 0–100 scale. Opening D0 is never a paid day. D1–60, 61–180, 181–360, 361–540 and 541–720 are disjoint. The last 60 days overlap the last interval. Cumulative flows are differenced at the boundaries. Stocks, cash and streaks are measured at close. Rows marked 0–60 in machine-readable distribution keys therefore start on D1. A median gives one observation to each seed, regardless of town count. Counts of physical events or town-days give actual denominators, with no inference of independent sampling.

* [Per-case windows](windows.csv) and [distributions](distributions.json) retain separate coverage, employment, sales, idle time, cash, payroll and Tools. [Paired changes](pairs.csv) are right minus left on each seed. Positive and negative directions include reversals even when the median barely changes. The counts for a lower-is-better measure describe the sign, without relabelling it as an improvement. The opening, version, final hash, reviewed attempts and realized results are in [entry.csv](entry.csv). [Company data](actors.csv) and [totals by cohort](counts.json) separate newly paid assets from grants.
* Food and Everyday percentages retain the earlier ratio of total basic purchases at reference satisfaction to cumulative floor due. There is a carried representability residue in that denominator. The nominal daily need is 0.16 and 0.04 per resident respectively. See `food_requirement`, `Need` and both `residual_in_floor` columns. The mutually exclusive welfare flags use the diagnostic 95% / 85% thresholds. The actual extra budget gate uses both covered flags and the existing subunit rule. A town can pass welfare and still miss this gate. `EverydayDespiteFood` counts paid basic Everyday purchases while Food was short. `ExtraAllocated` records a positive discretionary budget. `ExtraStock` specifically indicates Comfort or Luxury stock remaining or purchased with a discretionary budget. `ExtraSpent` includes extra Food and Everyday too. These last two are overlapping sets.
* `no_food` counts zero Food purchases. `ever_seven` and `ongoing_zero` count towns with a historical or current seven-day empty spell by the end date. `positive_again_min` counts proven later purchases after such a spell, from a shorter current streak than the longest, or a later observed interval containing a purchase. The upper bound permits an earlier seven-day episode when there are at least seven empty days outside the final spell. Multiple reversals inside an interval can remain unidentified. `welfare_recovered` is separate and uses the joint welfare history.
* `productive_pct` is scheduled recipe ticks actually worked times workers per recipe over all paid worker ticks. Zero-work wages are split by the recorded limiting cause. A partially productive shift may still be limited. It goes to worked wages including earned fractions. Unfunded requested positions, vacancies and disabled site-days are independent. The sum of both employers' wages exactly equals receipts.
* [Everyday paths](chains.csv) include each in-profile product. Enabled options can overlap, including both Soap recipes. Never add their individual `Potential` fields as feasible capacity. `Ceiling` in the windows uses the best mode per installed site under generous supply and staffing. It ignores competition for workers and material and establishes no feasible joint allocation. The `everyday_ref_` values convert physical production, custody and use to comparable reference satisfaction. Whole-port days sample closing stock. Input and output limit counts include partly productive sites. `CashLimited` is an allocated substitute shortfall. `WithFunds` records paid use. Departures refer to observed daily transitions, so instantaneous player departures can be absent.
* `NpcSales` counts settled ship sale events. `active_sellers` counts distinct NPC firms with a positive increment to sales revenue during a window. An idle observation is a docked hull without movement or settlement in that daily step. [Reported reasons](idle.csv) are end-of-step evidence, sometimes only the latest plan. They cannot establish that the firm had no trade. [The independent scans](forks/README.md) instead bound that question at sampled decisions.
* A potential plan is funded when the search has no blocker, the full estimate and buffer fit current cash and the estimated horizon fits. A partial exploratory leg may still run without such a plan. The company can only spend settled cash. At each investment review a local bill uses eligible pooled stock before buying the balance from the target market. A merchant cannot present ship cargo directly. Successful construction, paid production, company receipts and a town-pool sale are different events. A first sale can include stock from another site in that pool. Operating surplus excludes capital paid. Entry recovery tests the pre-construction cash level and can include unrelated trade. Compare closing cash against the same seed's passive or Merchant alternative to measure incremental liquid results.
* [Access histories](access-procurement.json) and [investment histories](confirmation-procurement.json) record targets, missing quantities, reviews, exploratory legs, arrival settlements and subsequent operation. All three access arms pick the eligible timber town with fewest missing subunits, then ID, on D0. The review spacing is 16 days. All hold when idle. Deficit replaces only the observed shortage rounded to whole cargo. Full bill transports the entire required market line when short, leaving already complete lines alone. Neither rebuys a covered line for the sake of recording movement. Both use the same upstream search, can make repeated voyages, and unload through paid markets. Repricing, shortages and public consumption can break any chain.
* Commercial research uses a simple first-output buyer and wage screen plus real operating orders. It does not forecast a site's discounted lifetime return. Specialist targets logging. Integrated attempts Farm, Mill and Bakery in order. Value starts with a Jeweller. The old policies remain callable. All use ordinary player information. The actual company planner has its own capital and opportunity-cost screens, finite fleet, assignments and rivals. Read [planner limitations](planner.md) before interpreting entry counts.

## Failed runs and controls

The world-generation witness originally failed when producing Tools also consumed Iron needed by a foundry. An old shopping list attempted to quote a larger purchase than remained. The failing build and the witness log remain locally in `work/35a/main-bin` and `initial-world-generation.log`. The current search recomputes deficits and checks every price against final simultaneous availability. The rerun matched all 11 neutral closings, all eight targeted artifacts and five freight payloads from the earlier planner run. Read [the regression and fixture observations](planner.md).

The host then exposed two separate implementation failures. The first research trial skipped scheduled reviews while a hull was at sea. On seed 42 the full-line trial reviewed 43 times instead of 45. The first correction moved review ahead of ship control and immediately discarded a fresh remote order as stale. Both shipping arms then had 45 reviews and zero departures on seed 42. A two-arm regression failed on the missing destination. An unpaid supplier leg now expires by its actual deadline. The hull can reposition to the source before buying. The corrected test sails on D0, spends 58.3002 on three Ore on D8, and receives 75.264 after a 1.536 fee on D12. The two superseded host trials remain in `work/35a/access` and `work/35a/revised`. The latter was stopped after four complete cases. Neither contributes to the measured controls or confirmation.

The final simulation SHA-256 is `590777FF55D05CE8822A58A43A5D37405473B97007202B319110F71AEAE9DF9F`. The planner, legacy and campaign use that simulation with the earlier host, before corrections confined to version 2 and access. The corrected Demo SHA-256 for access and confirmation is `40069B6A9CF810E8171558DB6E5F242F504F2154A9E967C2C2D906CC96BA75D5`. The neutral overlap and independent replay hashes check that distinction. [Replays](replays.json) and [campaign starts](campaign.json) are separate from all panel counts.
