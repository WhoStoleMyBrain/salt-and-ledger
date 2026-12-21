# Matched comparisons and entry evidence

The ten starts are the unit of comparison. The supplemental seed 48 is separate. All 11 passive controls with the observer on finished at the same save hash as the local uninstrumented executable. Initial saves match between stages for the same profile and seed. The pre-intervention D54 worlds match **within** a build. Changes to ordinary work and pricing forecasts change history before the fork. See [the methods](METHODS.md), [controls](cohorts.json), [case windows](windows.csv), [paired changes](pairs.csv), [replay checks](replays.json) and [branch identities](forks/identity.csv).

## Effects of repairs

Medians by seed are shown as Food coverage / employment in percent. Median Everyday was zero throughout. The last row is a separate late window.

| Days | Original local | Precision and forecast only | With live planner |
|---|---:|---:|---:|
| 1–60 | 99.99 / 88.59 | 99.99 / 88.62 | 99.99 / 88.63 |
| 61–180 | 71.71 / 48.26 | 73.16 / 48.24 | 73.47 / 47.80 |
| 181–360 | 48.86 / 24.44 | 49.43 / 24.90 | 49.30 / 24.83 |
| 361–540 | 40.81 / 21.22 | 40.43 / 20.90 | 40.51 / 20.90 |
| 541–720 | 38.07 / 20.07 | 37.50 / 20.32 | 37.84 / 19.51 |
| 661–720 | 38.07 / 19.56 | 37.50 / 18.84 | 37.84 / 18.90 |

Changes in group medians need care. For D661–720, the final minus original within-seed Food changes ran from −0.53814 to +0.09460 percentage points, with four positive and six negative. The median individual change rounded to zero. Employment improved in five and worsened in five. Across the ten worlds, all ten had zero NPC sales in that last window on both builds. Market cash closed at a median 12.458 coins across the entire region on the final build, down from 3,691.422 at D60.

| D1–720 across 97 towns and 50 NPC firms | Original | Correctness | Planner |
|---|---:|---:|---:|
| Town-days with zero Food | 28,088 | 27,870 | 28,099 |
| Only Food below welfare threshold | 307 | 0 | 183 |
| Only Everyday below threshold | 34,323 | 34,943 | 34,825 |
| Both below | 34,820 | 34,698 | 34,606 |
| Neither below | 390 | 199 | 226 |
| Discretionary gate opened | 390 | 199 | 225 |
| Zero Food for at least seven consecutive days at close | 51 | 51 | 51 |
| Any later positive purchase after a seven-day spell, bounded towns | 5–9 | 8–10 | 5 |
| NPC sale events | 766 | 761 | 766 |
| Idle docked hull-days of 49,680 total | 42,873 | 42,179 | 41,643 |
| Median paid labor converted into recipe work | 40.24% | 40.40% | 40.27% |
| Tools produced in crates | 0 | 0 | 2.7049 |
| NPC sites constructed | 0 | 0 | 0 |

On the planner build 225 of 69,840 town-days had both the true gate and an allocation, 218 had the observed additional Comfort or Luxury stock, and 225 involved extra spending in any category. Two of ten worlds bought Luxury. At seed 3, 74 town-days passed the diagnostic thresholds but only 73 opened the budget gate. There were 184 town-days with a paid basic Everyday purchase even though Food was short. Raw positive carry events numbered 27,873 for Food and 304 for Everyday. The observer checked the nominal per-resident due plus the previous basket's carry every day. It rejected any out-of-order discretionary payment.

## From goods to household purchases

Region-wide the optimistic ceiling for Everyday was 2,181,636 reference units on a nominal need of 114,219.4. Even the lowest ratio was over 13 times need. Actual production was only 1,120.4325 and paid use 1,075.2705. A high loose bound tells us nothing about the simultaneous availability of material, people, funding or distribution. The original totals were 2,192.9067 made and 2,147.7483 used, the correctness-only totals 934.6365 and 925.4745. The large change is concentrated in very few worlds. Five of ten never bought any Everyday on each build.

On the planner build Pottery reached households on D14, D17, D26, D30 or D80 depending on the seed. Olive Oil sold to households in one world on D43, also a Pottery world. No matched world bought Shoes, Soap or Clothing. The [seed 6 trace](pottery.json) is a real opening with rivals. No Clay opened in stock. Through D14, the region extracted 20.5434 Clay, market purchases and sales were both three crates, and town 007 processed 0.7897 Clay and 0.23 Logs. Its shop released 0.6133 Pottery and local households paid 7.0757 for 0.1958. No whole export was needed. Of the 28 selected Pottery site-days through then, 27 had an input constraint. A different hypothetical D1 is possible at a stocked Tailor. [Changing its mode alone without Cloth fails](forks/README.md).

Public employers paid 244,517.8533 coins. Of that, 101,534.2858 went to work stopped by inputs and 35,686.1584 to work stopped by space. Private employers paid 718.0788 including 446.5068 stopped by inputs. The observer recorded 2,063,483.60 unfunded public worker-days, 126,640.20 vacant public worker-days and 1,123.80 private vacancies. Private sites recorded 9,007 closed days. Public sites had 9,868 days of work below an output subunit. These last steps now retain their material-backed progress. The partial labor result and the [D54 release trial](forks/README.md) matter here. Shifting workers off a blocked line initially redirected their wages to other employers. The entire idle payroll number cannot be interpreted as cash available for imports.

## Construction and liquidity

[The legal four-way branch](forks/freight.csv) separates merchant capability from discovery. [Controlled autonomous firms](planner.md) demonstrate an ordinary repeating trade, a no-margin opt-out and an upstream procurement chain. No new site in the matched passive panel means zero additional sites with operating receipts or liquid recovery. Sales and factory activity at opening grants are not evidence of entry.

| Matched timber policy | Local | Deficit | Full line |
|---|---:|---:|---:|
| Reviews across ten companies | 450 | 450 | 450 |
| Starts with a complete funded search at least once | 0 | 10 | 10 |
| Actual targeted loads | 0 | 39 | 39 |
| Sale events at the intended destination | 0 | 34 | 34 |
| Worlds producing Tools | 1 | 9 | 9 |
| Total Tools produced | 2.7049 | 14.4256 | 14.4256 |
| Tools consumed | 0 | 0 | 0 |
| Constructed sites | 0 | 0 | 0 |
| Median D720 player cash | 1,800 | 1,863.2559 | 1,863.2559 |

All three used the same target per seed and the same 45 review dates. Both shipping arms earned positive closing cash differences versus holding on all ten starts. They had identical actual shipping outcomes despite a difference in planned quantities. On seed 42, D64's bill was missing three Planks. One policy sought three, the other four. Both loaded three on D77. The target now lacked four on D80. It took the three on D90, and the next review lacked two on D96. A plan for a fourth crate is not proof of actual access. [Per-review details](access-procurement.json) include this and the failed or partially financed chains. The [loading audit](access.md) distinguishes the two intended treatments from the same realized cargo.

On the final NPC build the three old investment strategies each failed all 450 construction reviews. Median D720 cash was 2,995.3955 for Specialist, 2,931.2254 for Integrated and 2,924.4250 for Value. These are trading results. The [entry records](entry.csv) separate the company-level operating, construction, inventory and liquidity numbers.

The upgraded policies also have independent, controlled post-entry tests. A market stocked with a complete bill, 1,800 coins and no owned input stock isolates behavior after entry. The Specialist paid 314.391 for construction and 4.5 wages and sold 1.23 Logs for 27.06 gross less 0.5412 fees. Integrated's first stage paid 479.391 and 4 in wages and sold 1.2 Grain for 13.2 less 0.264. Value paid 757.5209, 2 in wages and 33.64 for Silver. It sold 0.16 Jewelry for 47.5599 less 0.9511. These prove the first operating step with paid inputs and actual warehouse settlement. A complete inter-town production chain and lasting cash recovery are stronger tests. The fixtures are excluded from all panel counts.

## Actual player policy comparison

All 30 upgraded investment runs remained merchants. They made 32 kit-related dispatches and recorded 31 intended sale events, with one Value load stranded. Even after all that movement, all 1,350 investment reviews still lacked materials. In particular these results cannot rank four-site logging, integrated bread production and luxury manufacturing. The original policies also made zero investments.

| Policy on the same live NPC build | Median cash | Median Company Value | Funded reviews | Procurement dispatches | Median cash change vs own v1 | Better / worse vs v1 | Median cash change vs Merchant | Better / worse vs Merchant |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Merchant | 3,032.3960 | 3,532.3960 | — | — | — | — | — | — |
| Specialist v2 | 2,819.4131 | 3,319.4131 | 10 | 11 | −71.4417 | 5 / 5 | −37.2155 | 2 / 8 |
| Integrated v2 | 3,109.9958 | 3,609.9958 | 10 | 10 | +73.4059 | 6 / 4 | −24.7125 | 5 / 5 |
| Value v2 | 2,826.1641 | 3,365.8885 | 8 | 11 | −28.6876 | 4 / 6 | −79.6347 | 4 / 6 |

Medians are over ten starts per policy. The last columns use within-seed differences. An Integrated improvement over its own earlier routine does not establish a general advantage. Changes against v1 ranged from −458.7432 to +795.0934 coins for that policy. The v2 routine checked market depth and protected payroll, then followed public dependency opportunities or fell back to ordinary trade. `TargetLoads` also includes preferred fallback commodities, so the procurement columns use explicit dispatch records. Local kits in the controlled exposures above never enter these figures.
