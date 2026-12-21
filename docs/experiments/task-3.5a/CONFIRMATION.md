# Confirmation through day 720

**The economy failed to sustain ordinary paid trade.** The 150 cases completed on one build with zero missing cases and zero execution failures. All four policy labels, the two distinct profiles and the case order were checked against the declared roster. [Manifest](manifest.json), [archived metrics](metrics.jsonl.gz), [distributions](distributions.json), [case windows](windows.csv), [actor counts](counts.json), [household chains](chains.csv), [company outcomes](actors.csv) and [paired results](pairs.csv) preserve the denominators. [Reproduction steps and definitions](METHODS.md) describe the checks.

## 100 Full worlds with a passive player

Medians are per seed. The two cash columns show the closing sum across towns in each world in coins. Idle pay is the share of wages on shifts with no earned work. The final row overlaps the preceding row.

| Days | Food % | Everyday % | Hired % | Idle pay % | Market cash | Household cash | Worlds with NPC ship sales | Ship sales, total | Town-days with extra spending |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1–60 | 99.99 | 0 | 89.90 | 45.03 | 3,339.48 | 17,564.02 | 100 | 3,838 | 637 |
| 61–180 | 79.93 | 0 | 50.62 | 55.79 | 29.12 | 19,403.25 | 100 | 3,766 | 1,488 |
| 181–360 | 56.83 | 0 | 30.38 | 64.47 | 20.50 | 19,262.33 | 54 | 636 | 109 |
| 361–540 | 46.70 | 0 | 26.07 | 66.91 | 19.65 | 19,260.94 | 12 | 44 | 0 |
| 541–720 | 44.75 | 0 | 25.36 | 69.78 | 18.09 | 19,261.90 | 6 | 16 | 0 |
| 661–720 | 44.47 | 0 | 25.18 | 70.60 | 18.09 | 19,261.90 | 0 | 0 | 0 |

All 510 companies sold at least once. In the last 60 days the only seller by revenue was seed 10's merchant_company_006. Its warehouse sold 0.006 Dyes for 0.006 gross, increasing cash by 0.0059. There was no settled ship sale anywhere in that window. Of 40,920 hull-days then, 40,724 were idle in dock. Across the whole study, 406,385 of 491,040 hull-days were idle, 67,314 of those with cargo. Companies ended 287,364.8620 coins above their collective opening cash. That money belonged to firms. A firm with cash cannot make an unfunded buyer accept goods.

There were 228,388 town-days without Food purchases. Of 984 towns, 405 suffered at least one seven-day empty spell and 404 ended in one. Checkpoints establish at least one subsequent purchase in 40 to 53 towns after a spell. A short recovery need not last. Seed 48 alone still recorded Everyday use in the last 60 days. None of the 100 worlds recorded a discretionary purchase after D360.

### Supply and the purchasing gate

Across 708,480 town-days, Food alone missed the welfare threshold on 3,487, Everyday alone on 403,475, both missed on 299,276, and both passed on 2,242. The purchasing gate opened on 2,234 days. All 2,234 had an allocation and an extra purchase, and 1,772 also had observed Comfort or Luxury stock. Basic Everyday was bought on 3,510 days when Food was short. Of 100 worlds, 54 never bought Everyday, 55 never opened the gate, and 88 never bought Luxury. D1–60 alone had 72 worlds with no Everyday purchase.

The nominal Everyday requirement was 1,125,255.6 reference units. The deliberately loose ceiling was 20,828,052. No seed fell below nominal need under these optimistic assumptions. Real output was 16,050.423 and household use 15,861.8889. Output itself barely reached 1.43% of nominal need. Goods trapped downstream cannot explain a gap of that size.

| Product | Worlds making any | Worlds buying any at retail | First natural paid use |
|---|---:|---:|---|
| Pottery | 37 | 37 | D9, seed 7 |
| Soap | 13 | 13 | D22, seed 72 |
| Olive Oil | 1 | 1 | D43, seed −42 |
| Clothing | 0 | 0 | None |
| Shoes | 0 | 0 | None |

Counts overlap. The [D9 replay](first-pottery.json) begins with no regional Clay. Four whole crates were traded. On D9 town 005 used 0.824 Clay and 0.24 Logs and made 0.64 Pottery. Households immediately bought 0.1666 for 5.9976 coins. This is the earliest paid Everyday in the 100. In the ten matched worlds, the earliest was [D14 on seed 6](pottery.json). The [stocked Tailor](forks/README.md) instead tests a possible D1 retail transaction using artificial starting stock and an isolated public mode override. It demonstrates physical feasibility, with neither a naturally supplied Cloth chain nor authority to switch public production in the live game.

Public employers paid 2,680,657.6293 coins. Zero-work shifts took 1,533,252.2542 of that, split into 1,155,315.5969 with an input limit and 377,936.6573 with an output or storage limit. Private employers paid 11,607.7355 including 3,509.8483 on zero-work days. Wages on days with any earned work include partial output. The median fraction of labor actually used in production fell from 53.61% initially to 29.38% in the final window. The [release intervention](forks/README.md) identifies what changed at one employer. The aggregate statistics show association and do not estimate the effect of a wider shutdown policy.

Twelve worlds produced Tools, 30.6551 crates in total. None of those Tools entered construction, mandatory processing or optional boosts. There were 142 firms with private facilities at opening. Zero of 510 firms added a site. Consequently none reached paid work, an external receipt or cash recovery on a **newly constructed** site. The [operating demonstrations](planner.md) and [matched entry trials](MATCHED.md) answer different questions.

## Historical and layout comparisons

[The old 100 versus this run](historical.csv) have 100 identical opening hashes but no identical descriptive generation hashes. The earlier [3.5 verification](../../TASK-3.5-VERIFICATION.md) records obsolete content and valuation labels in the old descriptive signature. Validation, board and runner work also intervened. Therefore these comparisons describe the two builds. Use [the fresh local controls](MATCHED.md) to isolate the two repair stages.

Historical D661–720 Food coverage was 44.0050% versus 44.4674% now. The median individual change was practically zero. Fifty seeds rose, 47 fell and three tied to reported precision. Changes ran from −7.10031 to +9.73116 percentage points. Employment moved from 25.3670% to 25.1800% with 49 increases, 50 decreases and one tie. No-Everyday worlds fell from 58 to 54. The count with Tools was unchanged at 12. All 100 late Everyday ratios were unchanged.

The ten neutral Core worlds are a separate layout. D661–720 median Food coverage was 35.92%, Everyday 0%, employment 19.83% and zero-work payroll 71.88%. Four of ten worlds never bought Everyday. None produced Tools or built a new private site. Compare the four active Full policies on the same starts in [the matched results](MATCHED.md). No policy trial or campaign start contributes to the 100 passive Full cases.

## Campaign access and cost

[All 12 campaign starts](campaign.json) combined the three charters, both difficulty settings and both pricing modes on seed 42. The first offered card in each drafted round was selected. All advanced to D720, failed as expected for a passive player and round-tripped. The existing active Grand Commission witness and focused objective tests also passed. This establishes playable starts, evaluation and particular legal paths. No representative win rate or sustained campaign accessibility follows from those tests.

The confirmation ran for 2,057.66 seconds elapsed and 2,496.39 CPU seconds on five workers. Peak process working set was 341,135,360 bytes. The SDK was 10.0.402. Concurrent tests and Editor imports affect timings. [Cohorts](cohorts.json) record the other runs individually. The 243 measured cases are 150 confirmation plus 33 passive phase observations, 30 access controls and 30 legacy comparisons. The 11 uninstrumented comparisons, forks, fixture trials, replays and campaign starts are separate. No economic failure was deleted or resampled.
