# Reproducing the household income comparison

[Declaration](PANEL.md) and [source lock](freeze.json) precede treatment. The lock records 146 exact digests of tracked and untracked source and data files, including old and experimental Demo paths. The executable input consists of the two measured DLLs and canonical content. Help or source edits in the working tree after the lock do not replace either assembly. Per-arm manifest entries retain any changed checkout hashes seen at launch. Source identities are SHA-256. The original income panel used simulation `F4709670BD3808A48161FEEDE316A72E86BE8A7E521BD766C3CB118EEC4E8F43` and Demo `3B9A61E95F81B4BECC45DB37948A5F476FA7A871D737793118C0C7955A89A56F`.

## Cases and controls

The [control comparison](parity.json) covers eleven fresh C0 starts, including 7 and 42. Every opening and closing portable save hash matched the [3.5b archive](../task-3.5b/panel.json). The generation signatures, comparable state hashes and original metrics at all 13 checkpoints matched as well. The comparison strips the new host observations only. The ten matched C0 cases are the actual study controls. Seed 7 is a separate parity witness. No broader historical sweep ran.

An income override is meaningful only on a new C run. The old panel and focus studies keep their zero-rate behavior. A and B have no household income. The headless `income` and `confirm` suites require an explicit setting and enforce Full, Merchant, Sandbox, neutral, 720 days, StockOnly, Ascension 0, ten-day horizon and the fixed ordered seeds. The neutral host policy is `original-1` regardless of the switch that enables research policies in other suites.

[Case identities](income-identity.csv) include SHA-256 of the full generation signature, original row, portable opening and closing saves, all economic observations and the comparable states. The comparable save strips schema and identity fingerprints, settlement and income selectors and cumulative per-port settlement counters. All such counters are initially zero. Every other mutable opening field must match within each seed, including household cash and population, player and firm money, assets, capabilities, opportunities, schedule, routes and random streams. Full saves retain the income selector. The reducer rejects a changed ordered roster, different comparison contract, incomplete observation, failed case or mismatched opening.

### Exact execution

Run from the repository root in PowerShell with the locked SDK and Python environment. The commands below use the original ignored output location. Preserve it and choose a fresh root for an independent reproduction. A build from later source gets a separate binary identity. Never append its results to the study. Prefer the compact regeneration commands below for review.

```powershell
dotnet restore SaltAndLedger.sln --locked-mode
dotnet build SaltAndLedger.sln -c Release --no-restore -m:2 -nodeReuse:false
$p="work/35c/panel"
New-Item -ItemType Directory -Force "$p" | Out-Null
Copy-Item -Recurse samples/SaltAndLedger.Demo/bin/Release/net10.0 "$p/locked"
$demo="$p/locked/SaltAndLedger.Demo.dll"
dotnet $demo data/content.json --economy-35 --suite baseline --seed 7 --income C0 --days 720 --workers 1 --out "$p/parity7"
dotnet $demo data/content.json --economy-35 --suite income --income C0 --workers 4 --out "$p/income/C0"
.venv/Scripts/python -X utf8 -c "from tools.economy35c_reduce import *;parity(Path('work/35c/panel'),OUT)"
foreach ($arm in "C1","C2","C3","C4") {
    dotnet $demo data/content.json --economy-35 --suite income --income $arm --workers 4 --out "$p/income/$arm"
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
.venv/Scripts/python -X utf8 tools/economy35c_reduce.py --source "$p" --suite income
```

The two C0 launches ran concurrently after the focused checks. No treatment started until parity and the additional save checks passed. Each arm ran with four workers in one shard. The manifest contains the exact flags, measured elapsed and CPU seconds, and peak working set. Writes use temporary files and replacement. If interrupted, retain any failure evidence and repeat the same command with `--resume`. A successful complete row can be skipped. An incomplete row starts again at D0. The ordered roster, binaries, revision, effective settings, rate, policy, content, horizon, checkpoints, replay flag and duration must match. A concrete resume command for an interrupted C2 is

```powershell
dotnet $demo data/content.json --economy-35 --suite income --income C2 --workers 4 --out "$p/income/C2" --resume
```

## Reading the tables

[Windows](income-windows.csv) contain one row per world per interval. D661–720 is a subset of D541–720. D1–720 is an extra whole-run view. [Summaries](income-summary.csv) weight worlds equally. [Paired changes](income-pairs.csv) subtract each world's own C0. [Screen](income-screen.json) applies the declared thresholds using rational arithmetic before printing decimals. Medians use the middle pair's mean for even counts. The 10th and 90th percentiles linearly interpolate at 0.1 and 0.9 of the index range. Undefined denominators produce blank cells and are excluded from distributions. An unexposed decision criterion cannot pass. Technical vetoes require the separate verification review.

- Quantities and money use 10,000 subunits per visible unit. Work uses 1,000,000 ticks per worker-day. Coverage and other shares are percentages. Within one world sum the minimum of each actual basic satisfaction and that day's floor, then divide by summed floors including carry. Count `Both` on populated town-days only when both representable floors clear. Fractional remainders can count as covered while lowering the numeric ratio slightly. Purchase gaps assign available but unaffordable satisfaction to cash and the rest to stock. `NoPurchases` counts zero total retail spending. `Recoveries` counts first positive spends after runs of at least seven empty days. `no_purchase_week` and `longest` are historical through window close, `ongoing_week` is current.
- `basic_reference` is 0.20 per resident-day. `income_pct` compares wages plus local income with that reference. `basic_price` is basic spending per covered reference unit as a percent of reference price, including the observed product mix. Total `Retail` includes extras. The availability diagnostic replays just basic shopping without a wallet limit using prior residuals, original quotes and stock before consumption. `Available` counts days both representable floors can be sourced. Among these days, `actual_pct` compares opening cash plus transfers, income and pay with the quoted cost. `earned_pct` uses that day's wages and income alone. These are quote comparisons. Actual `Both` retains spending order, residual and indivisibility effects. Quoted-cost aggregates are conditional on availability.
- `hired` is actual paid employment, `productive` weights base recipe work by crew size, and `vacancies` are funded worker-ticks left unfilled. `wage_rate` is coins per paid industrial worker-day. The rolling wealth diagnostics compare actual earnings with wages alone on exactly the same observations, holding the trajectory of stocks, purchases and savings fixed. `Tiers0` to `Tiers5` count floor-index bins. `OldTiers` uses wages alone. Eligibility requires wealth strictly above one or two for Comfort or Luxury, then both basics, a budget and stock for actual purchases.
- `SuppliedLowJobs` counts town-days meeting the 95% Food and 85% Everyday welfare criteria while missing 90% industrial employment. `JobOnlyReview` requires all seven days of a scheduled review to meet both coverage criteria and at least one to miss employment. The outflow and loss fields report actual subsequent change on those reviews. This does not estimate migration under a different rule.
- [Category flows](income-categories.csv) give reference values, with matching `_qty` columns for physical quantities. `None` groups goods without household use. `made` includes public and private output. `used` includes household, municipal, input, optional and construction use. `loaded` and `delivered` track actual ship purchases and ship sales, excluding internal transfers. `paid`, `gross` and `purchases` are uncapped actual household expenditure and all company sale and purchase payments. [Bottlenecks](income-bottlenecks.csv) give the first observed zero-work site per recipe and the number of zero-work site-days including disabled sites. `WholeTools` counts populated town-days with a whole crate in market stock at close.
- [Investments](income-investments.json) track actual new NPC sites. `FirstShipSale` is the first later ship sale of a compatible output by that owner elsewhere. Other sources can supply a sale of the same good. `FirstCashRecovery` is recovery of the owner's pre-build cash, which may come from other businesses. Company Value includes stock and assets. [Late firm results](income-late.csv) separate cash, value, all operations and ship FIFO margin. Circuits count a loaded departure followed by return to the origin. A profitable return has positive realized sale receipts less fees and FIFO basis during that circuit. Circuit recognition is by return date. The extra ship-day counters include the arrival day at sea. `Stopped` counts docked ship-days. `stopped_firms` counts firms without a ship sale in that window. [Order outcomes](income-orders.csv) include blocked itinerary quantities, which can count the same held cargo on several attempts.
- [Repeat-sale checks](income-traffic.csv) retain flagged whole-run and late goods. A repeat is a further ship sale at the same port for the same good without intervening recorded local consumption, production input or construction use. A purchase can move it to another market. `min_resold` is the positive part of total company sales minus opening regional stock and new production. It is a lower bound. Payments while regional use is zero deserve review. A repeat alone cannot establish that the same units earned an infinite profit.
- All successful cases round-trip their terminal portable saves. The runner compares each household bridge, all-account money and physical stock daily. The reducer independently compares each checkpoint with resident-days times the rate, matched migration, household savings, settlement sources and sinks, industry payroll, shipbuilding labour, fees, company FIFO and asset value, and each good's opening, additions, uses and closing stock. A failed daily check records the first observed day, revision and a bounded recent trace. Use `--suite baseline --seed N --income Cn --days D --trace K --replay` with K up to six days before the last observation to capture a bounded reproduction.

### Logistics and confirmation

After the [bounded logistics checks](LOGISTICS.md) on the selected arm, run only that arm and C0 on the reserved starts. Both confirmation processes used the original locked binaries. The later CLI dispatch change permits the lanes witness to exercise three normal starts without an explicit rate. Any source differences printed at confirmation launch are checkout metadata. The frozen DLLs had already been copied.

```powershell
foreach ($arm in "C0","C3") {
    dotnet $demo data/content.json --economy-35 --suite confirm --income $arm --workers 4 --out "$p/confirm/$arm"
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
.venv/Scripts/python -X utf8 tools/economy35c_reduce.py --source "$p" --suite confirm
```

The `--source` import requires complete cases from the frozen build. For offline regeneration, use the retained compact observations and their manifests. These commands produce a separate copy of every comparative summary without simulating any world.

```powershell
.venv/Scripts/python -X utf8 tools/economy35c_reduce.py --suite income --out "$p/regenerated"
.venv/Scripts/python -X utf8 tools/economy35c_reduce.py --suite confirm --out "$p/regenerated"
```

## Final-path verification

[First host evidence](verification.json) and [final preflight evidence](checked.json) record the actual binary hashes, invocation flags, replay digests, twelve campaign identities, rejected overrides, resume attempts and regenerated file hashes. The first post-study Release host used Demo `6768EC7A962642B512363914E131D99D0DCB7240FE49EB324583A02227493068`. The later host used `088CE89BF1D71D3A086C1FCF5146B07C4018356B91BE77802E291468840B7F95`. Both use the unchanged study simulation. Use separate fresh directories. None of the campaign or smoke commands overrides the rate.

```powershell
$f="$p/final"
New-Item -ItemType Directory -Force "$f" | Out-Null
Copy-Item -Recurse samples/SaltAndLedger.Demo/bin/Release/net10.0 "$f/bin"
$live="$f/bin/SaltAndLedger.Demo.dll"
dotnet $live data/content.json --economy-35 --suite campaign --out "$f/campaign"
dotnet $live data/content.json --economy-35 --suite baseline --seed 42 --days 720 --workers 1 --replay --out "$f/default"
dotnet $live data/content.json --economy-35 --suite baseline --seed 42 --days 720 --workers 1 --income C0 --out "$f/explicit"
dotnet $live data/content.json --economy-35 --suite baseline --seed 42 --days 720 --workers 1 --income C3 --replay --out "$f/development"
foreach ($profile in "full","core") {
    dotnet $live data/content.json --economy-35 --suite baseline --profile $profile --seed 42 --days 10 --workers 1 --replay --out "$f/$profile"
}
Copy-Item -Recurse "$f/full" "$f/resume"
dotnet $live data/content.json --economy-35 --suite baseline --profile full --seed 42 --days 10 --workers 1 --replay --resume --out "$f/resume"
```

The default C0 and isolated C3 D720 replays disable diagnostic observation in the duplicate world, reverse insertion order, reload at D360 and compare the final portable save hash. The same test applies to the two smoke runs with D5 reloads. The passive Grand Commission matrix on seed 42 takes `second_command`, `artisan_guild`, `royal_exporter` and `royal_institution`, the first offer each round. The twelve cases cross Merchant, Industrial and Independent charters with Ascension 0 and 1 and StockOnly and Coverage pricing. It checks continuation at D28 and D719, failure at D720, rejection of further advancement with unchanged snapshot and exact terminal save restoration.

A [damaged copy](resume-before.json) of the locked C0 arm had `PolicyVersion` changed to `obsolete-test` in the completed seed 42 case only. The original host accepted that copy and skipped the row. The importer already checked this field, and all measured arms were fresh with no resume. We tightened the host to check the literal policy version, compare the contract itself and reject a nonempty directory lacking the manifest. These guards run during resume only. Final verification repeats the damage on a separate copy of the Full smoke row. Two further copies change only `contract.days` from 10 to 11 while keeping the key, or retain the completed case but omit the manifest. The first post-study host rejected all three. The invalid case raised an unhandled worker exception after the correct rejection. On the final host the entire resumed shard undergoes serial validation before any worker starts. Malformed JSON also returns a normal command error. The original Full smoke row must survive a valid resume and every rejection unchanged.

### Final resume preflight

```powershell
dotnet build samples/SaltAndLedger.Demo -c Release --no-restore -m:1 -nodeReuse:false -p:BaseOutputPath=bin/Verified/
$x="$p/checked"
New-Item -ItemType Directory -Force "$x" | Out-Null
Copy-Item -Recurse samples/SaltAndLedger.Demo/bin/Verified/Release/net10.0 "$x/bin"
$verified="$x/bin/SaltAndLedger.Demo.dll"
foreach ($profile in "full","core") {
    dotnet $verified data/content.json --economy-35 --suite baseline --profile $profile --seed 42 --days 10 --workers 1 --replay --out "$x/$profile"
}
.venv/Scripts/python -X utf8 tools/economy35c_resume.py $verified "$x/negative" --previous $demo
dotnet $verified data/content.json --economy-35 --suite baseline --seed 42 --days 720 --workers 1 --replay --out "$x/default"
dotnet $verified data/content.json --economy-35 --suite baseline --seed 42 --days 720 --workers 1 --income C0 --out "$x/explicit"
```

The opt-in resume script creates its own Full smoke case. The recorded verification called the same helper with the already completed Full smoke case. It uses fresh copies and checks every output hash on a failed launch. The optional previous DLL exercises binary rejection. To repeat the two-row failure test manually, create an isolated D1 batch with `--seeds 42,7 --days 1 --workers 2`, then set the first case's `Final` to null and the second case's `PolicyVersion` to `obsolete-test`. Repeat the batch command with `--resume`. Every file must retain its prior hash including the incomplete first case. To test malformed input, replace only one copied Full smoke case or its manifest with an unfinished JSON object. The process must return exit 1 with the affected path. [Final evidence](checked.json) lists the full command arrays and diagnostics. Replays use identical settings to the previous verification. The earlier C3 development replay and campaign ran without the resume path and remain attributed to their original binary.
