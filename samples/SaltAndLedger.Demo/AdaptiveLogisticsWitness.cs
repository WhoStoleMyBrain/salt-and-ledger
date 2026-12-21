using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;

internal static class AdaptiveLogisticsWitness
{
    internal const string Owner = "logistics_company";
    internal const string Trader = "logistics_ship";
    private const string Player = WorldIds.PlayerOwnerId;
    private const string GrainFleet = "grain_supplier";
    private const string LogsFleet = "logs_supplier";
    private const string Mill = "starter_mill";

    internal static int Run(ContentCatalog content, string? output, bool check)
    {
        var report = new
        {
            Task = "3.4a",
            Units = "Money and cargo are in canonical subunits. Forecast contributions are estimates. Sales, transfers and batches are measured.",
            ExactMillSupply = ExactMillSupply(content), Prices = Prices(content), MultiTown = MultiTown(content), IntegratedFreight = Integrated(content),
            FleetUpgrade = Reassignment(content, true), FleetRetention = Reassignment(content, false)
        };
        var json = JsonConvert.SerializeObject(report, Formatting.Indented).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
        var path = output ?? Path.Combine("docs", "experiments", "adaptive-logistics-results.json");
        if (check)
        {
            if (!File.Exists(path) || File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal) != json)
                throw new InvalidOperationException("Adaptive logistics report differs from the checked-in witness.");
        }
        else File.WriteAllText(path, json);
        Console.WriteLine("Adaptive logistics price, itinerary, integrated freight and fleet witnesses passed.");
        return 0;
    }

    internal static object ExactMillSupply(ContentCatalog content)
    {
        var trace = new VoyageTrace(Create(content, "exact"));
        var scale = trace.State.QuantityScale;
        var expanded = content.ForBatchFixtures();
        var recipe = expanded.GetRecipe("mill_flour");
        var before = RegionalEconomicAnalysis.Build(trace.State, expanded);
        var installed = before.EstimateExistingSupply(Mill, 100);
        var residual = before.EstimateNewSupply("bravo", recipe, 1, 100);
        var grain = before["bravo", "grain"];
        Require(installed == 1 && residual == 0 && grain.EffectiveIndustrialDemandPerDay == 2 * scale,
            "The site's exact Grain allocation was counted twice or lost.");
        trace.Advance(24);
        var mill = trace.State.PrivateFacilities[Mill];
        Require(mill.Enabled && mill.BatchesProduced >= 12 && trace.State.PrivateFacilities.Values.Count(f => f.OwnerId == Owner) == 1 &&
            trace.State.Accounting.Companies[Owner].OperatingSurplusAfterExpenses > 0 &&
            trace.Reviews().Any(d => d.Kind == NpcOpportunityKind.ExpandProduction && !d.Selected && d.GoodId == "flour"),
            "Exactly supplied Mill state: enabled " + mill.Enabled + ", batches " + mill.BatchesProduced +
            ", private sites " + trace.State.PrivateFacilities.Values.Count(f => f.OwnerId == Owner) + ", surplus " +
            trace.State.Accounting.Companies[Owner].OperatingSurplusAfterExpenses + ", evaluations " + string.Join("; ",
                trace.Reviews().Select(d => d.Kind + " " + d.GoodId + " " + d.Reason).Distinct().Take(8)));
        trace.World.SetProductionEnabled("bravo", "additional_farm", true);
        trace.Advance(2);
        var after = RegionalEconomicAnalysis.Build(trace.State, expanded).EstimateNewSupply("bravo", recipe, 1, 100);
        Require(after > 0, "Additional real extraction did not free input capacity.");
        return new { ExistingBatchesPerDay = installed, NewBatchesPerDay = residual, AdditionalSupplyBatchesPerDay = after,
            AllocatedGrainPerDay = grain.EffectiveIndustrialDemandPerDay, ActualBatchesAtReview = mill.BatchesProduced,
            ExpansionRejections = trace.Reviews().Where(d => d.Kind == NpcOpportunityKind.ExpandProduction && !d.Selected).Take(4),
            Outcome = trace.Report() };
    }

    internal static object Prices(ContentCatalog content, Func<RegionalWorldState, Func<RegionalWorldState>, string, RegionalWorldState>? checkpoint = null)
    {
        RegionalWorldState Build() => Create(content, "prices");
        var trace = new VoyageTrace(Build());
        var firstBuy = trace.Until(r => Purchase(r, "grain"), 24, "initial expensive cargo purchase");
        var high = firstBuy.Trades.Single(t => t.OwnerId == Owner && t.Trade.Direction == TradeDirection.Buy).Trade;
        var original = Current(trace.State).Route!;
        var held = trace.State.Accounting.Stores["ship:" + Trader].GetFifoCost("grain", high.ExecutedQuantity);
        SellPlayer(trace.World, "shock_origin", "alpha", "grain", 23);
        SellPlayer(trace.World, "shock_market", "bravo", "grain", 23);
        var afterShock = trace.State;
        var exit = afterShock.PreviewTrade(Trader, "bravo", new TradeCommand(TradeDirection.Sell, "grain", high.ExecutedQuantity));
        Require(exit.NetProceeds < held, "Price shock did not strand higher-basis cargo.");
        var openingAsk = firstBuy.Before.GetMarketQuote("alpha", "grain").Ask;
        var lowerAsk = afterShock.GetMarketQuote("alpha", "grain").Ask;
        var lowerBid = afterShock.GetMarketQuote("bravo", "grain").Bid;
        Require(lowerAsk < openingAsk && lowerBid < held / high.ExecutedQuantity && lowerBid > lowerAsk,
            "Shock failed to create a lower-priced profitable replacement spread.");
        trace.Checkpoint(checkpoint, Build, "older FIFO cargo in voyage");
        trace.Advance(4);
        var preserved = trace.State.Accounting.Stores["ship:" + Trader].GetCostBasis("grain");
        Require(preserved == held && !trace.Days.Where(r => r.Before.Day >= afterShock.Day).Any(r => Sale(r, "grain")),
            "The NPC liquidated old higher-basis cargo during ordinary lower-price trade.");
        trace.Advance(75);
        var lowBuy = trace.Days.SelectMany(r => r.Trades).FirstOrDefault(t => t.OwnerId == Owner && t.Trade.Direction == TradeDirection.Buy &&
            t.Trade.GoodId == "grain" && t.Trade.Outcome == TradeOutcome.Traded &&
            t.Trade.ExecutedAmount / (decimal)t.Trade.ExecutedQuantity < high.ExecutedAmount / (decimal)high.ExecutedQuantity);
        Require(lowBuy != null && trace.Days.Where(r => r.Before.Day >= afterShock.Day + 4).Any(r => Sale(r, "grain")) &&
            trace.State.Accounting.Companies[Owner].OperatingSurplusAfterExpenses > 0,
            "No profitable lower-cost trade followed the aged cargo.");
        var oldAverage = high.ExecutedAmount / (decimal)high.ExecutedQuantity;
        var legacyFloor = decimal.Ceiling(oldAverage * CirculationConfiguration.FeeDenominator /
            (CirculationConfiguration.FeeDenominator - 1));
        var cheaperSale = trace.Days.Where(r => r.Before.Day >= afterShock.Day).SelectMany(r =>
            r.Trades.Where(t => t.OwnerId == Owner && t.Trade.Direction == TradeDirection.Sell && t.Trade.GoodId == "grain" &&
                t.Trade.Outcome == TradeOutcome.Traded).Select(t => new
                {
                    r.After.Day,
                    Sale = t.Trade,
                    Cost = r.EconomicEvents.First(e => e.Kind == EconomicEventKind.Sale && e.CompanyId == Owner &&
                        e.GoodId == "grain" && e.SourceStoreId == "ship:" + Trader).AllocatedCost
                })).FirstOrDefault(t => t.Sale.NetProceeds > t.Cost && t.Cost / (decimal)t.Sale.ExecutedQuantity < oldAverage &&
                    t.Sale.Price!.LastMarginalPrice < legacyFloor);
        Require(cheaperSale != null && trace.Days.SelectMany(r => r.After.Companies[Owner].Npc!.Businesses)
            .Any(b => b.Route?.Identity == original.Identity && b.RealizedProfit > 0),
            "The original route never cleared a profitable lower-price sale below its historical floor.");
        return new { FirstPurchase = high, OldCargoFifoBasis = held, LegacyMarginalSaleFloor = legacyFloor, LowPriceQuote = exit,
            LowerAsk = lowerAsk, LowerBid = lowerBid, BasisAfterLowPriceVisits = preserved, CheaperPurchase = lowBuy!.Trade,
            SaleBelowHistoricalFloor = cheaperSale, Outcome = trace.Report() };
    }

    internal static object MultiTown(ContentCatalog content, Func<RegionalWorldState, Func<RegionalWorldState>, string, RegionalWorldState>? checkpoint = null)
    {
        RegionalWorldState Build() => Create(content, "multi");
        var trace = new VoyageTrace(Build());
        var discovery = trace.Until(r => r.After.Companies[Owner].Npc!.Businesses.Any(b => b.Route?.Stops.Count >= 3), 32, "three-stop itinerary");
        var route = Current(discovery.After).Route!;
        Require(route.Legs.Select(l => l.GoodId).Distinct().Count() >= 2 && route.ProfitPerDay > route.SimplerAlternativePerDay &&
            route.SimplerAlternativePerDay > 0 && route.PeakCargo <= discovery.After.Ships[Trader].CargoCapacity,
            "The combined itinerary did not beat its feasible single-connection alternative.");
        trace.Until(r => r.After.Ships[Trader].RemainingTravelDays > 0 && r.After.Ships[Trader].CargoUnits > 0, 12, "loaded multi-stop voyage");
        trace.Checkpoint(checkpoint, Build, "multi-stop itinerary carrying physical cargo");
        trace.Until(r => trace.Days.Any(day => Sale(day, "grain")) && trace.Days.Any(day => Sale(day, "logs")), 20, "paid sales in two markets");
        var beforeLoss = trace.State.Day;
        trace.World.SetProductionEnabled("bravo", LogsFleet, false);
        trace.Advance(55);
        var reviewed = trace.Days.Where(r => r.Before.Day >= beforeLoss).SelectMany(r => r.After.Companies[Owner].Npc!.Businesses)
            .Any(b => b.Status == NpcBusinessStatus.Active && b.Route?.Stops.Count == 2 && b.Route!.Legs.Any(l => l.GoodId == "grain"));
        Require(reviewed && trace.Days.Any(r => r.Before.Day > beforeLoss + 15 && Sale(r, "grain")),
            "The surviving connection did not continue after the second source went offline.");
        return new { Selected = route, DiscoveryDay = discovery.After.Day, SourceDisabledDay = beforeLoss, Outcome = trace.Report() };
    }

    internal static void MixedCargo(ContentCatalog content,
        Func<RegionalWorldState, Func<RegionalWorldState>, string, RegionalWorldState> checkpoint)
    {
        RegionalWorldState Build() => Create(content, "mixed");
        var trace = new VoyageTrace(Build());
        trace.Until(r => r.After.Companies[Owner].Npc!.Businesses.Any(b => b.Route?.Stops.Count >= 3) &&
            r.After.Ships[Trader].Cargo["grain"] > 0 && r.After.Ships[Trader].DestinationPortId == "bravo",
            28, "loaded first leg of mixed-hold itinerary");
        SellPlayer(trace.World, "shock_market", "bravo", "grain", 23);
        trace.Until(r => r.After.Ships[Trader].Cargo["grain"] > 0 && r.After.Ships[Trader].Cargo["logs"] > 0 &&
            r.After.Ships[Trader].RemainingTravelDays > 0, 12, "retained grain and newly acquired logs on the same hull");
        trace.Checkpoint(checkpoint, Build, "mixed NPC cargo at sea");
    }

    internal static object Integrated(ContentCatalog content, Func<RegionalWorldState, Func<RegionalWorldState>, string, RegionalWorldState>? checkpoint = null)
    {
        RegionalWorldState Build() => Create(content, "industry");
        var trace = new VoyageTrace(Build());
        var pending = trace.Until(r => r.After.PrivateFacilities.Values.Any(f => f.OwnerId == Owner && !f.IsStarterGrant && !f.IsOperational),
            32, "paid complementary upstream project");
        var source = pending.After.PrivateFacilities.Values.Single(f => f.OwnerId == Owner && !f.IsStarterGrant);
        Require(source.PortId == "alpha" && pending.After.Accounting.Companies[Owner].ConstructionExpenditure > 0,
            "Upstream facility was not paid for at a distinct eligible port.");
        trace.Checkpoint(checkpoint, Build, "paid integrated plant and dependent freight assignment");
        trace.Until(r => r.After.PrivateFacilities[Mill].BatchesProduced > 0 && r.After.Ships[Trader].CargoUnits > 0 &&
            r.After.Ships[Trader].RemainingTravelDays > 0, 55, "physical warehouse freight and downstream production");
        trace.Checkpoint(checkpoint, Build, "integrated warehouse freight at sea");
        trace.Advance(18);
        var transfer = trace.Days.SelectMany(r => r.EconomicEvents).Where(e => e.CompanyId == Owner && e.Kind == EconomicEventKind.Transfer &&
            e.GoodId == "grain").ToArray();
        Require(transfer.Length > 1 && transfer.All(e => e.CashTotal == 0) && trace.State.PrivateFacilities[Mill].BatchesProduced >= 3 &&
            trace.State.Accounting.Companies[Owner].OperatingSurplusAfterExpenses > 0 &&
            trace.Days.SelectMany(r => r.EconomicEvents).Any(e => e.CompanyId == Owner && e.Kind == EconomicEventKind.Sale && e.GoodId == "flour"),
            "Integrated supply did not lead to real transfers, consumption and profitable flour sales.");
        Require(trace.Days.SelectMany(r => r.Decisions).Any(d => d.ItineraryDetail?.Transfer?.GoodId == "grain"),
            "Direct freight did not run via ordinary itinerary execution.");
        var production = trace.State.PrivateFacilities[Mill].BatchesProduced;
        var retention = trace.Reviews().FirstOrDefault(d => d.Kind == NpcOpportunityKind.ReassignShip && !d.Selected &&
            d.CurrentContributionPerDay > 0 && d.Route?.TradingMargin > 0 && d.Reason.Contains("Retained ship", StringComparison.Ordinal));
        Require(retention != null, "No retained freight comparison. Latest reviews " + string.Join("; ", trace.Reviews().TakeLast(12)
            .Select(d => d.Kind + " " + d.GoodId + " " + d.Reason + " old " + d.CurrentContributionPerDay + " proposed " + d.Route?.ProfitPerDay)));
        var disruption = trace.State.Day;
        trace.World.SetProductionEnabled("charlie", "spare_farm", true);
        trace.World.ConfigureProduction(Owner, source.Id, false, 0, ProductionPriority.Normal);
        trace.Until(r => r.After.Companies[Owner].Npc!.Businesses.Any(b => b.Route?.Legs.Any(l =>
            l.GoodId == "grain" && l.Origin == "charlie" && l.Target == NpcFreightEndpoint.Warehouse) == true),
            70, "alternative market-to-warehouse supplier");
        trace.Advance(20);
        Require(trace.State.PrivateFacilities[Mill].BatchesProduced > production &&
            trace.Days.Any(r => r.Before.Day > disruption && Purchase(r, "grain")) &&
            trace.Days.SelectMany(r => r.EconomicEvents).Any(e => e.Day > disruption && e.CompanyId == Owner &&
                e.Kind == EconomicEventKind.Transfer && e.GoodId == "grain" && e.AllocatedCost > 0 && e.CashTotal == 0) &&
            trace.Days.SelectMany(r => r.EconomicEvents).Any(e => e.Day > disruption && e.FacilityId == Mill &&
                e.Kind == EconomicEventKind.Production && e.AllocatedCost > 0),
            "Alternative freight did not preserve the purchased FIFO acquisition cost through actual downstream production.");
        return new { PaidSite = source.Id, FirstConstructionDay = pending.After.Day, InternalTransfers = transfer.Length,
            BeforeDisruptionBatches = production, ShockDay = disruption, RetainedForContribution = retention, Outcome = trace.Report() };
    }

    internal static void IntegratedProductionWithSecondaryOutput(ContentCatalog content)
    {
        var trace = new VoyageTrace(Create(content, "industry"));
        trace.Until(result => result.After.Companies[Owner].Npc!.Businesses.Any(b => b.Route?.Legs.Any(l =>
            l.SourceFacilityId != null && l.Target == NpcFreightEndpoint.Warehouse) == true) &&
            result.After.PrivateFacilities[Mill].BatchesProduced > 0, 45, "integrated supply from a recipe with a secondary output");
        Require(trace.Days.SelectMany(r => r.EconomicEvents).Any(e => e.CompanyId == Owner && e.FacilityId != Mill &&
            e.Produced.Any(g => g.GoodId == "planks")), "The secondary output never entered actual owned stock.");
    }

    internal static object Reassignment(ContentCatalog content, bool significant,
        Func<RegionalWorldState, Func<RegionalWorldState>, string, RegionalWorldState>? checkpoint = null)
    {
        RegionalWorldState Build() => Create(content, significant ? "fleet" : "marginal");
        var trace = new VoyageTrace(Build());
        trace.Until(r => Sale(r, "grain"), 30, "first profitable recurring shipment");
        trace.Advance(12);
        var incumbent = Current(trace.State);
        Require(incumbent.ExpectedProfitPerDay > 0 && incumbent.RealizedProfit > 0, "No profitable incumbent to compare.");
        var oldShip = incumbent.AssetId;
        trace.World.SetProductionEnabled("charlie", LogsFleet, true);
        var introduced = trace.State.Day;
        var reconsidered = trace.Until(r => r.After.Companies[Owner].Npc!.Decisions.Any(d => d.Kind == NpcOpportunityKind.ReassignShip &&
            d.GoodId == "logs" && (significant ? d.Selected : !d.Selected && d.Route != null &&
                d.Route.ProfitPerDay > d.CurrentContributionPerDay && d.Reason.Contains("transition costs", StringComparison.Ordinal))),
            48, "incremental ship allocation review");
        var decision = reconsidered.After.Companies[Owner].Npc!.Decisions.First(d => d.Kind == NpcOpportunityKind.ReassignShip && d.GoodId == "logs" &&
            (significant ? d.Selected : !d.Selected && d.Route != null &&
                d.Route.ProfitPerDay > d.CurrentContributionPerDay && d.Reason.Contains("transition costs", StringComparison.Ordinal)));
        Require(decision.CurrentContributionPerDay > 0 && decision.SwitchingCost > 0,
            "Review did not price the incumbent and transfer costs.");
        if (significant)
        {
            if (Current(trace.State).ReplacementRoute != null)
                trace.Checkpoint(checkpoint, Build, "pending reassignment while incumbent route retains its ship");
            trace.Until(r => Sale(r, "logs"), 30, "profitable new assignment");
            Require(Current(trace.State).AssetId == oldShip && trace.State.Companies[Owner].Npc!.ShipsOrdered == 0,
                "Existing hull was not physically reassigned to the better opportunity.");
        }
        else
        {
            Require(decision.Route!.ProfitPerDay > decision.CurrentContributionPerDay &&
                decision.ProfitPerDay <= decision.MinimumImprovementPerDay, "The rejected opportunity was not marginally better before costs.");
            trace.Advance(8);
            Require(Current(trace.State).GoodId == "grain", "The ship abandoned a viable route for a marginal improvement.");
        }
        return new { OpportunityDay = introduced, Incumbent = incumbent, Evaluated = decision, Outcome = trace.Report() };
    }

    private static RegionalWorldState Create(ContentCatalog content, string scenario)
    {
        content = content.ForBatchFixtures();
        var json = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        json["enforceProductionSeparation"] = false;
        var npc = json["npc"]!;
        npc["maximumShips"] = 1; npc["initialShips"] = 1;
        npc["maximumIndustries"] = scenario == "industry" || scenario == "exact" ? 2 : 0;
        npc["cashReserve"] = 25; npc["planningStaggerDays"] = 0;
        npc["businessIntervalDays"] = 4; npc["investmentIntervalDays"] = 4;
        npc["shortObservationDays"] = 4; npc["mediumObservationDays"] = 12; npc["longObservationDays"] = 32;
        npc["commitmentDays"] = 8; npc["fleetCommitmentDays"] = 12;
        npc["selectionBandPercent"] = 0; npc["routeImprovementPercent"] = 8;
        npc["diagnosticLimit"] = 16; npc["minimumProfitPerDay"] = 1;
        if (scenario == "marginal") { npc["fleetSwitchingCost"] = 42; npc["switchingImprovementPercent"] = 58; }
        var configuration = WorldGenerationConfiguration.Parse(json.ToString());
        var identity = new RunIdentity(null, RunScenario.MerchantCharter, seed: 42,
            difficulty: RunDifficulty.SlowFoundations, generationConfiguration: configuration, model: SettlementModel.A);
        var mixed = scenario == "mixed";
        var isMulti = scenario == "multi" || mixed;
        var prices = scenario == "prices";
        var integrated = scenario == "industry";
        var exact = scenario == "exact";
        var ownMill = exact || integrated;
        var alternateFleet = scenario == "fleet" || scenario == "marginal";
        var farms = new[] { Site(GrainFleet, "farm", "harvest_grain", 1, mixed ? 4 : 22) };
        var camp = Site(LogsFleet, "lumber_camp", "harvest_logs", 1, isMulti ? 10 : 8);
        var fleetPrice = scenario == "fleet" ? 115 : 39;
        var grainSource = prices ? Market("grain", 80, 40, 20) : new MarketQuote("grain", 3, 4);
        var grainCustomer = prices ? Market("grain", 107, 44, 20) : mixed ? Market("grain", 31, 40, 8) : new MarketQuote("grain", ownMill ? 3 : 29, ownMill ? 4 : 30);
        var grainDemand = Site("public_mill", "mill", "mill_flour", prices ? 2 : 1, 500);
        var logsDemand = Site("public_sawmill", "sawmill", "saw_planks", isMulti ? 1 : 2, 500);
        var flourDemand = Site("public_bakery", "bakery", "bake_bread", 1, 500);
        var exactSites = new[] { flourDemand, Site("second_bakery", "bakery", "bake_bread", 1, 500),
            Site("local_farm", "farm", "harvest_grain", 2, 40), Site("additional_farm", "farm", "harvest_grain", 2, 40) };
        var towns = new List<RegionalPortConfiguration>
        {
            Port(content, "alpha", ownMill ? null : farms, new[] { grainSource },
                ownMill ? Stock() : Stock(("grain", mixed ? 4 : 18))),
            Port(content, "bravo", exact ? exactSites : isMulti ? new[] { camp, grainDemand } : new[] { integrated ? flourDemand : grainDemand },
                new[] { grainCustomer, new MarketQuote("logs", 3, 4), new MarketQuote("flour", ownMill ? 90 : 3, ownMill ? 91 : 4) },
                Stock(("grain", prices ? 22 : 0), ("logs", ownMill ? 180 : isMulti ? 5 : 0))),
            Port(content, "charlie", integrated ? new[] { Site("spare_farm", "farm", "harvest_grain", 1, 22), camp }
                    : alternateFleet ? new[] { camp } : isMulti ? new[] { logsDemand } : null,
                new[] { new MarketQuote("logs", isMulti ? 32 : 3, isMulti ? 33 : 4),
                    new MarketQuote("grain", integrated ? 15 : 3, integrated ? 16 : 4) },
                Stock())
        };
        if (alternateFleet || integrated)
            towns.Add(Port(content, "delta", new[] { logsDemand }, new[] { new MarketQuote("logs", integrated ? 15 : fleetPrice,
                integrated ? 16 : fleetPrice + 1) }, Stock()));
        var lanes = new List<SeaRoute> { new("alpha", "bravo", alternateFleet ? 250 : 175), new("bravo", "charlie", 175), new("charlie", "alpha", 175) };
        if (alternateFleet || integrated) lanes.Add(new SeaRoute("charlie", "delta", 175));
        var guide = new NpcCompanyState("Logistics witness company", NpcCompanyProfile.Diversified, "alpha", "bravo", "grain",
            null, nextReviewDay: 7, personality: new NpcPersonality(85, 20, 75, 0), nextStrategyDay: 7);
        var ships = new List<RegionalShipConfiguration>
        {
            new(new ShipConfiguration(Trader, Q(mixed ? 8 : 6), "alpha"), Owner, "Logistics witness vessel", 0, 100),
            new(new ShipConfiguration("shock_origin", Q(25), "alpha", prices ? Stock(("grain", 23)) : null), Player, "Player", 0, 100, isPlayer: true),
            new(new ShipConfiguration("shock_market", Q(25), "bravo", prices || mixed ? Stock(("grain", 23)) : null), Player, "Player reserve", 0, 100)
        };
        var blueprints = new List<IndustryBlueprint>();
        if (ownMill) blueprints.Add(new IndustryBlueprint("mill_grant", "mill", "mill_flour", M(90), 1, Q(22),
            new[] { "bravo" }, Q(12), M(2)));
        if (integrated) blueprints.Add(new IndustryBlueprint("farm_project", "farm", "harvest_grain", M(45), 1, Q(16),
            new[] { "alpha" }, Q(12), M(1)));
        var world = new RegionalWorldState(content, towns, lanes, ships,
            companies: new[] { new CompanyConfiguration(Player, M(2400)), new CompanyConfiguration(Owner, M(1600), guide) },
            industryBlueprints: blueprints, initialFacilities: ownMill
                ? new[] { new PrivateFacilityConfiguration(Mill, Owner, "bravo", "mill_grant", provenance: "logistics_fixture") } : null,
            difficulty: RunDifficulty.SlowFoundations, runIdentity: identity,
            economy: ExpandingEconomyConfiguration.CreateDefault(towns.Last().Id, "alpha", "bravo"),
            circulation: new CirculationConfiguration());
        if (exact)
        {
            world.SetProductionEnabled("bravo", "additional_farm", false);
            world.ConfigureWarehouse(Owner, "bravo", new WarehousePolicy(M(25), new[]
            {
                new WarehouseCommodityRule("grain", true, Q(4), 0, false, 0, 0),
                new WarehouseCommodityRule("flour", false, 0, 0, true, 0, 0)
            }), world.Snapshot());
        }
        if (integrated || alternateFleet) world.SetProductionEnabled("charlie", LogsFleet, false);
        if (integrated)
        {
            world.SetProductionEnabled("charlie", "spare_farm", false);
            world.SetProductionEnabled("charlie", LogsFleet, true);
        }
        return world;
    }

    private static RegionalPortConfiguration Port(ContentCatalog content, string id, ScheduledFacilityConfiguration[]? sites,
        MarketQuote[] overrides, IReadOnlyDictionary<string, int> stock)
    {
        sites ??= Array.Empty<ScheduledFacilityConfiguration>();
        return new RegionalPortConfiguration(new PortConfiguration(id,
            content.Goods.Select(g => overrides.SingleOrDefault(q => q.GoodId == g.Id) ?? new MarketQuote(g.Id, 3, 4)),
            M(24000), sites.Select(s => s.Instance), stock), id, 0, 0, sites,
            new[] { new ConsumptionConfiguration("food", "bread", Q(1), 12, kind: ConsumptionKind.Essential) },
            settlement: new SettlementConfiguration(30, M(1200), minimumPopulation: 30, maximumPopulation: 30,
                quantityScale: EconomicUnits.QuantityScale));
    }

    private static ScheduledFacilityConfiguration Site(string id, string building, string recipe, int interval, int limit) =>
        new(new BuildingInstance(id, building, recipe), interval, outputStockLimit: Q(limit), wagePerBatch: M(1));
    private static MarketQuote Market(string good, int reference, int slope, int target) =>
        new(good, new InventoryPricing(InventoryPricingModel.Linear, reference, Q(target), slope, 4, 160, 1));
    private static Dictionary<string, int> Stock(params (string Good, int Quantity)[] values) =>
        values.ToDictionary(x => x.Good, x => Q(x.Quantity), StringComparer.Ordinal);
    private static int Q(int value) => EconomicUnits.FromWhole(value);
    private static long M(int value) => EconomicUnits.Coins(value);
    private static NpcBusinessState Current(RegionalWorldSnapshot state) =>
        state.Companies[Owner].Npc!.Businesses.Single(b => b.Route != null);
    private static bool Sale(RegionalResult result, string good) => ActualTrade(result, TradeDirection.Sell, good);
    private static bool Purchase(RegionalResult result, string good) => ActualTrade(result, TradeDirection.Buy, good);
    private static bool ActualTrade(RegionalResult result, TradeDirection direction, string good) => result.Trades.Any(t =>
        t.OwnerId == Owner && t.Trade.GoodId == good && t.Trade.Outcome == TradeOutcome.Traded && t.Trade.Direction == direction);

    private static void SellPlayer(RegionalWorldState world, string ship, string port, string good, int units)
    {
        Require(world.ExecuteTrade(ship, port, new TradeCommand(TradeDirection.Sell, good, Q(units))).Trades.Single().Trade.Outcome ==
            TradeOutcome.Traded, "Player's market shock failed to execute.");
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    private sealed class VoyageTrace
    {
        private readonly System.Numerics.BigInteger openingCash;
        internal RegionalWorldState World { get; private set; }
        internal RegionalWorldSnapshot State => World.Snapshot();
        internal List<RegionalResult> Days { get; } = new();
        internal VoyageTrace(RegionalWorldState world) { World = world; openingCash = world.Snapshot().TotalCash; }

        private RegionalResult Step()
        {
            var result = World.AdvanceDay();
            Days.Add(result);
            Require(result.After.TotalCash == openingCash && result.After.Ships[Trader].CargoUnits <= result.After.Ships[Trader].CargoCapacity,
                "Voyage exceeded physical capacity or cash conservation.");
            foreach (var store in result.After.Accounting.Stores.Values.Where(s => s.OwnerId == Owner))
            {
                var physical = store.StoreId.StartsWith("ship:", StringComparison.Ordinal) ? result.After.Ships[Trader].Cargo :
                    result.After.CompanyStockpiles[store.StoreId].Inventory;
                Require(physical.All(pair => store.GetQuantity(pair.Key) == pair.Value), "Actual stock and FIFO holdings diverged.");
            }
            return result;
        }

        internal RegionalResult Until(Func<RegionalResult, bool> observed, int limit, string condition)
        {
            for (var day = 0; day < limit; day++)
            {
                var result = Step();
                if (observed(result)) return result;
            }
            throw new InvalidOperationException("Missing " + condition + " by day " + State.Day + ". Last review " +
                string.Join("; ", State.Companies[Owner].Npc!.Decisions.Take(5).Select(d => d.Kind + " " + d.SourcePortId + " " + d.GoodId + " " +
                    d.ProfitPerDay + " " + d.Reason)) + ". Assignments " +
                string.Join("; ", State.Companies[Owner].Npc!.Businesses.Select(b => b.Kind + " " + b.Status + " " +
                    b.SourcePortId + " → " + b.DestinationPortId + " queued " + b.ReplacementRoute?.Identity)) + ", cargo " + State.Ships[Trader].CargoUnits +
                ", location " + State.Ships[Trader].DockedPortId + "/" + State.Ships[Trader].DestinationPortId +
                ", next command " + State.Ships[Trader].ItineraryProgress?.ActionIndex + ", warehouse " +
                string.Join("; ", State.CompanyStockpiles.Values.Where(s => s.OwnerId == Owner)
                    .Select(s => s.PortId + " " + s.StoredUnits + "/" + s.Capacity)));
        }

        internal void Advance(int days) { for (var day = 0; day < days; day++) Step(); }

        internal void Checkpoint(Func<RegionalWorldState, Func<RegionalWorldState>, string, RegionalWorldState>? verify,
            Func<RegionalWorldState> fixture, string description)
        {
            if (verify != null) World = verify(World, fixture, description);
        }
        internal IEnumerable<NpcOpportunityEvaluation> Reviews() => Days.Where(r =>
            r.Before.Companies[Owner].Npc!.LastReviewDay != r.After.Companies[Owner].Npc!.LastReviewDay)
            .SelectMany(r => r.After.Companies[Owner].Npc!.Decisions);

        internal object Report() => new
        {
            State.Day, State.Companies[Owner].Cash, State.Companies[Owner].Npc!.Businesses,
            Accounting = State.Accounting.Companies[Owner],
            Committed = Days.Where(r => r.Before.Companies[Owner].Npc!.LastReviewDay != r.After.Companies[Owner].Npc!.LastReviewDay)
                .SelectMany(r => r.After.Companies[Owner].Npc!.Decisions.Where(d => d.Selected).Select(d => new { r.After.Day, Choice = d })),
            Sales = Days.SelectMany(r => r.Trades.Where(t => t.OwnerId == Owner && t.Trade.Direction == TradeDirection.Sell &&
                t.Trade.Outcome == TradeOutcome.Traded).Select(t => new { r.After.Day, t.PortId, t.Trade.GoodId, t.Trade.ExecutedQuantity, t.Trade.NetProceeds })),
            WarehouseSales = Days.SelectMany(r => r.WarehouseTrades.Where(t => t.OwnerId == Owner &&
                t.Trade.Direction == TradeDirection.Sell && t.Trade.Outcome == TradeOutcome.Traded)
                .Select(t => new { r.After.Day, t.PortId, t.Trade.GoodId, t.Trade.ExecutedQuantity, t.Trade.NetProceeds })),
            Production = Days.SelectMany(r => r.EconomicEvents.Where(e => e.CompanyId == Owner && e.Kind == EconomicEventKind.Production)
                .Select(e => new { e.Day, e.FacilityId, e.AllocatedCost, e.Consumed, e.Produced })),
            Transfers = Days.SelectMany(r => r.EconomicEvents.Where(e => e.CompanyId == Owner && e.Kind == EconomicEventKind.Transfer)
                .Select(e => new { e.Day, e.GoodId, e.CashTotal, e.AllocatedCost, e.SourceStoreId, e.DestinationStoreId })),
            Facilities = State.PrivateFacilities.Values.Where(f => f.OwnerId == Owner).Select(f => new { f.Id, f.PortId, f.Enabled, f.BatchesProduced, f.WagesPaid })
        };
    }
}
