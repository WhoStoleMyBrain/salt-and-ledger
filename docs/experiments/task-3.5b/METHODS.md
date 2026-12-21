# Reproducing the three economies

The [protocol](PANEL.md) predates the treatment observations. [Starting state](before.json) identifies the dirty local source. It includes the repaired 3.5a implementation and untracked files. Git HEAD alone cannot reproduce it. Keep prior reports and binaries separate. Current numerical inputs came from data/content.json and the unchanged ten-day trial horizon. Current machine evidence records SDK 10.0.402. The standalone host reads the simulation directly.

## Rebuild and run

The exact release commands used for the measured DLLs are below. The private laboratory in work/35b/panel/final is ignored. For a fresh rerun set `$p` to an existing empty directory before copying the binaries and running the commands. Preserve old output, especially the baseline files and interrupted records. Use the same binary directory for every model. Assembly digests in [the panel manifest](panel.json) identify the run independently of source or commit labels.

```powershell
dotnet restore SaltAndLedger.sln --locked-mode
dotnet build SaltAndLedger.sln -c Release --no-restore -m:2 -nodeReuse:false
$p="work/35b/panel/final"
Copy-Item -Recurse samples/SaltAndLedger.Demo/bin/Release/net10.0 "$p/measured-bin"
$demo="$p/measured-bin/SaltAndLedger.Demo.dll"
foreach ($model in "A","B","C") {
    dotnet $demo data/content.json --economy-35 --suite baseline --model $model --seed 42 --days 30 --trace 1 --replay --workers 1 --out "$p/pilot-$model"
}
foreach ($model in "A","B","C") {
    dotnet $demo data/content.json --economy-35 --suite focus --model $model --out "$p/focus-$model"
}
dotnet $demo data/content.json --economy-35 --suite campaign --model C --out "$p/campaign"
foreach ($model in "A","B","C") {
    dotnet $demo data/content.json --economy-35 --suite panel --model $model --days 720 --workers 5 --out "$p/$model"
}
```

The measured simulation is SHA-256 E58ABA39258A545F3D7B08491D63A414E8B32288F52F74D655E658E375E902FE and Demo is DE21B8652AB4C8A437C77988595D970F45DE604053668220AE7A46583418E5B1. [Earlier diagnostic runs](prior-runs.json) and [the preliminary resume check](prior-resume.json) are separate. A pre-confirmation review identified invalid account overrides outside the supported rules and a case where B changed an internal public booster decision. Both were corrected. The entire measurement including A and B started afresh on the corrected build. See [the verification record](../../TASK-3.5b-VERIFICATION.md) for the tests.

The measured panel and separate forks ran concurrently after the targeted checks, early pilots and D96 snapshot. There is no shared simulation state. Replay runs the same policy with reversed insertion order, omits observation, reloads at halfway and compares final portable save hashes. The policy's own memory stays in the host during reload. Every panel run also serialises, restores and verifies byte-level save identity at the close. A pilot trace covers the 14 days starting at D1. A separate C Full neutral replay reached D720, reloading at D360 and tracing D54 through D67. Compare the final digest with the neutral panel row on 42 using

```powershell
dotnet $demo data/content.json --economy-35 --model C --seed 42 --days 720 --trace 54 --replay --out "$p/replay42"
```

The default model for general runs is C. Pass `--model A` to access the repaired control or `--model B` for the shortfall comparison. Historical `investigate`, `tailor` and `shocks` fixture suites explicitly retain A. A separate experimental horizon uses `--horizon N` on a C baseline. The primary panel fixes the horizon at 10 days. To run a single investment policy as used in confirmation, use `--suite baseline --policy integrated --research` with the desired model and seed.

### Resume and integrity

Append `--resume` to exactly the interrupted command, including worker scope and path. The identity key binds both assemblies, model, horizon, schema, generation and catalogue profiles, raw content, charter, pricing, difficulty, source revision, policy generation, checkpoints, duration, shard count and replay options. The manifest checks the entire ordered roster. A complete row must match that key, seed, profile, policy, horizon and final checkpoint. Failed or incomplete rows restart from day zero. Earlier failure evidence must be copied aside before a rerun. For parallel shard directories use `--shard 0/2` and `--shard 1/2` with the same model, root and build. The checked study used one shard per model. The fixed reducer accepts a whole panel.

A [corruption exercise](damaged.json) takes copies of the verified C Merchant observation on seed 3 at D500. Each copy loses one subunit of a payment, stock, cost or fee-related field, or one paid ship order. The reducer must reject all six. This check is repeated by the risk script.

The locked pilot C output was copied to an isolated resume directory. Reusing the same options skipped the complete case. Changing model or seed raised the resume mismatch before simulation. [Resume checks](resume.json) retain the measured commands and rejection evidence.

```powershell
Copy-Item -Recurse "$p/pilot-C" "$p/resume"
dotnet $demo data/content.json --economy-35 --suite baseline --model C --seed 42 --days 30 --trace 1 --replay --workers 1 --out "$p/resume" --resume
dotnet $demo data/content.json --economy-35 --suite baseline --model B --seed 42 --days 30 --trace 1 --replay --workers 1 --out "$p/resume" --resume
dotnet $demo data/content.json --economy-35 --suite baseline --model C --seed 43 --days 30 --trace 1 --replay --workers 1 --out "$p/resume" --resume
```

### Compare the old control

For these pre-change commands only, set `$p="work/35b/panel"`. The [twenty control replays](control.json) link every A case to the preserved 3.5a simulation DLL and the [historical archive](../task-3.5a/manifest.json). A copied comparison wrapper adds local endpoint capture. It references the unchanged original simulation DLL and excludes the unrelated shock suite. The capture checks all 13 historical observations per case and both save digests. No raw saves are published. To repeat with the original local files, give the wrapper and both replays fresh destination directories.

```powershell
.venv/Scripts/python tools/economy35b_control.py work/35b/original work/35b/baseline "$p/ref2"
foreach ($kind in "neutral","merchant") {
    dotnet "$p/ref2/bin/Release/net10.0/Reference.dll" --suite matched --policy $kind --research --days 720 --workers 3 --out "$p/original-$kind"
}
.venv/Scripts/python tools/economy35b_control.py work/35b/original work/35b/baseline "$p/control.json" --collect $p
```

For A the verification checks whole schema 12 bytes. B and C use schema 13. The physical comparison removes just SchemaVersion, ConfigurationFingerprint, StateFingerprint, the three new identity fields Model, SettlementVersion and ReplenishmentDays, and each port's new Flows. It retains all other fields including local balances, firm assignments, random streams, routes, selection state and economic history. The opening generation signature is compared separately. Profiles differ deliberately. Inspect [the paired opening and closing hashes](identities.csv).

### Rebuild the tables

The gzip archives contain aggregated observations and host actions. All digests are checked before reduction. Rebuild the tables from the retained data with

```powershell
.venv/Scripts/python tools/economy35b_reduce.py
.venv/Scripts/python tools/economy35b_focus.py
.venv/Scripts/python tools/economy35b_cohorts.py
.venv/Scripts/python tools/economy35b_risk.py
.venv/Scripts/python -m unittest discover -s tests/python -p test_economy35b.py -v
```

To collect the original raw data and keep the first run intact, include the separate replay42 command and create a fresh archive folder containing a copy of control.json. Append `--source $p --archive path/to/fresh/archive` to the panel and focused reducers. Use the same archive with --archive for the risk check. Run the cohort script on the resulting tables with its own --out option. A separate `--out path/to/new/tables` regenerates only the summaries from the retained archive.

## What was measured

Units are 10,000 per coin, crate or reference satisfaction point and 1,000,000 ticks per recipe-day or worker-day. A window called D1–60 subtracts the D0 counters from D60. The D661–720 and D1–720 windows overlap the disjoint windows. The implementation uses the same [3.5a definitions](../task-3.5a/METHODS.md) for all shared indicators. Important additions follow.

* Each committed panel transition reconciles physical goods across public stores, private stock and cargo against extraction and processing outputs minus mandatory inputs, boosters, purchases for actual consumption, municipal use and all paid kit lines. No panel policy executes a project, Mint exchange or authority export. The checks include private pending material basis and any construction contributions. Household wage receipts reconcile to public industrial wages, private wages and the distinct 40-coin labour component of each paid vessel order. Seed 3 Merchant and Value caught this extra component at D500. An earlier reduction check assumed only industrial wages. The [town flows](accounts.csv) distinguish B shortfalls, C payouts, public industrial pay, household payments and firm purchases including market kit materials. Noncommercial payments count separately. Deltas in total cash must equal these net flows plus Mint issuance. The reducer independently verifies this at every checkpoint, including fee, wage, FIFO, Company Value and closure checks.
* [Window rows](windows.csv) record Food and Everyday basic coverage against floors including carry. Need is nominal Everyday floor without carry. EverydayTarget comes from the population and wealth curve before affordability or the discretionary gate. Actual quantity supplied, delivered and consumed are distinct reference totals. GateOpen counts both representable floors. LuxuryUnits and luxury are physical purchases and expenditure. PoorRecovered counts first observed returns to a positive basic Food purchase after seven zero-purchase days. Welfare recovery uses both diagnostic thresholds. The [chain table](chains.csv) keeps town-market stocks, private pools, transit, output, shipped quantities, competing uses and actual paid household consumption distinct.
* [Actor data](actors.csv) record individual opening and closing finances and fleet, new assets excluding starter grants, actual trading reach, goods sold, recipes worked, unsold cargo, fees and FIFO. Active sellers by revenue include warehouse sales. Ship sellers require an actual settled ship sale. Repeats count subsequent receipts for the same owner, destination and product. Each hull starts a circuit on its first loaded departure and closes it upon physically returning to that origin. There are no overlapping circuits per hull. Realised margin during the circuit subtracts released FIFO and fees on those actual sales. Profitable counts positive realised margins at completion. A sale made later at the return port, cargo still held and wages stay separate. Last sale uses the latest observed day across firms as of the close. D0 is zero when there is no sale. [Late operations](late.csv) give every firm, including the player, in D661 to D720. Sales, Quantity, Gross, Fees, Basis, net and ship_margin use actual ship settlements in those days. Cycles, Profitable and CycleMargin are attributed on the day of return and can include earlier earnings. Surplus is the change in the entire business's operating surplus after expenses, including warehouse sales and wages. A rise in value or positive ship margin alone does not establish company profitability.
* [Orders by reason](orders.csv) include settled quantities from ships and stores and unfilled physical ship cargo at automated sale commands or explicit research dock attempts. Retry quantities can recount the same retained cargo. Marked prices and hypothetical opportunities considered on other islands are excluded. Warehouse rules with no executable proposal have no sale command. Partial limits are attributed from the same decision snapshot where possible. The diagnostic quantity does not represent unique lost demand.
* AboveDoubleTarget counts daily port-good stocks at least twice the pricing anchor. This is a glut indicator. BidCeiling counts marginal bids at the configured maximum. UnfillableCeiling counts those with no supported one-crate demand or cash. Inversions compares current marginal bid to current ask where both exist. Effective prices weight settled payments by actual volumes across products. Zero volume gives zero in these aggregate rate columns. Product mix can change. OvershootUnits measures excess over supported demand on the permitted last crate, and OvershootCost values only that excess at its actual gross marginal edges.
* NPC concentration uses each firm's share of closing Company Value. HHI sums squared percentage shares. No bankruptcy command exists. Zero cash, days without cash and inability to pay are different observations. [Entry and research records](entry.csv) separate reviews, intent, dispatch and actual construction. [New sites](investments.json) distinguish paid work with a representable output, a first matching pool sale and first later cash recovery to pre-entry balance. Other activities can contribute to that balance.
* [Distributions](distributions.json) weight each seed once. [Pairs](pairs.csv) show right minus left on each seed and signs of individual changes. A to B isolates ordinary settlement liquidity. B to C combines demand and work rules with several monetary changes. A zero indicates equality to reporting precision. No arm was selected by ranking.

### Looking for repeated purchases without use

As an additional descriptive check, [commodity traffic](traffic.csv) compares gross volume settled with all physical supply across the region. It includes all traded goods in D1 to D720 and D661 to D720. Each window starts with all existing market, warehouse and ship stock. Add all new output, deduct actual household, input, booster, municipal and construction use, then check against all closing stock. A settled quantity exceeding all available supply proves that at least the excess sold more than once. This is a conservative lower bound. If a buyer later used some stock, or a seller handled less than the entire regional supply, this comparison cannot exclude repeated local resale. Payments are gross. Costs, fees and owner-level operating outcomes remain in separate tables.

## Execution ledger

The three [primary manifests](panel.json) have the identical simulation and host hashes specified above. Each lock used one unsharded invocation per model with five workers. The [compressed A](A.jsonl.gz), [B](B.jsonl.gz) and [C](C.jsonl.gz) observations include all economic failures. The 190 final cases had no failed transitions, restarts or omissions.

| Panel | Cases | World-days | Wall seconds | CPU seconds | Peak process bytes |
|---|---:|---:|---:|---:|---:|
| A | 20 | 14,400 | 441.133 | 384.156 | 302,292,992 |
| B | 20 | 14,400 | 569.008 | 543.938 | 318,963,712 |
| C | 150 | 108,000 | 2,239.399 | 4,266.609 | 324,902,912 |
| Total | 190 | 136,800 | 3,249.541 | 5,194.703 | |

Every one of 2,470 observations was verified including the D0 openings. The 1,330 window rows had zero monetary residual throughout. All 20 A opening and terminal save hashes matched the fresh pre-change control. Each matching start shared its canonical economic projection and generation hash. The traced and midpoint-reloaded C Full neutral 42 replay agreed with its panel counterpart at all 13 instrumented checkpoints on the observed path and at D720 on the unobserved reload path.

The [separate studies](studies.json) include three D30 pilot invocations with replay, a D720 replay, three focused suites and one passive campaign suite. The three focused suites together took 471.464 wall and 252.344 CPU seconds. The 12 [passive campaign starts](campaign.json) reached D720 without errors in 360.767 wall and 290.5 CPU seconds. These were Full seed 42, three charters, both Ascensions and both pricing rules. Passive starts test continuation. The active campaign is covered separately in [the main verification](../../TASK-3.5b-VERIFICATION.md). Additional seed 2 [B](resale-B.json) and [C](resale-C.json) traces through D540 took 49.691 and 52.293 wall seconds and reproduced all overlapping checkpoints. These timings overlap other work on the same machine.

An initial analysis run flagged the shipyard payroll difference described above. After separating the shipbuilder's payment, the corrected verifier checked all three completed panels afresh. A fresh reduction from the archived metrics [matched all 22 deterministic tables](regenerated.json) byte for byte. The corrupted-copy exercise and three Python comparison tests passed. No simulation input or observation was changed during this repair.
