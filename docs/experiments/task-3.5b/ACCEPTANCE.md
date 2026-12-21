# Model C verification guide

Run from the root of the local checkout. The build includes existing untracked implementation files. [Before](before.json) records the source snapshot and original binary hashes. The 3.5a task report and all historical experiments remain separate. The [comparison methods](METHODS.md) specify the studies, paired case order, checksums and summary regeneration.

## Acceptance matrix

All fixtures below use the production C# command boundary. Artificial stock, purses, flat prices and synthetic recipe inputs exercise individual rules. They are excluded from the generated-world panel. The tests live under `tests/SaltAndLedger.Simulation.Tests`.

| Question | Principal regression | Independent observation |
| --- | --- | --- |
| Who finances a sale? | ModelCSettlementTests.FlatSalePaysGrossOnceWithExactPrefixAndFiniteBuyer | On a 100 sale the seller gets 98 and the town and households get 1 each. With zero opening balance A rejects, B and C settle. With 30 available B adds 70 and C issues 100. A buyer with 98 cannot pay a 100 ask. |
| Does supply have a single limit? | Demand35bTests.IsolatedTenDayInputUsesStockOnceAndReopensOnlyAfterConsumption | A ten-Log bill with eight present takes two of six. Four stay aboard. A rival is refused. One real withdrawal reopens one. |
| Do Food alternatives compete? | FoodSubstitutesUseOneSharedReferenceBalance, FlourExportsPullGrainWithoutReusingTheFoodStock | Forty residents require 64 over ten days. Existing 40 leaves 24, including two Grain or the equivalent Fish. Local Food stock cannot also supply an export Mill. |
| Can a merchant split a delivery? | WholeCrateExceptionDoesNotMultiplyBySubstituteOrOrder, PoolSalesStopAtTheExactRepresentableAmountAcrossSplitOrders, FinalCrateIsSharedAcrossSellersAndSubstitutesAndDoesNotSplitLocalSales | Pottery at 36 against 16 remaining satisfaction permits 0.4444 locally or one by ship. A whole crate records excess of 0.5556 and blocks further substitutes. The floor is shared by ship and warehouse. |
| Is the exception expensive? | AHighValueCrateAgainstOneSubunitClosesTheWholePoolToBothCompanies | Against one supported subunit of Shoes, 92.9907 of 93 coins pays for the excess. Forty more days of actual purchases still leave other sellers blocked. See the [worked example](DEMAND.md). |
| Can wages buy anything? | WagesFundHouseholdFloorsBeforeDiscretionaryAllocations, ForecastCannotAllocateTheSameHouseholdSavingsToSeveralFloorsOrDays | Ten jobs at 0.50 pay 5 against 8 in basic needs. Twenty jobs at 0.80 pay 16. The 8 remaining is subject to the actual discretionary gate and stock. Savings enter the forecast only once. |
| Why does a public site stop? | AlternativeInputsCanArriveInEitherOrderAndRegionalWorkStopsAfterOneLoad, CompetingClaimsAndResupplyArePlannedAgainstOneInventory, AFullJointStoreSuppressesWorkButAnEmptyMarketRestartsWithNoRetailRecord | Complementary inputs can be staged, competing jobs share one stock, regional Clay can support a shop and a blocked joint output prevents new work. |
| Are tiny shifts or boosts free? | OnePaidTinyPublicStepKeepsItsPrefixesAndCannotRepeatWithoutNewMaterial, PublicBoostIsOptionalAndFeasibleUsagePaysItsActualOpportunityCost, InternalPublicBoosterKeepsTheOriginalValuationInBothControls | Partial prefixes persist. A and B retain the same public Tool threshold at 3.5999 versus 3.6000 after payroll. |
| Can a private employer use public money? | PrivateIdlePayrollStillRequiresTheEmployersOwnMoney, PublicAndPrivateBidsShareFiniteWorkers | The same workforce is allocated once and blocked private shifts are charged to the company if hired. |
| Can stock be cycled for profit? | FloorsAndRepeatedWashTradesNeverCreateCompanyProfit, RepeatedTransfersAndCrossPortReturnsAtFlatPricesCannotFarmIssuance | Twelve local round trips at one coin lose 0.24 in fees. Actual transfers preserve cost and confer no sale. The two-port fixture has zero realised gross margin before fees. These are bounded examples. |
| Can a contract be paid twice? | Economy35DeliveryTests.EveryNamedLotNeedsThePurseAndSettlesOnlyAgainstPhysicalCargo | Appendix lots run under both A and C. Local procurement followed by self-delivery replaces the physical goods with no ordinary payout. Authority funds fall by the authorised amount. The same stale command cannot pay again. |
| Does the Mint duplicate sales? | EverySilverExchangeRetiresPaidCargoAndOnlyTheMintIssuesItsSplit, ActiveMintPullsARealExportAtTheMineWithoutAuthorizingLocalSales | Sixteen exchanges retire sixteen Silver with 95 to the supplier and 25 to the Crown. A seventeenth stays on the ship. Ordinary sales revenue is zero. |
| Can a quote, route or save give extra stock or payment? | ItinerarySellsTwoOfSixIntoSharedFoodDeficitAndWaitsWithoutPayingAgain, SparseNavigationTests.GeneratedItineraryAndSaveContinuationDoNotCreditTransitDocks, ConstructionIdlePayrollAndMaterialSinksResumeWithTheActualLedger, SaveIdentityAndLedgerCannotBeReinterpreted | Automated partial fills preserve residuals. Navigation and transit survive reload. A pending paid build resumes with the same ledger. A resealed cross-model edit fails. |
| Are the rules enforced before play? | FeeDisabledDiagnosticsAreRejectedBeforePlay, BatchFixturesCannotStartWithDailySettlementRules | Disabled fees lack the cumulative gross prefix. Batch-only worlds lack daily production. B and C reject both incompatible overrides. A retains those laboratory controls. |
| Can new companies use real materials? | OnlyTheEligibleFundedBillCountsAndSettlementConsumesIt, Grand Commission check | Construction support comes from a finite eligible plan. The active campaign uses controlled supply and pays for the bill. General entry and liquid recovery belong to the separate ordinary-stock measurements. |

### Coverage retained

The historical finite-wallet, guaranteed-return and schema 12 tests select A explicitly. This preserves expected quantities and money equalities in those cases. The new tests cover C's different balances, refusals, ledger and schema 13. Existing supported scenarios continue to exercise save tampering, command rollback, FIFO, production, travel and objectives. The [settlement map](SETTLEMENT.md) defines the identities. The [demand notes](DEMAND.md) define the planning assumptions. [Verification results](../../TASK-3.5b-VERIFICATION.md) distinguish the tests from commercial outcomes.

## Local verification commands

The PowerShell commands below run the checks sequentially so a test process or Unity staging step cannot lock another build's output. Use a fresh directory for any traces. Unity interaction is a separate step. Python 3 uses the project's local virtual environment.

```powershell
dotnet restore SaltAndLedger.sln --locked-mode
dotnet build SaltAndLedger.sln -c Release --no-restore -m:2 -nodeReuse:false
dotnet test SaltAndLedger.sln -c Release --no-build --filter "FullyQualifiedName~Demand35bTests|FullyQualifiedName~ModelCSettlementTests|FullyQualifiedName~FactoryRatesPrioritiesAndTownTradingResumeTheSameWholeBatchesAndFifo"
dotnet test SaltAndLedger.sln -c Release --no-build
$demo='samples/SaltAndLedger.Demo/bin/Release/net10.0/SaltAndLedger.Demo.dll'
foreach ($name in 'grand-commission','npc-companies','adaptive-logistics','world-generation','expanding-economy','economic-circulation') {
    dotnet $demo data/content.json "--$name" --check
    if ($LASTEXITCODE) { throw $name }
}
dotnet run --project tests/SaltAndLedger.UnityHost.Checks -c Release --no-build
foreach ($profile in 'core','full') {
    dotnet $demo data/content.json --economy-35 --profile $profile --seed 42 --days 10 --replay --out "work/35b/reproduce-$profile"
}
.venv/Scripts/python -X utf8 tools/validate_data.py
.venv/Scripts/python -X utf8 tools/generate_docs.py --check
.venv/Scripts/python -X utf8 -m unittest discover -s tests/python -v
.venv/Scripts/python -X utf8 -m mkdocs build --strict
.venv/Scripts/python -X utf8 tools/prepare_unity.py
.venv/Scripts/python -X utf8 tools/prepare_unity.py --check
```

## Corrections during verification

The original diagnostic captures remain in the local working directory under `work/35b`. The user-facing runs use combined circulation and daily production. Do not mix the following pilot outputs with the final panel.

* An early campaign could not get Silver to the Mint by D120. Bounded production support for a real commissioned outlet now respects remaining authorisation, actual stock, shipping and cadence. It gives the destination no additional ordinary Silver bid.
* In the 06FEE8 pilot a manually fee-disabled B or C run could preview a valid trade and fail its commit audit. In a separate batch-only fixture the first daily transition failed the audit. Both rolled back. The constructors now reject those incompatible configurations. The low-level A controls still run.
* In a two-day public Grain example B had a different Tool decision even before any merchant sale. The diagnosis and corrected limits are in [the staffing notes](DEMAND.md). Internal public work in B now retains the original A test. The complete comparison restarted under a single revised build.
* Draft tests that assumed every sale would succeed exposed missing setup for saturated towns. The existing original-rule runs retain those sales. An initial 1,105/1,106 complete run still assumed two Bakeries would sell. The paired regression now requires schema 12, production and a sale in A and schema 13, production, retained Bread and zero sale revenue in C. Both preserve the same events and FIFO after reloading their own saves. Separate C coverage verifies unsold cargo and unchanged ledger. A batch-rejection test initially created invalid market data before reaching the constructor. It now reuses a complete market fixture and varies only the catalogue.
* A sandboxed restore needed a network-enabled retry. Early concurrent builds encountered locked or replaced Windows DLLs. Two superseded test processes were ended before the corrected build. These interrupted logs do not contribute to final totals. A strict documentation trial during measurement also reported pending table links. The completed checks are recorded independently.
