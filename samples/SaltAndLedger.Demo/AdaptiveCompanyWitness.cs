using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;

internal static class AdaptiveCompanyWitness
{
    private const string Source = "origin";
    private const string Market = "market";
    private const string Customer = "customer";
    private const string Player = WorldIds.PlayerOwnerId;
    private const string Ship = WorldIds.PlayerShipId;
    private const string CustomerSite = "player_bakery";
    private const string Bakery = "witness_bakery";

    internal static int Run(ContentCatalog content, string? output, bool check)
    {
        var cases = Enumerable.Range(0, 8).Select(index => Observe(content, (char)('A' + index))).ToArray();
        var text = JsonConvert.SerializeObject(new
        {
            Format = 2,
            Units = "Quantities and money are in raw subunits. Prices are monetary subunits per physical subunit.",
            Fixture = "A to G retain the historical controlled batch fixtures. H uses daily Sandbox and separately identifies the paid construction control.",
            Cases = cases
        }, new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            Culture = CultureInfo.InvariantCulture,
            Converters = { new StringEnumConverter() }
        }) + "\n";
        output ??= "docs/experiments/task-3.5a/adaptive-companies-results.json";
        if (check)
        {
            Require(File.Exists(output) && File.ReadAllText(output).ReplaceLineEndings("\n") == text.ReplaceLineEndings("\n"),
                "Adaptive company report is stale: " + output);
            Console.WriteLine("Adaptive company witness report verified.");
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
            File.WriteAllText(output, text);
            Console.WriteLine(output);
        }
        return 0;
    }

    internal static object Observe(ContentCatalog content, char witness) => witness switch
    {
        'A' => Competition(content),
        'B' => InputSupply(content),
        'C' => Construction(content, 1),
        'D' => Construction(content, 2),
        'E' => Withdrawal(content),
        'F' => TemporarySurplus(content),
        'G' => FinancialDistress(content),
        'H' => Continuation(content),
        _ => throw new ArgumentOutOfRangeException(nameof(witness))
    };

    internal static RegionalWorldState RemoteProductionWorld(ContentCatalog content) =>
        Create(content, 1, structuralBread: true, remoteProduction: true);

    internal static void FairCommercialOrder(ContentCatalog content)
    {
        var world = Create(content, 1, firstReview: 20);
        var npcShip = world.Snapshot().Ships.Values.Single(ship => !ship.IsPlayer).Id;
        var route = new TradeRoutePolicy(Source, Market, new RouteLeg("bread", Q(1), Q(1), 100, 1), allowEmptyReturn: true);
        world.ConfigureAutomation(Ship, route, true);
        world.ConfigureAutomation(npcShip, route, true);
        var first = world.AdvanceDay().Decisions.Select(decision => decision.ShipId).ToArray();
        var second = world.AdvanceDay().Decisions.Select(decision => decision.ShipId).ToArray();
        var third = world.AdvanceDay().Decisions.Select(decision => decision.ShipId).ToArray();
        Require(first.Length == 2 && first.Contains(Ship) && first.Contains(npcShip) &&
            first.Reverse().SequenceEqual(second) && first.SequenceEqual(third),
            "Comparable automated attempts did not receive alternating company priority.");
    }

    internal static void PersonalityAndSelection(ContentCatalog content)
    {
        var cautious = new NpcPersonality(0, 50, 50, 100);
        var exploratory = new NpcPersonality(100, 50, 50, 100);
        NpcCompanyState Review(NpcPersonality personality, uint randomState)
        {
            var world = Create(content, 1, temporaryBread: true, personality: personality,
                randomState: randomState, equalDestinations: true);
            return world.AdvanceDay().After.Companies.Values.Single(company => company.Npc != null).Npc!;
        }

        var protectedCash = Review(cautious, 1);
        Require(protectedCash.Decisions.Any(decision => !decision.Selected &&
            decision.Reason.Contains("risk tolerance", StringComparison.Ordinal)) && protectedCash.Businesses.Count == 0,
            "Risk tolerance did not affect eligibility for temporary trade.");
        var left = Review(exploratory, 1);
        var leftRepeat = Review(exploratory, 1);
        var right = Review(exploratory, 0x12345678);
        var leftChoice = left.Decisions.Single(decision => decision.Selected);
        var rightChoice = right.Decisions.Single(decision => decision.Selected);
        Require(leftChoice.Score == rightChoice.Score && leftChoice.Id != rightChoice.Id &&
            leftRepeat.Decisions.Single(decision => decision.Selected).Id == leftChoice.Id &&
            leftRepeat.RandomState == left.RandomState && left.RandomState != 1,
            "Weighted selection did not vary reproducibly between equally attractive alternatives.");
    }

    internal static void ProductionSuspensionAndRecovery(ContentCatalog content)
    {
        var run = new Trace(Create(content, 1, structuralBread: true, playerReserveCargo: 70, marketFoodPopulationPerUnit: 20), content, Market, "bread");
        run.Advance(18);
        var factory = run.State.PrivateFacilities.Values.Single();
        Require(factory.BatchesProduced > 0 && factory.Enabled, "No autonomous factory was operating before the supply shock.");
        run.World.Depart(Ship, Market);
        run.Advance(1);
        var sale = run.World.ExecuteTrade(Ship, Market, new TradeCommand(TradeDirection.Sell, "bread", Q(70)));
        Require(sale.Trades.Single().Trade.Outcome == TradeOutcome.Traded, "Player stock sale did not reach the market.");
        run.Advance(20);
        Require(!run.State.PrivateFacilities[factory.Id].Enabled, "Loss-making production did not suspend after the supply shock.");
        var suspendedBatches = run.State.PrivateFacilities[factory.Id].BatchesProduced;
        run.Advance(63);
        var recovered = run.State.PrivateFacilities[factory.Id];
        Require(recovered.Enabled && recovered.BatchesProduced > suspendedBatches,
            "Production did not resume after paying households absorbed the stock surplus. Day " + run.State.Day +
            ", market bread " + run.State.Ports[Market].Inventory["bread"] + ", flour " + run.State.Ports[Market].Inventory["flour"] +
            ", portfolio " + string.Join(", ", run.State.Companies[factory.OwnerId].Npc!.Businesses.Select(b =>
                b.Kind + " " + b.Status + " " + b.ExpectedProfitPerDay)));
    }

    private static object Competition(ContentCatalog content)
    {
        var active = new Trace(Create(content, 1, recurringBread: true, firstReview: 7), content, Market, "bread");
        var control = new Trace(Create(content, 0, recurringBread: true), content, Market, "bread");
        foreach (var run in new[] { active, control })
        {
            run.World.ConfigureItinerary(Ship, new CargoItineraryPolicy("player_bread_route", new[]
            {
                new CargoItineraryStop(Source, new[] { new CargoItineraryCommand(CargoItineraryCommandKind.BuyFromMarket, "bread", Q(1)) }),
                new CargoItineraryStop(Market, new[] { new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "bread", Q(1)) })
            }), enabled: true);
            run.Advance(48);
        }
        Require(active.PlayerSales.Count >= 2 && control.PlayerSales.Count >= 2, "A: recurring player trade did not operate.");
        Require(control.State.Accounting.Companies[Player].OperatingSurplusAfterExpenses > 0, "A: player route was not profitable.");
        Require(active.Deliveries.Count > 0, "A: NPC did not independently supply the player’s destination.");
        var chosen = active.Reviews.FirstOrDefault(review => review.Decisions.Any(decision => decision.Selected &&
            decision.GoodId == "bread" && decision.Duration == NpcOpportunityDuration.Recurring && decision.DestinationPortId == Market));
        Require(chosen != null && active.PlayerSales.Any(sale => sale.Day < chosen.Day),
            "A: autonomous recurring route was not chosen after establishing the player route.");
        Require(active.Deliveries.Any(trade => trade.StockAfter > trade.StockBefore &&
            trade.BidAfter < trade.BidBefore), "A: NPC sales did not move the public market price and stock.");
        Require(active.PlayerSales.Sum(trade => trade.Payment) < control.PlayerSales.Sum(trade => trade.Payment),
            "A: delivered competition did not reduce player sales proceeds.");
        return new { Witness = "A", Active = active.Summary(), NoNpc = control.Summary() };
    }

    private static object InputSupply(ContentCatalog content)
    {
        var active = new Trace(Create(content, 1, recurringFlour: true, playerBakery: true), content, Customer, "flour");
        var control = new Trace(Create(content, 0, recurringFlour: true, playerBakery: true), content, Customer, "flour");
        foreach (var run in new[] { active, control })
        {
            ProcureFlour(run.World);
            run.Advance(36);
        }
        var batches = active.State.PrivateFacilities[CustomerSite].BatchesProduced;
        var controlBatches = control.State.PrivateFacilities[CustomerSite].BatchesProduced;
        Require(active.Deliveries.Count > 0 && batches > controlBatches, "B: NPC trade did not increase customer production.");
        Require(active.Deliveries.Sum(trade => trade.Payment - trade.MaterialBasis - trade.Fee) > 0,
            "B: delivered flour did not earn positive realized trading margin.");
        Require(active.ProductionBlockers.Contains(ScheduledProductionOutcome.InputShortage), "B: initial input shortages were absent.");
        return new { Witness = "B", Batches = batches, ControlBatches = controlBatches, Active = active.Summary(), NoNpc = control.Summary() };
    }

    private static object Construction(ContentCatalog content, int companies)
    {
        var witness = companies == 1 ? "C" : "D";
        var run = new Trace(Create(content, companies, structuralBread: true,
            marketFoodPopulationPerUnit: companies > 1 ? 20 : 1), content, Market, "bread");
        run.Advance(companies == 1 ? 42 : 12);
        var paidSites = run.Construction.Where(site => site.Outcome == ConstructionOutcome.Started && site.Cost > 0).ToArray();
        Require(paidSites.Length > 0, witness + ": no autonomous paid investment.");
        Require(run.PeakPendingSupply > 0, witness + ": paid foundations had no estimated forward supply.");
        if (companies == 1)
        {
            Require(run.State.PrivateFacilities.Values.Any(site => site.BatchesProduced > 0 && !site.IsStarterGrant),
                "C: paid factory never produced.");
            Require(run.State.Accounting.Companies.Values.Any(finance => finance.OwnerId != Player &&
                finance.ConsumedQuantities.Values.Any(quantity => quantity > 0) && finance.SalesRevenue > 0),
                "C: paid factory did not buy inputs and sell to a paying market.");
            Require(run.State.Ports[Market].City!.TotalRetailSpend > 0, "C: output never reached a paying household.");
        }
        else
        {
            Require(paidSites.Length == 1, "D: rival duplicated the first site during the observed structural window.");
            Require(run.Reservations.Count > 0 && run.SawReservationExpiry, "D: short-lived planning reservation was not observed expiring.");
            Require(run.Reviews.Select(row => row.CompanyId).Distinct().Count() == companies,
                "D: companies did not independently review their position.");
            var rival = run.Reviews.Where(row => row.CompanyId != paidSites[0].OwnerId && (row.PendingSupplyBefore > 0 || row.PendingSupplyAfter > 0)).ToArray();
            Require(rival.Any(row => row.Decisions.Any(decision =>
                decision.Kind == NpcOpportunityKind.NewProduction && decision.Reason.Contains("Reserved", StringComparison.Ordinal))),
                "D: rival did not encounter the same-interval reservation.");
            var preliminary = run.Reviews.Where(row => row.CompanyId != paidSites[0].OwnerId && row.Day < paidSites[0].OrderedDay)
                .SelectMany(row => row.Decisions).Where(decision => decision.Kind == NpcOpportunityKind.NewProduction)
                .Max(decision => decision.ProfitPerDay);
            Require(rival.Any(row => row.PendingSupplyBefore > 0 && row.Decisions.Any(decision =>
                decision.Kind == NpcOpportunityKind.NewProduction && decision.ProfitPerDay < preliminary &&
                !decision.Selected && !decision.Reason.Contains("Reserved", StringComparison.Ordinal))),
                "D: visible committed capacity did not reduce the rival’s expected profit after expiry.");
        }
        return new { Witness = witness, run.PeakPendingSupply, run.SawReservationExpiry, Run = run.Summary() };
    }

    private static object Withdrawal(ContentCatalog content)
    {
        var run = new Trace(Create(content, 1, ships: 2, recurringBread: true, recurringFlour: true, playerBakery: true,
            playerReserveCargo: 62, playerReserveGood: "flour", marketFoodPopulationPerUnit: 20,
            originFoodPopulationPerUnit: 30), content, Customer, "flour");
        ProcureFlour(run.World);
        var active = Array.Empty<NpcBusinessState>();
        for (var elapsed = 0; elapsed < 40; elapsed += 4)
        {
            run.Advance(4);
            if (!run.Deliveries.Any() || !run.AllDeliveries.Any(trade => trade.PortId == Market && trade.GoodId == "bread")) continue;
            active = run.State.Companies.Values.Single(company => company.Npc != null).Npc!.Businesses
                .Where(business => business.Status == NpcBusinessStatus.Active).ToArray();
            if (active.Length == 2) break;
        }
        var npc = run.State.Companies.Values.Single(company => company.Npc != null);
        var target = active.SingleOrDefault(business => business.DestinationPortId == Customer && business.GoodId == "flour");
        var other = active.SingleOrDefault(business => business.DestinationPortId == Market && business.GoodId == "bread");
        Require(target != null && other != null, "E: company did not first run two distinct businesses.");
        var closureDay = run.State.Day;
        run.World.ConfigureProduction(Player, CustomerSite, false, 0, ProductionPriority.Normal);
        run.World.ConfigureWarehouse(Player, Customer, new WarehousePolicy(0, Array.Empty<WarehouseCommodityRule>()), run.State);
        run.World.Depart(Ship, Customer);
        run.Advance(1);
        var clearanceSale = run.World.ExecuteTrade(Ship, Customer, new TradeCommand(TradeDirection.Sell, "flour", Q(62)))
            .Trades.Single().Trade;
        Require(clearanceSale.Outcome == TradeOutcome.Traded, "E: player clearance cargo never reached the market.");
        run.Advance(96);
        var portfolio = run.State.Companies[npc.Id].Npc!.Businesses;
        Require(!portfolio.Any(business => business.Id == target!.Id && business.Status == NpcBusinessStatus.Active),
            "E: declining input trade was never withdrawn or repurposed.");
        Require(run.AllDeliveries.Any(trade => trade.Day > closureDay && trade.CompanyId == npc.Id &&
            trade.PortId == Market && trade.GoodId == "bread" && trade.Quantity > 0),
            "E: surviving business did not continue delivering.");
        return new
        {
            Witness = "E", ClosureDay = closureDay, OriginalPortfolio = active,
            PlayerClearanceSale = new { clearanceSale.ExecutedQuantity, clearanceSale.ExecutedAmount, clearanceSale.MarketInventoryChange },
            Run = run.Summary()
        };
    }

    private static object TemporarySurplus(ContentCatalog content)
    {
        var run = new Trace(Create(content, 1, temporaryBread: true), content, Market, "bread");
        run.Advance(14);
        Require(run.Reviews.SelectMany(review => review.Decisions).Any(decision =>
            decision.Duration == NpcOpportunityDuration.Temporary && decision.SourcePortId == Source && decision.GoodId == "bread"),
            "F: finite stock without an output flow was not identified as temporary.");
        Require(run.Deliveries.Count > 0, "F: no limited commercial operation used the temporary surplus.");
        Require(run.Construction.Count == 0 && run.State.Economy!.ShipOrders.Count == 0,
            "F: temporary opportunity triggered permanent investment.");
        return new { Witness = "F", Run = run.Summary() };
    }

    private static object FinancialDistress(ContentCatalog content)
    {
        var run = new Trace(Create(content, 1, structuralBread: true, npcCash: 0), content, Market, "bread");
        run.Advance(42);
        var company = run.State.Companies.Values.Single(c => c.Npc != null);
        var finance = run.State.Accounting.Companies[company.Id];
        Require(run.Reviews.SelectMany(review => review.Decisions).Any(decision =>
            decision.Kind == NpcOpportunityKind.NewProduction && !decision.Selected &&
            decision.Reason.Contains("cash", StringComparison.OrdinalIgnoreCase)) &&
            finance.ConstructionExpenditure == 0 && finance.InventoryPurchases == 0 &&
            company.Cash == 0 && company.Npc!.ShipsOrdered == 0 && run.Construction.Count == 0 &&
            run.State.Economy!.MintedCurrency == 0, "G: a cash-constrained company expanded, or no decisions were exercised.");
        return new { Witness = "G", Run = run.Summary() };
    }

    private static object Continuation(ContentCatalog content)
    {
        var notes = new List<object>();
        var covered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var seed in new[] { 42, -42, 99 })
        {
            var world = RunScenario.Create(content, new RunIdentity(null, RunScenario.MerchantCharter, seed: seed,
                difficulty: RunDifficulty.SlowFoundations, model: SettlementModel.A));
            var cash = world.Snapshot().TotalCash;
            for (var day = 0; day < 120; day++)
            {
                var result = world.AdvanceDay();
                var state = result.After;
                var categories = SaveCategories(result).Where(category => !covered.Contains(category)).ToArray();
                if (categories.Length == 0 && day != 119) continue;
                foreach (var category in categories) covered.Add(category);
                var save = WorldSaveCodec.Save(world);
                var restored = WorldSaveCodec.Load(content, save);
                Require(save == WorldSaveCodec.Save(restored), "H: reload changed durable state.");
                while (restored.Snapshot().Day < state.Day + 3)
                {
                    world.AdvanceDay();
                    restored.AdvanceDay();
                    Require(WorldSaveCodec.Save(world) == WorldSaveCodec.Save(restored), "H: replay state diverged.");
                    Audit(world.Snapshot(), cash);
                    day++;
                }
                notes.Add(new { Seed = seed, state.Day, Categories = categories, ExactRoundTripAndThreeFurtherDays = true,
                    Fingerprint = RunDiagnosticReport.StateFingerprint(world.Snapshot()) });
            }
        }
        // Preserve the absence of organic entry in the ordinary campaign. Exercise the
        // pending-site boundary separately using the same paid company command as the planner.
        var ordinary = covered.OrderBy(s => s, StringComparer.Ordinal).ToArray();
        if (!covered.Contains("Construction"))
        {
            var json = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
            foreach (var id in new[] { "tools", "planks" })
                json["startingInventories"]![id] = new JObject { ["min"] = 10, ["max"] = 10 };
            var config = WorldGenerationConfiguration.Parse(json.ToString());
            var fixture = RunScenario.Create(content, new RunIdentity(null, RunScenario.MerchantCharter,
                seed: 42, difficulty: RunDifficulty.SlowFoundations, generationConfiguration: config, model: SettlementModel.A));
            var state = fixture.Snapshot();
            var firm = state.Companies.Values.Where(c => c.Npc != null).OrderByDescending(c => c.Cash).First();
            var site = state.IndustryBlueprints[ExpandingEconomyGeneration.LumberBlueprint];
            var order = fixture.ConstructFacility(firm.Id, site.EligiblePortIds[0], site.Id, "control_lumber", state);
            Require(SaveCategories(order).Contains("Construction"), "H: paid NPC control did not enter construction.");
            var saved = WorldSaveCodec.Save(fixture);
            var reload = WorldSaveCodec.Load(content, saved);
            Require(saved == WorldSaveCodec.Save(reload), "H: paid construction state differs.");
            for (int i = 0; i < 3; i++)
            {
                fixture.AdvanceDay();
                reload.AdvanceDay();
                Require(WorldSaveCodec.Save(fixture) == WorldSaveCodec.Save(reload), "H: paid construction replay differs.");
            }
            Require(reload.Snapshot().PrivateFacilities["control_lumber"].IsOperational, "H: paid facility did not complete.");
            notes.Add(new { Seed = 42, Day = 0, ControlledPaidOrder = true, Owner = firm.Id,
                Paid = order.After.Investments["control_lumber"].Payment, ExactRoundTripAndThreeFurtherDays = true });
            covered.Add("Construction");
        }
        Require(covered.SetEquals(new[] { "Planning", "Voyage", "Reassignment", "Construction", "Production", "Reservation" }),
            "H: missing save boundaries " + string.Join(", ", new[] { "Planning", "Voyage", "Reassignment", "Construction", "Production", "Reservation" }.Except(covered)));
        return new { Witness = "H", OrdinaryBoundaries = ordinary, CheckedBoundaries = covered.OrderBy(value => value, StringComparer.Ordinal).ToArray(), Checkpoints = notes };
    }

    private static IEnumerable<string> SaveCategories(RegionalResult result)
    {
        var state = result.After;
        var npcs = state.Companies.Values.Where(company => company.Npc != null).ToArray();
        if (npcs.Any(company => result.Before.Companies[company.Id].Npc!.NextReviewDay != company.Npc!.NextReviewDay)) yield return "Planning";
        if (state.Ships.Values.Any(ship => !ship.IsPlayer && ship.RemainingTravelDays > 0)) yield return "Voyage";
        if (npcs.Any(company => company.Npc!.Businesses.Any(business => business.Status == NpcBusinessStatus.Draining ||
            business.Status == NpcBusinessStatus.Positioning || business.ReplacementRoute != null))) yield return "Reassignment";
        if (state.PrivateFacilities.Values.Any(site => site.OwnerId != Player && !site.IsOperational)) yield return "Construction";
        if (result.PrivateProduction.Any(production => production.OwnerId != Player && production.Outcome == ScheduledProductionOutcome.Produced))
            yield return "Production";
        if (npcs.Any(company => company.Npc!.ReservationId != null)) yield return "Reservation";
    }

    private static void ProcureFlour(RegionalWorldState world)
    {
        world.ConfigureWarehouse(Player, Customer, new WarehousePolicy(M(40), new[]
        {
            new WarehouseCommodityRule("flour", true, Q(4), 0, false, 0, 0),
            new WarehouseCommodityRule("bread", false, 0, 0, true, 0, 0)
        }), world.Snapshot());
    }

    private static RegionalWorldState Create(ContentCatalog content, int npcCount, int ships = 1, bool recurringBread = false,
        bool recurringFlour = false, bool playerBakery = false, bool structuralBread = false,
        bool temporaryBread = false, int npcCash = 700, int firstReview = 0, NpcPersonality? personality = null,
        uint randomState = 0, bool equalDestinations = false, int playerReserveCargo = 0, bool remoteProduction = false,
        string playerReserveGood = "bread", int marketFoodPopulationPerUnit = 1, int originFoodPopulationPerUnit = 1)
    {
        content = content.ForBatchFixtures();
        var json = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        json["enforceProductionSeparation"] = false;
        var npc = json["npc"]!;
        npc["maximumShips"] = ships;
        npc["initialShips"] = ships;
        npc["maximumIndustries"] = 1;
        npc["cashReserve"] = 20;
        npc["planningStaggerDays"] = 0;
        npc["businessIntervalDays"] = npcCount == 2 ? 1 : 4;
        npc["reservationDays"] = npcCount == 2 ? 1 : 2;
        npc["investmentIntervalDays"] = 8;
        npc["shortObservationDays"] = 4;
        npc["mediumObservationDays"] = 8;
        npc["longObservationDays"] = 24;
        npc["commitmentDays"] = 8;
        npc["diagnosticLimit"] = 16;
        npc["minimumProfitPerDay"] = 1;
        npc["selectionBandPercent"] = equalDestinations ? 100 : 0;
        var configuration = WorldGenerationConfiguration.Parse(json.ToString());
        var identity = new RunIdentity(null, RunScenario.MerchantCharter, seed: 42,
            difficulty: RunDifficulty.SlowFoundations, generationConfiguration: configuration, model: SettlementModel.A);
        var producers = new List<ScheduledFacilityConfiguration>();
        if (recurringBread) producers.Add(new ScheduledFacilityConfiguration(new BuildingInstance("public_bakery", "bakery", "bake_bread"),
            1, outputStockLimit: Q(40), wagePerBatch: M(2)));
        if (recurringFlour)
        {
            producers.Add(new ScheduledFacilityConfiguration(new BuildingInstance("public_mill", "mill", "mill_flour"),
                1, outputStockLimit: Q(40), wagePerBatch: M(2)));
            if (recurringBread)
                producers.Add(new ScheduledFacilityConfiguration(new BuildingInstance("second_public_mill", "mill", "mill_flour"),
                    1, outputStockLimit: Q(40), wagePerBatch: M(2)));
        }
        var originBread = recurringBread || temporaryBread ? 18 : 0;
        var originStock = new Dictionary<string, int>
        {
            ["bread"] = Q(originBread), ["grain"] = Q(recurringFlour ? 220 : 0),
            ["flour"] = Q(remoteProduction ? 60 : recurringBread || recurringFlour ? 20 : 0),
            ["logs"] = Q(remoteProduction ? 60 : recurringBread ? 180 : 0)
        };
        var marketStock = new Dictionary<string, int>
        {
            ["bread"] = 0, ["flour"] = Q(structuralBread ? 60 : 0), ["logs"] = Q(structuralBread ? 60 : 0)
        };
        var ports = new[]
        {
            Port(content, Source, originStock, producers, breadReference: 10, flourReference: 12, foodRate: 1, foodInterval: 20, populationPerUnit: originFoodPopulationPerUnit),
            Port(content, Market, marketStock, Array.Empty<ScheduledFacilityConfiguration>(),
                breadReference: recurringBread || structuralBread || temporaryBread ? 63 : 12,
                flourReference: 12, foodRate: 1, foodInterval: 1, populationPerUnit: marketFoodPopulationPerUnit),
            Port(content, Customer, new Dictionary<string, int> { ["logs"] = Q(44) }, Array.Empty<ScheduledFacilityConfiguration>(),
                breadReference: equalDestinations ? 63 : 12, flourReference: playerBakery ? 52 : 12,
                foodRate: 1, foodInterval: equalDestinations ? 1 : 4)
        };
        var blueprint = new IndustryBlueprint(Bakery, "bakery", "bake_bread", M(34), 1, Q(18),
            new[] { remoteProduction ? Source : structuralBread || temporaryBread ? Market : Customer }, Q(9), M(2));
        var accounts = new List<CompanyConfiguration> { new CompanyConfiguration(Player, M(1800)) };
        var playerCargo = playerReserveCargo == 0 ? null : new Dictionary<string, int> { [playerReserveGood] = Q(playerReserveCargo) };
        var vessels = new List<RegionalShipConfiguration>
        {
            new RegionalShipConfiguration(new ShipConfiguration(Ship, Q(Math.Max(8, playerReserveCargo)), Source, playerCargo),
                Player, "Witness player", 0, 100,
                priority: 1000, isPlayer: true)
        };
        for (var index = 0; index < npcCount; index++)
        {
            var suffix = index.ToString(CultureInfo.InvariantCulture);
            var owner = "witness_company_" + suffix;
            accounts.Add(new CompanyConfiguration(owner, M(npcCash), new NpcCompanyState("Witness company " + suffix,
                NpcCompanyProfile.Diversified, Source, Customer, "planks", null, nextReviewDay: firstReview,
                personality: personality, nextStrategyDay: firstReview, randomState: randomState)));
            for (var vessel = 0; vessel < ships; vessel++)
                vessels.Add(new RegionalShipConfiguration(new ShipConfiguration("witness_ship_" + suffix + "_" + vessel, Q(4), Source),
                    owner, "Witness trader", 0, 100, priority: index));
        }
        var facilities = playerBakery ? new[] { new PrivateFacilityConfiguration(CustomerSite, Player, Customer, Bakery,
            new Dictionary<string, int> { ["logs"] = Q(8) }, provenance: "witness_fixture") } : Array.Empty<PrivateFacilityConfiguration>();
        return new RegionalWorldState(content, ports, new[] { new SeaRoute(Source, Market, 90), new SeaRoute(Source, Customer, 91) },
            vessels, companies: accounts, industryBlueprints: playerBakery || structuralBread || temporaryBread ? new[] { blueprint } : null,
            initialFacilities: facilities, difficulty: RunDifficulty.SlowFoundations, runIdentity: identity,
            economy: ExpandingEconomyConfiguration.CreateDefault(Customer, Source, Customer), circulation: new CirculationConfiguration());
    }

    private static RegionalPortConfiguration Port(ContentCatalog content, string id, IReadOnlyDictionary<string, int> stock,
        IReadOnlyList<ScheduledFacilityConfiguration> sites, long breadReference, long flourReference, int foodRate, int foodInterval, int populationPerUnit = 1)
    {
        var quotes = content.Goods.Select(good => good.Id switch
        {
            "bread" => new MarketQuote(good.Id, new InventoryPricing(InventoryPricingModel.Linear, breadReference, Q(10), 26, 1, 100, 1)),
            "flour" => new MarketQuote(good.Id, new InventoryPricing(InventoryPricingModel.Linear, flourReference, Q(10), 13, 1, 100, 1)),
            _ => new MarketQuote(good.Id, 3, 4)
        });
        return new RegionalPortConfiguration(new PortConfiguration(id, quotes, M(6500), sites.Select(site => site.Instance), stock),
            id, 0, 0, sites, new[] { new ConsumptionConfiguration("household_food", "bread", Q(foodRate), foodInterval,
                kind: ConsumptionKind.Essential, populationPerUnit: populationPerUnit, proportional: populationPerUnit > 1) }, settlement: new SettlementConfiguration(30, M(6000),
                    minimumPopulation: 30, maximumPopulation: 30, quantityScale: EconomicUnits.QuantityScale));
    }

    private static int Q(int units) => EconomicUnits.FromWhole(units);
    private static long M(int coins) => EconomicUnits.Coins(coins);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Audit(RegionalWorldSnapshot snapshot, BigInteger initialCash)
    {
        Require(snapshot.TotalCash == initialCash && snapshot.Economy!.MintedCurrency == 0, "Account conservation failed.");
        foreach (var company in snapshot.Accounting.Companies.Values)
        {
            Require(company.InventoryPurchases == company.CostOfGoodsSold + company.HeldInventoryCost +
                company.MintMaterialCost + company.ProjectMaterialCost, "FIFO basis did not reconcile.");
            Require(snapshot.Companies[company.OwnerId].Cash == company.InitialCash + company.SalesRevenue + company.MintReceipts +
                company.RewardReceipts - company.InventoryPurchases - company.ConstructionExpenditure - company.WagesPaid -
                company.FeesPaid - company.PublicCommissionExpenditure - company.ProjectExpenditure, "Company cash did not reconcile.");
            foreach (var good in company.HeldInventoryQuantities.Keys.Concat(company.PurchasedQuantities.Keys)
                .Concat(company.GrantedQuantities.Keys).Concat(company.ProducedQuantities.Keys).Distinct(StringComparer.Ordinal))
            {
                long Quantity(IReadOnlyDictionary<string, long> values) => values.TryGetValue(good, out var quantity) ? quantity : 0;
                Require(Quantity(company.GrantedQuantities) + Quantity(company.PurchasedQuantities) + Quantity(company.ProducedQuantities) -
                    Quantity(company.ConsumedQuantities) - Quantity(company.SoldQuantities) - Quantity(company.SurrenderedQuantities) ==
                    Quantity(company.HeldInventoryQuantities), "Company material did not reconcile.");
            }
        }
        foreach (var store in snapshot.Accounting.Stores.Values)
        {
            var inventory = store.StoreId.StartsWith("ship:", StringComparison.Ordinal)
                ? snapshot.Ships[store.StoreId[5..]].Cargo : snapshot.CompanyStockpiles[store.StoreId].Inventory;
            Require(inventory.All(good => good.Value == store.GetQuantity(good.Key)), "Physical store did not match FIFO.");
        }
    }

    private sealed record Sale(long Day, string CompanyId, string PortId, string GoodId, int Quantity, long Payment,
        long MaterialBasis, long Fee, int StockBefore, int StockAfter, long? BidBefore, long? BidAfter);

    private sealed record Review(long Day, string CompanyId, string Focus, long NextBusinessReview, long NextStrategyReview,
        decimal PendingSupplyBefore, decimal PendingSupplyAfter,
        IReadOnlyList<NpcOpportunityEvaluation> Decisions, IReadOnlyList<NpcBusinessState> Businesses);

    private sealed class Trace
    {
        private readonly ContentCatalog content;
        private readonly string port;
        private readonly string good;
        private readonly BigInteger cash;
        private readonly Dictionary<string, string?> activeReservations = new(StringComparer.Ordinal);
        private readonly List<object> marketCheckpoints = new();
        internal RegionalWorldState World { get; }
        internal RegionalWorldSnapshot State => World.Snapshot();
        internal List<Sale> AllDeliveries { get; } = new();
        internal List<Sale> Deliveries { get; } = new();
        internal List<Sale> PlayerSales { get; } = new();
        internal List<RegionalConstruction> Construction { get; } = new();
        internal List<Review> Reviews { get; } = new();
        internal List<object> Reservations { get; } = new();
        internal HashSet<ScheduledProductionOutcome> ProductionBlockers { get; } = new();
        internal decimal PeakPendingSupply { get; private set; }
        internal bool SawReservationExpiry { get; private set; }

        internal Trace(RegionalWorldState world, ContentCatalog content, string port, string good)
        {
            World = world;
            this.content = content.ForBatchFixtures();
            this.port = port;
            this.good = good;
            cash = State.TotalCash;
            marketCheckpoints.Add(MarketState(State));
        }

        internal void Advance(int days)
        {
            for (var index = 0; index < days; index++)
            {
                var result = World.AdvanceDay();
                var state = result.After;
                Audit(state, cash);
                var analysis = RegionalEconomicAnalysis.Build(state, content);
                var pending = analysis[port, good].PendingSupplyPerDay;
                PeakPendingSupply = Math.Max(PeakPendingSupply, pending);
                decimal? pendingBefore = null;
                foreach (var company in state.Companies.Values.Where(company => company.Npc != null))
                {
                    var npc = company.Npc!;
                    var before = result.Before.Companies[company.Id].Npc!;
                    if (before.NextReviewDay != npc.NextReviewDay)
                    {
                        pendingBefore ??= RegionalEconomicAnalysis.Build(result.Before, content)[port, good].PendingSupplyPerDay;
                        Reviews.Add(new Review(npc.LastReviewDay, company.Id, npc.Focus, npc.NextReviewDay, npc.NextStrategyDay,
                            pendingBefore.Value, pending, npc.Decisions, npc.Businesses));
                    }
                    if (!activeReservations.TryGetValue(company.Id, out var old) || old != npc.ReservationId)
                    {
                        if (npc.ReservationId != null)
                            Reservations.Add(new { state.Day, CompanyId = company.Id, npc.ReservationId, npc.ReservationUntilDay });
                        if (old != null && npc.ReservationId == null) SawReservationExpiry = true;
                        activeReservations[company.Id] = npc.ReservationId;
                    }
                }
                foreach (var trade in result.Trades.Where(trade => trade.Trade.Direction == TradeDirection.Sell && trade.Trade.Outcome == TradeOutcome.Traded))
                {
                    var execution = trade.Trade;
                    var quote = result.Before.Ports[trade.PortId].Quotes[execution.GoodId].Pricing;
                    var beforeStock = execution.MarketInventoryChange.Before;
                    var afterStock = execution.MarketInventoryChange.After;
                    var accountingEvent = result.EconomicEvents.First(entry => entry.Kind == EconomicEventKind.Sale &&
                        entry.SourceStoreId == "ship:" + trade.ShipId && entry.PortId == trade.PortId && entry.GoodId == execution.GoodId);
                    var sale = new Sale(state.Day, trade.OwnerId, trade.PortId, execution.GoodId,
                        execution.ExecutedQuantity, execution.ExecutedAmount, accountingEvent.AllocatedCost, execution.ServiceFee,
                        beforeStock, afterStock,
                        quote?.PriceAtEdge(TradeDirection.Sell, checked(beforeStock + 1)),
                        quote?.PriceAtEdge(TradeDirection.Sell, checked(afterStock + 1)));
                    if (trade.OwnerId != Player) AllDeliveries.Add(sale);
                    if (trade.PortId == port && execution.GoodId == good)
                    {
                        if (trade.OwnerId == Player) PlayerSales.Add(sale);
                        else Deliveries.Add(sale);
                    }
                }
                Construction.AddRange(result.Construction.Where(site => site.OwnerId != Player));
                foreach (var production in result.PrivateProduction.Where(production => production.FacilityId == CustomerSite &&
                    production.Outcome != ScheduledProductionOutcome.Produced && production.Outcome != ScheduledProductionOutcome.NotDue))
                    ProductionBlockers.Add(production.Outcome);
            }
            marketCheckpoints.Add(MarketState(State));
        }

        private object MarketState(RegionalWorldSnapshot state) => new
        {
            state.Day, PortId = port, GoodId = good,
            Observation = RegionalEconomicAnalysis.Build(state, content)[port, good]
        };

        internal object Summary() => new
        {
            State.Day,
            Markets = marketCheckpoints,
            PlayerSalesTotal = PlayerSales.Sum(sale => sale.Payment),
            PlayerSales = PlayerSales.Take(8).ToArray(),
            NpcDelivered = Deliveries.Sum(sale => (long)sale.Quantity),
            NpcDeliveries = Deliveries.Take(10).ToArray(),
            OtherNpcDeliveries = AllDeliveries.Where(sale => sale.PortId != port || sale.GoodId != good).Take(8).ToArray(),
            ProductionBlockers = ProductionBlockers.OrderBy(value => value).ToArray(),
            Construction, Reservations,
            Reviews = Reviews.Select(row => row with { Decisions = row.Decisions.Take(5).ToArray() }).ToArray(),
            Companies = State.Companies.Values.Select(company => new
            {
                company.Id, company.Cash, company.Npc?.Personality, Portfolio = company.Npc?.Businesses,
                ActualFinancials = State.Accounting.Companies[company.Id],
                Sites = State.PrivateFacilities.Values.Where(site => site.OwnerId == company.Id)
                    .Select(site => new { site.Id, site.PortId, site.BatchesProduced, site.WagesPaid, site.LastOutcome }).ToArray()
            }).ToArray(),
            MoneyAndMaterialReconciled = true
        };
    }
}
