# Milestone acceptance

The pre-change [source and binary record](before.json) describes the local tree on top of `bb646341140f2e73d4dccaa2cd783abf8e7b8f1b`. The uncommitted changes already included 3.5 through 3.5b. An ignored byte-for-byte copy, status, both index comparisons, a source hash inventory and a runnable Release baseline were retained before work. The original C0 save hashes matched the fresh controls for 42 and 7, with all earlier measurements unchanged at all 13 checkpoints of all 11 controls. See [parity](parity.json) and [the measurement lock](freeze.json).

## Exact headless commands

The local Windows installation used .NET 10.0.402. Commands are relative to the project root. `.venv/Scripts/python` is the project interpreter with `requirements.txt` installed. Output directories below should be fresh. CI runs short profile witnesses. The optional [panel and confirmation](METHODS.md) and [logistics forks](LOGISTICS.md) stay out of CI.

```powershell
dotnet restore SaltAndLedger.sln --locked-mode
dotnet build SaltAndLedger.sln -c Release --no-restore -m:2 -nodeReuse:false
dotnet test tests/SaltAndLedger.Simulation.Tests -c Release --no-build --filter "FullyQualifiedName~Income35cTests|FullyQualifiedName~Demand35bTests|FullyQualifiedName~ModelCSettlementTests"
dotnet test SaltAndLedger.sln -c Release --no-build --logger "trx;LogFileName=final.trx" --results-directory work/35c/results
dotnet run --project tests/SaltAndLedger.UnityHost.Checks -c Release --no-build
$demo="samples/SaltAndLedger.Demo/bin/Release/net10.0/SaltAndLedger.Demo.dll"
foreach ($name in 'grand-commission','npc-companies','adaptive-logistics','world-generation','expanding-economy','economic-circulation') {
    dotnet $demo data/content.json "--$name" --check
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
.venv/Scripts/python -X utf8 tools/validate_data.py
.venv/Scripts/python -X utf8 tools/generate_docs.py --check
.venv/Scripts/python -X utf8 -m unittest discover -s tests/python -v
.venv/Scripts/python -X utf8 -m mkdocs build --strict
.venv/Scripts/python -X utf8 tools/prepare_unity.py
.venv/Scripts/python -X utf8 tools/prepare_unity.py --check
```

[Unity procedures and limits](unity.md) cover the licensed Editor, Windows Mono and the isolated observer. The launchable player and local logs remain outside source control. The probe in this evidence directory is for a separate verification copy only.

## Accounting and negative checks

[Household matches](HOUSEHOLDS.md) give the independently calculated wages, spending and residuals. The focused set includes five opening rates, 28-day rollover, empty shelves, repeated preview and no-op, hiring and joint production, migration, growth, fiscal review, save tampering and rollback. Old A continues with schema 12, B and C with 13. Missing income fields on an old C save resolve to zero.

During a negative test, a copied completed case with an altered policy label could pass the old resume shortcut if the contract key was retained. The final host validates that label against the actual policy and checks both the manifest contract and ordered cases. A nonempty directory with a missing manifest also fails. This concerns reuse of damaged output. The measured cases came from fresh directories, had matching policy identities in their independent reducer checks and stayed on the same pair of locked binaries.

## Build identities and coverage

[Local acceptance record](checks.json) includes the final assembly hashes, independent source check, test counts, Demo timings, build paths relative to the project and raw hashes of the three player traces. The game used the same simulation throughout. Its SHA-256 begins `F4709670` in the measurement runner, the solution build, the staged project and both launchable players.

| Release Demo SHA-256 prefix | Work performed |
| --- | --- |
| `3B9A61E9` | [Frozen controls, selection, forks and confirmation](freeze.json). Kept separately for study resume. |
| `6768EC7A` | [First acceptance](verification.json). Added ordinary lane visits without an override and resume rejection checks. Includes the passive matrix and C3 replay. |
| `088CE89B` | [Final runner](checked.json). Moved all existing-row checks ahead of parallel launch and wrapped malformed resume JSON in an actionable error. Both normal and isolated output directories produced this hash. |

The final runner completed the six Demo checks. The repeat used `samples/SaltAndLedger.Demo/bin/Verified/Release/net10.0` to avoid contending with the first checks. A subsequent standard Release build produced the identical assembly. The checks include older A controls. Their coverage is separate from the Model C panel. The portable host compiled the session classes, parsed 67 Unity C# files and exercised transactions, itineraries, continuation and retry on 8-, 10- and 12-town starts.

Full and Core D10 replays used the normal C0 default. Default Full 42, its explicit C0 counterpart and the archived neutral 3.5b control ended at `E01D42DEE440DB5FB9EC900934DE5D862ACC3B88F853C355C1F36CC8F29C7CA9`. The C3 development replay ended at `7A113F5E0CBBD7FFC18B1EE8ADEEEB1E27EA47827F69F67CDC0D9BCE828C6522`. Diagnostics-off replay and D360 continuation agreed. The final CLI accepted one valid resume and rejected all 17 malformed or mismatched launches with exit 1 and unchanged files. The two-row test preserved the earlier incomplete row when a later row had an obsolete policy. All 22 derived study tables regenerated byte for byte. [Exact replay and negative cases](METHODS.md) retain the separate paths and settings.

Grand Commission's passive matrix reached D720 in all 12 cases. All failed passively, remained frozen and continued exactly across reloads. The seed 42 controlled active witness met all four objectives on D60 using paid fixture materials and scored 2,177. The idle control met zero at D720. This proves an executable controlled win. The [ordinary starts](PLAYTEST.md) establish specific trading and production actions without a fully stocked fixture. They make no claim of an ordinary campaign win.

## Source and archive checks

A separate directory was created from the tracked file list plus proposed additions. Only the original committed Learn settings were used. No existing build output, user recovery scene, generated Unity directory, previous study working directories or other ignored assets were included. Source files followed repository line endings. Nine commands passed in the isolated copy. They covered locked restore, solution build, data validation, generated reference freshness, Unity staging from scratch, staging freshness, archived lane consistency and Core and Full D10 replays. Both closing hashes agreed with the final host. The interpreter, SDK and package cache are local build dependencies. They contribute no gameplay data.

The review compared the full working tree against the original base and the pre-task copy. All 193 prior evidence files, reports and frozen data inputs in the preservation check remained byte-identical. The player help and derived reference documents changed intentionally. No package upgrade, player-facing income selector, planner preference, new hull or replenishing stock was introduced. The CI job now includes the portable host and world-generation check. Its time budget accommodates the measured suite and bounded reports. Long research panels remain opt-in. The local commands cover the relevant build gates. Hosted CI was not dispatched.
