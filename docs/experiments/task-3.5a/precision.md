# Task 3.5a production and forecast checks

## Defects and scope

The previous production plan discarded valid work whenever the next output was below one stock subunit. A Weavery supplied one raw subunit of Hemp can complete exactly 80 millionths of a day. That consumes one Hemp subunit and earns 0.64 Cloth subunits. The prior early return left both totals at zero. With the correction a second such delivery raises cumulative output to 1.28 subunits, of which one is stock. No physical inventory is released on the first day.

The old optional quantity also floored each day's dose separately. Splitting 10,000 work ticks into single ticks could therefore turn every optional dose into zero even under On. A bounded numerator per mode carries only the fractional remainder of a supplied opportunity. Missing whole doses are never accrued. Disabling work, selecting a different mode or having no input leaves the original prefix intact. A full store, including a full Hides destination, earns no blocked production.

The updated outcome `FractionalWork` earns no completed batch or objective credit. Actual consumed materials leave the stockpile and FIFO immediately. The next output lot of the same recipe receives the unreleased cost once. The existing company held-cost total includes this cost, and its `PendingProductionCost` detail is a projection. Wages remain expenses. No new store, sale, or value at reference is created.

## Save and accounting

Schema 12 retains its existing fields. Two bounded fields on each recipe's work prefix, `PendingBasis` and `OptionalRemainder`, default to zero and are omitted at zero. Old saves have neither field, so the existing checksum and opening identity are preserved. Restore derives each company's unreleased basis from its actual facilities and validates the complete cost identity. The test removes the paid Hemp cost, recomputes the checksum and confirms rejection. It also checks that changing modes, reloading twice, buying another input and producing still leave exactly the paid basis in the first Cloth lot.

## Forecast

The conditional estimate `RegionalEconomicAnalysis.EstimatePublicOutput` accepts physical whole-crate sales, deducts gross supplier payments from the target market before payroll, and projects 1-30 days of public output using a detached copy. It reuses the actual funded jobs, worker allocation, per-recipe prefix, optional valuation, ordered inventory and joint-capacity checks. Subtract the empty-delivery case to measure additional output. Prices, population and next wage are held at the snapshot values. The estimate excludes future purchases, fiscal payments, income, competing ships and the small fee share a seller might return. It is an output estimate, never a claim on goods.

The paired test transfers two actual crates of Iron Ore to a public Ironworks. With local Logs, the projected output equals next-day production and is positive. Without fuel, both are zero. No other input is granted. The fixture isolates public work from rival transactions.

The old Industry readiness path still used the batch admission test. A 20% site could indicate a five-day delay. Daily previews now project the next production phase with shared payroll and current stores once per snapshot. This excludes intervening warehouse purchases, fiscal and ship actions. The selected rate and pending mode apply at the next eligible step. The preview leaves the world and save unchanged.

## Reproduce

```powershell
dotnet build tests/SaltAndLedger.Simulation.Tests --no-restore -c Release -o work/35a/precision-check
dotnet vstest work/35a/precision-check/SaltAndLedger.Simulation.Tests.dll --TestCaseFilter:"FullyQualifiedName~Economy35PrecisionTests|FullyQualifiedName~Economy35Tests|FullyQualifiedName~RegionalEconomicAnalysisTests|FullyQualifiedName~EconomicSignalsTests"
```

## Local comparison

[Paired probe](precision.json) shows that the original control performed zero of 10,000 single-tick requests for Flour, Fish, Cloth and Cattle. The corrected build performed all 10,000 ticks in each mode. Its material and output deltas exactly match the single 10,000-tick control, including two raw Tools subunits for Flour and both Meat and Hides. The same D3 control save round-trips exactly in both builds. A separate 20% admission probe moved from D5 to D1.

The isolated production, analysis and Economy35 group passed 61/61 tests. Accounting, production, storage, save, signals, integration and shock regressions passed 180/180. After the readiness correction the precision and signals subset passed 35/35. These groups overlap.
