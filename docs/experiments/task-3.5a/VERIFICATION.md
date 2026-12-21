# Verification log

The [test record](verification.json) retains case counts, test classes, timing, failure details and file digests. Large TRX files and console logs stay under `work/35a`. The [methods](METHODS.md) describe cohorts and the independently rebuilt controls. The original source audit is in [sources.json](sources.json).

## Defect isolation

| Transition | Evidence |
|---|---|
| Unchanged local simulation | The 11 observed passive opening/closing pairs matched unobserved. The seed 42 D54 trace and reversed-order replay closed at `B44719DB0DA296E3CF534CC0391E9240A165B19EA99AE47469AE85887D57488D`. The baseline archive rebuilt the original host, observed host and precision-only stage in three isolated paths and reproduced the three D720 saves. |
| Correctness only | [The work and forecast checks](precision.md) cover representability, paid optional work, custody, blocked co-products, shared demand, payroll, mode and save continuation. Accounting includes unreleased FIFO basis. |
| First planner build | 1,031/1,032 passed. The broad generation check and the integration test at seed 2,147,483,647 both attempted to price stock already taken by a dependency. The foundry regressions reproduced this for both procurement settings. |
| Corrected simulation | 1,041/1,041 passed. The complete [planner evidence](planner.md) includes actual company commands, opt-out, interference, save/reload and forecast cost. The subsequent host correction moved supplier expiry after review without rejecting a newly selected remote port. Both D0 regressions failed on the bad version. |
| Final research host | The final assembly passed 1,043/1,043 with no skips in 37 min 26 s. The 61 overlapping focused tests included updated remote dispatch, post-entry exposure, freight branches, precision, commission progress and saves. The release host hash matches the confirmation build. |
| Input and command failures | [Fresh CLI check](resume.json) preserved a complete case exactly on resume, rejected different seed or research flags, duplicate cases and an invalid legacy combination. One injected subunit at D55 failed the independent bridge at D55. Offline tests rejected broken accounts, stock, wages and basis at the first corrupted checkpoint, D30. |

No panel result was rejected because of poverty, missing trade, an idle fleet or a failed business. Guards cover per-step total cash against opening plus issuance, firm basis and legal consumption, cash bridges for the selected forks, checkpoint balances, custody and conservation by good. The archive checks all owners at each retained checkpoint, including the 13 observations per confirmation case. Households, public cash, treasuries, escrow, external authorities, companies and goods in pools or ships are recorded separately. A ship's projected cash is excluded. The [circulation report](economic-circulation.json.gz) also exercises transfers, fees, treasury and boundary conditions separately.

## Workflow

Run at repository root in a Windows PowerShell session with the pinned SDK and the project Python environment. The full tests can use an isolated output directory by giving build and test the same `-p:BaseOutputPath=bin/complete35a/`. This avoids Windows locks when other assemblies are in use. Releases of the data and the generated reference were already current. Generated help and content remained identical to their original versions.

```powershell
dotnet restore SaltAndLedger.sln --locked-mode
dotnet build SaltAndLedger.sln -c Release --no-restore
dotnet test SaltAndLedger.sln -c Release --no-build
foreach ($check in 'world-generation','adaptive-logistics','npc-companies','grand-commission','expanding-economy','economic-circulation') {
    dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json "--$check" --check
}
dotnet run --project tests/SaltAndLedger.UnityHost.Checks -c Release --no-build
foreach ($profile in 'core','full') {
    dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --economy-35 --profile $profile --seed 42 --days 10 --replay --out "work/reproduce35a/ci-$profile"
}
.venv/Scripts/python -m pip install -r requirements.txt --no-index --disable-pip-version-check
.venv/Scripts/python tools/validate_data.py
.venv/Scripts/python tools/generate_docs.py --check
.venv/Scripts/python -m unittest discover -s tests/python -v
.venv/Scripts/python -m mkdocs build --strict
.venv/Scripts/python tools/prepare_unity.py
.venv/Scripts/python tools/prepare_unity.py --check
git diff --check
```

Locked restore used the installed NuGet cache with sandbox approval. Release build passed with zero warnings and zero errors. An earlier concurrent copy ran into an in-use UnityHost DLL. A fresh build succeeded when the previous portable run finished. All six Demo checks passed. Three suites compare generated reports to their stored versions. They were run once without `--check` to record the new [company](adaptive-companies-results.json), [expansion](expanding-economy.json.gz) and [circulation](economic-circulation.json.gz) files in this directory before checking. Their prior 3.5 counterparts were left untouched. The portable check was repeated after the final map adjustment. It parsed 67 Unity C# files and exercised actual host classes in 8-, 10- and 12-town scenarios. Short Core and Full replays passed.

The project environment already had all pinned Python requirements. Data validation, 156 generated reference files, 75 Python tests, 14 independent fork artifacts, strict MkDocs, staging and staging freshness passed. [Unity coverage](unity.md) reports licensed Editor, player and interaction checks separately. A successful portable test is only one part of integration verification.

The final 150-case run produced 1,950 checkpoints. All 243 measured cases across the stages yielded 1,701 requested windows. The archive-only reducers regenerated the same 38-file comparison set byte for byte. The CLI resume guard also reused a complete run without rewriting its case file.
