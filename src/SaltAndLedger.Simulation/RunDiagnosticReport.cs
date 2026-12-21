using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace SaltAndLedger.Simulation
{
    /// <summary>Read-only, bounded diagnostics over a committed snapshot. The host owns export paths.</summary>
    public static class RunDiagnosticReport
    {
        public const int FormatVersion = 2;
        public const int MaximumRecentEvents = 100;
        public const int MaximumEventCharacters = 1000;
        public const int MaximumReportCharacters = 4 * 1024 * 1024;

        public static string StateFingerprint(RegionalWorldSnapshot snapshot) =>
            WorldSaveCodec.Fingerprint(snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

        public static string Create(ContentCatalog content, RegionalWorldSnapshot snapshot,
            IEnumerable<string>? recentEvents = null)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (snapshot.Economy != null) content = content.ForExpandingEconomy();
            var events = (recentEvents ?? Array.Empty<string>()).Take(MaximumRecentEvents + 1).ToArray();
            var settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                Culture = CultureInfo.InvariantCulture,
                Converters = { new StringEnumConverter() }
            };
            var localIncome = snapshot.Ports.Values.Aggregate(BigInteger.Zero, (sum, p) => sum + p.Flows.LocalIncome);
            var text = JsonConvert.SerializeObject(new
            {
                FormatVersion,
                Purpose = "Diagnostic snapshot, not an import format. Use the companion raw save to restore this run.",
                FullStateFingerprint = StateFingerprint(snapshot),
                Units = new
                {
                    GoodsSubunitsPerUnit = snapshot.QuantityScale,
                    CurrencySubunitsPerCoin = snapshot.MoneyScale,
                    Note = "Committed quantities and accounts are exact raw integers. Marginal prices describe the next inventory edge. Exact order amounts use authoritative bulk previews. Company Value is a reference valuation."
                },
                Identity = snapshot.RunIdentity,
                snapshot.Day,
                snapshot.Revision,
                Status = snapshot.Challenge?.Status.ToString() ?? "Sandbox",
                Objectives = new
                {
                    Challenge = snapshot.Challenge,
                    Commission = snapshot.RunIdentity?.Commission == null ? null : GrandCommission.Progress(snapshot)
                },
                Accounts = new
                {
                    RegionalCash = snapshot.RegionalCash.ToString(CultureInfo.InvariantCulture),
                    AllAccountCash = snapshot.TotalCash.ToString(CultureInfo.InvariantCulture),
                    Settlement = snapshot.Model.ToString(),
                    NetMarketAndPayrollIssuance = (snapshot.NetIssuance - localIncome).ToString(CultureInfo.InvariantCulture),
                    LocalIncome = localIncome.ToString(CultureInfo.InvariantCulture),
                    NetIssuance = snapshot.NetIssuance.ToString(CultureInfo.InvariantCulture),
                    IncomePerResident = snapshot.RunIdentity?.LocalIncomeRate ?? 0,
                    Note = "Company accounts include NPCs once. Ship cash is a compatibility projection and is deliberately excluded from account totals.",
                    Companies = snapshot.Companies.Values.Select(c => new
                    {
                        c.Id, c.Cash,
                        IsPlayer = snapshot.Ships.Values.Any(s => s.OwnerId == c.Id && s.IsPlayer),
                        ReferenceValue = snapshot.Economy == null ? null : snapshot.CompanyValue(c.Id),
                        Financials = snapshot.Accounting.Companies[c.Id]
                    }).ToArray(),
                    Towns = snapshot.Ports.Values.Select(p => new { p.Id, p.Name, p.MarketCash,
                        BalancePurpose = snapshot.Model == SettlementModel.C ? "Civic" : "Market", p.Flows, HouseholdCash = p.City?.HouseholdCash }).ToArray(),
                    PublicTreasury = snapshot.Economy?.TreasuryCash,
                    ExternalAuthority = snapshot.Economy?.ExternalCash,
                    ExternalContractReservations = snapshot.Opportunities?.ReservedCash,
                    MintedCurrency = snapshot.Economy?.MintedCurrency,
                    ExternalNetInflow = snapshot.Economy?.ExternalNetInflow
                },
                Towns = snapshot.Ports.Values.Select(p => new
                {
                    p.Id, p.Name, p.Role, p.Inventory, p.City,
                    Households = snapshot.Towns.TryGetValue(p.Id, out var day) ? new
                    {
                        day.LocalIncome, Wages = day.Window.LastOrDefault()?.Pay ?? 0,
                        day.Wealth, WagesOnlyWealth = snapshot.RunIdentity?.LocalIncomeRate > 0 ? day.WagesOnlyWealth : day.Wealth,
                        Note = "Wages-only wealth uses the same observed trajectory, including savings and coverage."
                    } : null,
                    Consumption = p.Consumption,
                    Prices = p.Quotes.OrderBy(q => q.Key, StringComparer.Ordinal).Select(q => new
                    {
                        GoodId = q.Key,
                        CurrentMarginal = snapshot.GetMarketQuote(p.Id, q.Key),
                        Model = q.Value.Pricing,
                        TargetStock = q.Value.Pricing?.TargetStock,
                        Demand = snapshot.Model == SettlementModel.C ? snapshot.PurchaseDemandAt(p.Id, q.Key) : (PurchaseDemand?)null,
                        Detail = "A marginal bid does not guarantee a buyer. Use an exact trade preview for current volume, prices and fees."
                    }).ToArray(),
                    PublicFacilities = p.Facilities.Select(f => new
                    {
                        f.Configuration, f.Enabled, f.NextDueDay, f.LastOutcome,
                        EmployerCash = snapshot.Model == SettlementModel.C ? (long?)null : p.MarketCash,
                        Inputs = RecipeInputs(content, f.Configuration.Instance.RecipeId, p.Inventory, snapshot.QuantityScale),
                        Outputs = RecipeOutputs(content, f.Configuration.Instance.RecipeId, p.Inventory, snapshot.QuantityScale)
                    }).ToArray()
                }).ToArray(),
                CompanyStockpiles = snapshot.CompanyStockpiles.Values,
                LegacyFacilityStores = snapshot.UsesPooledCompanyStorage ? Array.Empty<object>() : snapshot.PrivateFacilities.Values.Select(f =>
                    (object)new { StoreId = "facility:" + f.Id, f.OwnerId, f.PortId, f.Capacity, f.StoredUnits, f.Inventory }).ToArray(),
                FifoStores = snapshot.Accounting.Stores.Values.Select(s => new
                {
                    s.StoreId, s.OwnerId, s.TotalUnits, s.TotalCostBasis,
                    Goods = s.Goods.Values.Select(g => new { g.GoodId, g.Quantity, g.CostBasis, OpenLotCount = g.Lots.Count }).ToArray()
                }).ToArray(),
                FifoNote = "Each physical company store appears once. Totals summarize open FIFO lots; exact provenance and intervals are retained in the companion raw save. Material basis excludes wages.",
                Ships = snapshot.Ships.Values.Select(s => new
                {
                    s.Id, s.Name, s.OwnerId, s.IsPlayer, s.CargoCapacity, s.CargoUnits, s.Cargo,
                    s.DockedPortId, s.OriginPortId, s.DestinationPortId, s.RemainingTravelDays, s.VoyageDurationDays,
                    s.AutomationEnabled, s.Policy, s.IndustrialPolicy, s.IndustrialStage,
                    s.Itinerary, s.ItineraryProgress,
                    AutomationDecision = s.AutomationEnabled ? RouteStatus(snapshot, s.Id) : null
                }).ToArray(),
                Facilities = snapshot.PrivateFacilities.Values.Select(f =>
                {
                    var store = snapshot.GetFacilityStorage(f.Id);
                    return new
                    {
                        f.Id, f.OwnerId, f.PortId, f.Blueprint, StorageId = store.Id,
                        f.ConstructionStatus, f.ConstructionCompletionDay, f.FirstProductionDay,
                        f.Enabled, f.OperatingRate, f.Priority, f.ProductionCredit, f.NextProductionDay, f.LastOutcome,
                        PreviewOutcome = snapshot.PreviewFacilityProduction(f.Id, content),
                        EffectiveOutputStockLimit = snapshot.FacilityOutputStockLimit(f.Id),
                        f.BatchesProduced, f.WagesPaid, EmployerCash = snapshot.Companies[f.OwnerId].Cash,
                        PayrollAvailableNow = snapshot.Companies[f.OwnerId].Cash >= f.Blueprint.WagePerBatch,
                        Inputs = RecipeInputs(content, f.Blueprint.RecipeId, store.Inventory, snapshot.QuantityScale),
                        Outputs = RecipeOutputs(content, f.Blueprint.RecipeId, store.Inventory, snapshot.QuantityScale),
                        StorageFree = store.Capacity - store.StoredUnits,
                        f.ConsumedQuantities, f.ProducedQuantities,
                        StatusNote = "LastOutcome is the committed production outcome. Input quantities and payroll availability describe this snapshot, not a reservation or a promise about the next daily phase."
                    };
                }).ToArray(),
                PublicDevelopment = snapshot.Economy,
                Opportunities = snapshot.Opportunities,
                AdaptiveEconomy = AdaptiveEconomy(content, snapshot),
                SeaRoutes = snapshot.Routes,
                RecentHistory = new
                {
                    IsPartial = true,
                    Note = "Bounded host activity only; not a complete historical ledger. No events are invented for omitted history or a newly loaded session.",
                    MaximumRecentEvents,
                    Truncated = events.Length > MaximumRecentEvents || events.Any(e => e != null && e.Length > MaximumEventCharacters),
                    Events = events.Take(MaximumRecentEvents).Select(e => e == null ? "" : e.Length <= MaximumEventCharacters ? e : e.Substring(0, MaximumEventCharacters) + " [truncated]").ToArray()
                }
            }, settings);
            if (text.Length > MaximumReportCharacters)
                throw new WorldSaveException("The diagnostic report exceeds the supported size.");
            return text;
        }

        private static object? AdaptiveEconomy(ContentCatalog content, RegionalWorldSnapshot snapshot)
        {
            if (snapshot.Economy == null || snapshot.RunIdentity == null) return null;
            var configuration = snapshot.RunIdentity.GenerationConfiguration.Npc;
            var analysis = RegionalEconomicAnalysis.Build(snapshot, content);
            return new
            {
                Measurement = "Market stocks, prices and accounting are observed. Demand, supply and candidate profit forecasts are estimates in subunits per simulated day. Observed windows prorate partial four-day buckets. Review records describe their review day. PaybackDays equal to Int64.MaxValue means no payback estimate. Route trade and industrial contributions are forecasts per cycle. Internal transfers earn no direct margin. Executed manufactured sales contribute to the facility.",
                Markets = analysis.Markets,
                PendingFacilities = snapshot.PrivateFacilities.Values
                    .Where(f => f.ConstructionStatus == FacilityConstructionStatus.UnderConstruction)
                    .Select(f => new { f.Id, f.OwnerId, f.PortId, f.Blueprint, f.ConstructionCompletionDay, f.FirstProductionDay }),
                PendingVessels = snapshot.Economy.ShipOrders,
                Companies = snapshot.Companies.Values.Where(c => c.Npc != null).Select(c =>
                {
                    var plan = c.Npc!;
                    return new
                    {
                        c.Id, c.Name, c.Cash, StartingPreference = plan.Profile,
                        OperatingReserve = plan.OperatingReserve(configuration),
                        plan.Personality, plan.Focus, plan.NextStrategyDay, plan.NextReviewDay, plan.LastReviewDay,
                        plan.Businesses, plan.Decisions, plan.LastInvestment,
                        Reservation = plan.ReservationId != null && plan.ReservationUntilDay > snapshot.Day
                            ? new { plan.ReservationId, plan.ReservationUntilDay } : null,
                        Vessels = snapshot.Ships.Values.Where(s => s.OwnerId == c.Id).Select(s => new
                        {
                            s.Id, s.DockedPortId, s.DestinationPortId, s.RemainingTravelDays, s.Cargo, s.Itinerary, s.ItineraryProgress,
                            Status = RouteStatus(snapshot, s.Id)
                        }),
                        Sites = snapshot.PrivateFacilities.Values.Where(f => f.OwnerId == c.Id).Select(f => f.Id),
                        Warehouses = snapshot.CompanyStockpiles.Values.Where(w => w.OwnerId == c.Id).Select(w => new
                        {
                            w.Id, w.PortId, w.Inventory, w.Policy,
                            InternalFreightPerDay = w.Inventory.Keys.Select(g => new { GoodId = g, Rate = analysis.InternalDeliveries(c.Id, w.PortId, g) })
                                .Where(g => g.Rate > 0)
                        })
                    };
                })
            };
        }

        private static object[] RecipeInputs(ContentCatalog content, string recipeId,
            IReadOnlyDictionary<string, int> inventory, int scale) => content.GetRecipe(recipeId).Inputs.Select(input =>
            (object)new { input.GoodId, RequiredForBatch = checked(input.Units(scale)), Available = inventory[input.GoodId],
                EnoughNow = inventory[input.GoodId] >= checked(input.Units(scale)) }).ToArray();

        private static object RouteStatus(RegionalWorldSnapshot snapshot, string shipId)
        {
            var decision = RegionalAutomation.Evaluate(snapshot, shipId);
            return new { decision.Action, decision.Stage, decision.Reason, decision.SelectedQuantity, decision.Preview };
        }

        private static object[] RecipeOutputs(ContentCatalog content, string recipeId,
            IReadOnlyDictionary<string, int> inventory, int scale) => content.GetRecipe(recipeId).Outputs.Select(output =>
            (object)new { output.GoodId, PerBatch = checked(output.Units(scale)), CurrentlyStored = inventory[output.GoodId] }).ToArray();
    }
}
