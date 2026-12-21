# Commit checklist

The starting point is local `main` at `bb646341140f2e73d4dccaa2cd783abf8e7b8f1b` plus the uncommitted milestone. [Initial source identity](before.json) includes the already modified and untracked code. The direct handoff request asks for local commits, superseding the earlier instruction in the implementation file to leave the work uncommitted. No remote or publication step is part of the task.

## Review by area

- Simulation, catalog and CLI. Include `src/SaltAndLedger.Simulation`, canonical content and schema, generation configuration and examples, `samples/SaltAndLedger.Demo`, simulation tests and the numerical appendix fixture. Test projects link the same helpers used by the Demo. The working game has no dependency on the comparison archives.
- Unity and help. Include changes beneath `unity/Assets/SaltAndLedger`, host checks, player help and generated reference and encyclopedia outputs. Keep existing asset identities. Use `tools/prepare_unity.py` to recreate the ignored assembly and resources. Keep probes outside the game project.
- Verification. Include the validation and generation tools, Python tests, opt-in experiment tools, CI checks and the compact evidence under `docs/experiments/task-3.5*`. The archive attribute preserves checksummed bytes under different Git line-ending configurations. Keep original reports and historical compressed observations for the comparison and reducer tests. The standalone 3.5a access probe belongs with those tools.
- Current guidance. Include README, repository instructions, architecture, mechanics, saves, roadmap, campaign and player guides, the milestone assessment, [verification steps](ACCEPTANCE.md) and [manual exercises](PLAYTEST.md).

## Exclusions

Leave the pre-existing untracked `README-PACKAGE.md`, `unity/Assets/_Recovery.meta`, `unity/Assets/_Recovery/0.unity`, `unity/Assets/_Recovery/0.unity.meta` and modified `unity/ProjectSettings/Packages/com.unity.learn.iet-framework/Settings.json` in place. They describe an old package or contain local recovery and learning state. No private save, recovery scene, task attachment, work folder, build output, editor cache, staging DLL, capture dump or raw player log belongs in these commits.

Normal verification requires the versioned projects, pinned packages, .NET 10, Python with the repository requirements, and a licensed matching Windows Editor for Unity checks. Recorded binary identities describe the specific Windows builds. A different checkout, line ending conversion or SDK can change compiler hashes. Compare fresh economic states and observations across builds. Resume only on the exact build and settings from the original directory.

## Review order and local commit subjects

| Subject | Focus |
| --- | --- |
| `feat(economy): settle daily production, finite demand and versioned household income` | Simulation, canonical rules, Demo and tests sharing the economic code |
| `feat(unity): show executable trades and household accounts across the map and harbor` | Interactive host, Unity tests, player help and generated reference |
| `test(economy): preserve milestone experiments and verify the C0 fallback` | Historical controls, paired studies, diagnostics, opt-in reproducibility and CI |
| `docs: record Model C verification and the manual playtest handoff` | Current contracts, actual checks, decision and playtest guidance |

The first three groups are af9592d, 709a468 and c632e12. The documentation commit contains this checklist. Use `git log --oneline bb646341..HEAD` for the local sequence.

These commits separate the substantial reference and research outputs from runtime review. A complete review needs all four, including the earlier uncommitted milestone work. The separate Windows players are local build products.

## Historical whitespace

Git reports one pre-existing final blank line in [the 3.5a Unity record](../task-3.5a/unity.md), line 50. Its SHA-256 `3c27db0c44fdc122fc078aca16664c8b7ae2c63470462f537bce5e3e963100f3` matches the original capture. The archived bytes are retained. The other paths pass the whitespace check. All 240 experiment files staged in the study commit matched the working files byte for byte.
