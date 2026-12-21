using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SaltAndLedger.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace SaltAndLedger.UnityHost
{
    public sealed partial class ArchipelagoLabController
    {
        private static bool DeveloperDiagnosticsAvailable => Application.isEditor || Debug.isDebugBuild;
        private DropdownField adaptiveView;
        private DropdownField adaptiveCompany;
        private DropdownField adaptiveSort;
        private VisualElement adaptiveRows;
        private List<string> adaptiveCompanyIds;
        private RegionalWorldSnapshot adaptiveAnalyzedSnapshot;
        private RegionalEconomicAnalysis adaptiveAnalysis;

        private void BuildAdaptiveDiagnostics()
        {
            var screen = CreateScreen(ArchipelagoScreen.AdaptiveDiagnostics, "Economic diagnostics",
                "Developer view · committed observations, forecasts and the latest recorded company evaluations.");
            var filters = Panel(screen, null, "run-actions row");
            adaptiveView = new DropdownField("View", new List<string> { "Company", "Regional markets", "Opportunity reviews" }, 0)
                { name = "adaptiveView" };
            adaptiveCompany = new DropdownField { name = "adaptiveCompany", label = "Company" };
            adaptiveSort = new DropdownField("Order by", new List<string> { "Town", "Commodity", "Largest gap" }, 0)
                { name = "adaptiveSort" };
            foreach (var filter in new[] { adaptiveView, adaptiveCompany, adaptiveSort })
            {
                filters.Add(filter);
                filter.RegisterValueChangedCallback(_ => RefreshAdaptiveDiagnostics());
            }

            var scroll = new ScrollView { name = "adaptiveDiagnosticsScroll" };
            scroll.AddToClassList("run-content-scroll");
            screen.Add(scroll);
            adaptiveRows = Panel(scroll, "adaptiveDiagnosticsRows", "");
            var actions = Panel(screen, null, "run-actions row");
            Button(actions, "adaptiveBackButton", "Back", () => ShowScreen(secondaryParent));
            Button(actions, "adaptiveNextDayButton", "Advance one day", () => Run(Session.StepForDiagnostics));
            AddDiagnosticExport(actions, "adaptiveExportButton");
        }

        private void RefreshAdaptiveDiagnostics()
        {
            var snapshot = Session.Snapshot;
            var companies = snapshot.Companies.Values.Where(c => c.Npc != null).ToArray();
            var ids = companies.Select(c => c.Id).ToList();
            if (adaptiveCompanyIds == null || !adaptiveCompanyIds.SequenceEqual(ids))
            {
                var previous = adaptiveCompanyIds?.ElementAtOrDefault(adaptiveCompany.index);
                adaptiveCompanyIds = ids;
                adaptiveCompany.choices = companies.Length == 0 ? new List<string> { "No NPC companies" } :
                    companies.Select(c => c.Name + " (" + c.Id + ")").ToList();
                adaptiveCompany.SetValueWithoutNotify(adaptiveCompany.choices[Math.Max(0, ids.IndexOf(previous))]);
            }
            adaptiveRows.Clear();
            Element<Button>("adaptiveNextDayButton").SetEnabled(!Session.IsChallengeEnded);
            adaptiveCompany.style.display = adaptiveView.index == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            adaptiveSort.style.display = adaptiveView.index == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            var opportunityView = adaptiveView.index == 2;
            if ((adaptiveSort.choices.Count == 4) != opportunityView)
            {
                var selected = Math.Max(0, adaptiveSort.index);
                adaptiveSort.choices = opportunityView ? new List<string> { "Town", "Commodity", "Expected profit", "Type" } :
                    new List<string> { "Town", "Commodity", "Largest gap" };
                adaptiveSort.SetValueWithoutNotify(adaptiveSort.choices[selected < adaptiveSort.choices.Count ? selected : 0]);
            }
            if (adaptiveView.index == 1)
                ShowAdaptiveMarkets(snapshot);
            else if (adaptiveView.index == 2)
                ShowOpportunityReviews(snapshot);
            else if (companies.Length > 0)
                ShowAdaptiveCompany(snapshot, ids[Math.Max(0, adaptiveCompany.index)]);
            else
                Text(adaptiveRows, null, "This world contains no NPC companies.", "run-copy");
        }

        private void ShowAdaptiveCompany(RegionalWorldSnapshot snapshot, string owner)
        {
            var company = snapshot.Companies[owner];
            var plan = company.Npc;
            var financials = snapshot.Accounting.Companies[owner];
            var value = snapshot.CompanyValue(owner);
            Text(adaptiveRows, null, company.Name + " · " + plan.Profile + " starting preference · day " + snapshot.Day, "run-heading");
            Text(adaptiveRows, null, "Cash " + Money(company.Cash) + " · operating reserve " +
                Money(plan.OperatingReserve(snapshot.RunIdentity.GenerationConfiguration.Npc)) + " · reference capital " + Money(value.Total) +
                " · pending capital " + Money(value.PendingCapital) + "\nLifetime receipts " + Money(financials.SalesRevenue) +
                " · after-expense operating surplus " + Money(financials.OperatingSurplusAfterExpenses), "run-copy");
            Text(adaptiveRows, null, "Personality · " + PersonalityText(plan.Personality) +
                "\nCurrent focus · " + plan.Focus + "\nNext strategic review day " + plan.NextStrategyDay +
                " · next business review day " + plan.NextReviewDay +
                "\nLatest review day " + plan.LastReviewDay + " · " + plan.LastInvestment, "run-copy");
            Text(adaptiveRows, null, CompanyInspection(owner), "run-copy");
            if (plan.ReservationId != null && plan.ReservationUntilDay > snapshot.Day)
                Text(adaptiveRows, null, "Reservation " + plan.ReservationId + " expires on day " + plan.ReservationUntilDay, "run-copy");
            foreach (var business in plan.Businesses)
            {
                var card = Panel(adaptiveRows, null, "run-card");
                Text(card, null, business.Kind + " · " + Session.Content.GetGood(business.GoodId).Name +
                    " · " + business.Status, "run-heading");
                var performance = "Expected " + CoinsPerDay(business.ExpectedProfitPerDay) + " · observed " +
                    CoinsPerDay(business.ObservedProfitPerDay) + " · cumulative realized " + Money(business.RealizedProfit) +
                    (business.LinkedFacilityId == null ? "" : " · manufacturing sales recorded at " + business.LinkedFacilityId);
                Text(card, null, business.AssetId + " · " + PortName(business.SourcePortId) +
                    (business.DestinationPortId == business.SourcePortId ? "" : " → " + PortName(business.DestinationPortId)) +
                    " · started day " + business.StartedDay + " · review day " + business.ReviewDay +
                    "\n" + performance, "run-copy");
                if (business.Route != null) AddRouteForecast(card, business.Route);
                if (business.ReplacementRoute != null)
                {
                    Text(card, null, "Change queued until the ship can transition safely", "run-heading");
                    AddRouteForecast(card, business.ReplacementRoute);
                }
                if (business.CargoBlockedSinceDay.HasValue)
                    Text(card, null, "Retained cargo since day " + business.CargoBlockedSinceDay.Value, "run-copy");
                if (snapshot.Ships.TryGetValue(business.AssetId, out var ship))
                    Text(card, null, DecisionText(Session.DecisionFor(ship.Id)), "run-copy");
                if (snapshot.PrivateFacilities.TryGetValue(business.AssetId, out var facility))
                    Text(card, null, ArchipelagoLabSession.FacilityStatus(facility.LastOutcome) +
                        " · rate " + facility.OperatingRate + "% · next production day " + facility.NextProductionDay, "run-copy");
            }
            Text(adaptiveRows, null, "Latest opportunity evaluations", "run-heading");
            if (plan.Decisions.Count == 0) Text(adaptiveRows, null, "No evaluations are recorded yet.", "run-copy");
            foreach (var evaluation in plan.Decisions) AddOpportunityEvaluation(company.Name, evaluation);
        }

        private void ShowAdaptiveMarkets(RegionalWorldSnapshot snapshot)
        {
            if (!ReferenceEquals(adaptiveAnalyzedSnapshot, snapshot))
            {
                adaptiveAnalysis = RegionalEconomicAnalysis.Build(snapshot, Session.Content);
                adaptiveAnalyzedSnapshot = snapshot;
            }
            var rows = adaptiveSort.index == 1 ? adaptiveAnalysis.Markets.OrderBy(m => m.GoodId, StringComparer.Ordinal).ThenBy(m => m.PortId, StringComparer.Ordinal) :
                adaptiveSort.index == 2 ? adaptiveAnalysis.Markets.OrderByDescending(m => m.ForecastShortagePerDay).ThenBy(m => m.PortId, StringComparer.Ordinal) :
                adaptiveAnalysis.Markets.OrderBy(m => m.PortId, StringComparer.Ordinal).ThenBy(m => m.GoodId, StringComparer.Ordinal);
            var pending = snapshot.PrivateFacilities.Values.Where(f => f.ConstructionStatus == FacilityConstructionStatus.UnderConstruction);
            foreach (var site in pending)
                Text(adaptiveRows, null, "Pending " + Session.Content.GetBuilding(site.Blueprint.BuildingId).Name + " at " + PortName(site.PortId) +
                    " · " + snapshot.Companies[site.OwnerId].Name + " · completes day " + site.ConstructionCompletionDay, "run-copy");
            foreach (var order in snapshot.Economy.ShipOrders)
                Text(adaptiveRows, null, "Pending ship at " + PortName(order.PortId) + " · " + snapshot.Companies[order.OwnerId].Name +
                    " · completes day " + order.CompletionDay, "run-copy");
            foreach (var row in rows)
            {
                var card = Panel(adaptiveRows, null, "run-card");
                Text(card, null, PortName(row.PortId) + " · " + Session.Content.GetGood(row.GoodId).Name, "run-heading");
                Text(card, null, (UsesLocalDemand ? OfferText(UnitOffer(snapshot, row.PortId, row.GoodId), true) + " · ship estimate\n" : "") +
                    "Stock " + Q(row.MarketStock) + " · theoretical bid per good " + DiagnosticUnitPrice(row.Bid) +
                    " · ask per good " + DiagnosticUnitPrice(row.Ask) + " · " + TownAccount + " " + Money(row.MarketCash) +
                    " · household cash " + Money(row.HouseholdCash) +
                    "\nPotential demand " + GoodsPerDay(row.PotentialDemandPerDay) + " · effective " + GoodsPerDay(row.EffectiveDemandPerDay) +
                    " · observed consumption " + GoodsPerDay(row.ActualDemandPerDay) + " · unserved " + GoodsPerDay(row.UnservedDemandPerDay) +
                    "\nHousehold " + GoodsPerDay(row.HouseholdDemandPerDay) + " · industrial " + GoodsPerDay(row.IndustrialDemandPerDay) +
                    " · institutional " + GoodsPerDay(row.InstitutionalDemandPerDay) +
                    "\nObserved production " + GoodsPerDay(row.ActualProductionPerDay) + " · sustainable " + GoodsPerDay(row.SustainableSupplyPerDay) +
                    " · pending " + GoodsPerDay(row.PendingSupplyPerDay) +
                    "\nForecast market supply " + GoodsPerDay(row.ExpectedMarketSupplyPerDay) + " · committed arrivals " +
                    GoodsPerDay(row.CommittedInboundPerDay) + " · shortage " +
                    GoodsPerDay(row.ForecastShortagePerDay) + " · surplus " + GoodsPerDay(row.ForecastSurplusPerDay), "run-copy");
                foreach (var window in new[] { row.Short, row.Medium, row.Long })
                {
                    Text(card, null, window.Days + " observed days · mean stock " + DiagnosticQuantity(window.AverageStock) +
                        " · mean bid per good " + DiagnosticUnitPrice(window.AverageBid) +
                        " · mean ask per good " + DiagnosticUnitPrice(window.AverageAsk) +
                        " · bought " + GoodsPerDay(window.PurchasesPerDay) + " · sold " + GoodsPerDay(window.SalesPerDay) +
                        " · delivered " + GoodsPerDay(window.DeliveredPerDay) + "\nInput/payroll/storage failures " +
                        window.InputFailures + "/" + window.PayrollFailures + "/" + window.StorageFailures, "run-footnote");
                }
            }
        }

        private void ShowOpportunityReviews(RegionalWorldSnapshot snapshot)
        {
            var planOwners = snapshot.Companies.Values.Where(c => c.Npc != null).ToArray();
            foreach (var company in planOwners)
            {
                var businesses = company.Npc.Businesses.Where(b => b.Status != NpcBusinessStatus.Suspended).ToArray();
                if (businesses.Length == 0) continue;
                Text(adaptiveRows, null, company.Name + " · " + string.Join(" · ", businesses.Select(b =>
                    Session.Content.GetGood(b.GoodId).Name + " at " + PortName(b.DestinationPortId) + " (" + b.Status + ")")), "run-copy");
            }
            foreach (var company in planOwners.Where(c => c.Npc.ReservationId != null && c.Npc.ReservationUntilDay > snapshot.Day))
                Text(adaptiveRows, null, company.Name + " reserved " + company.Npc.ReservationId +
                    " through day " + company.Npc.ReservationUntilDay, "run-copy");
            var decisions = planOwners.SelectMany(c => c.Npc.Decisions.Select(d => (Company: c.Name, Decision: d)));
            var ordered = adaptiveSort.index == 1 ? decisions.OrderBy(row => row.Decision.GoodId, StringComparer.Ordinal) :
                adaptiveSort.index == 2 ? decisions.OrderByDescending(row => row.Decision.ProfitPerDay) :
                adaptiveSort.index == 3 ? decisions.OrderBy(row => row.Decision.Kind) :
                decisions.OrderBy(row => row.Decision.DestinationPortId, StringComparer.Ordinal);
            if (!ordered.Any()) Text(adaptiveRows, null, "No company evaluations are recorded yet.", "run-copy");
            foreach (var row in ordered.ThenBy(row => row.Decision.Id, StringComparer.Ordinal).ThenBy(row => row.Company, StringComparer.Ordinal))
                AddOpportunityEvaluation(row.Company, row.Decision);
        }

        private void AddOpportunityEvaluation(string company, NpcOpportunityEvaluation evaluation)
        {
            var card = Panel(adaptiveRows, null, "run-card");
            Text(card, null, company + " · " + evaluation.Kind + " · " + evaluation.Duration +
                (evaluation.Selected ? " · selected" : ""), "run-heading");
            Text(card, null, Session.Content.GetGood(evaluation.GoodId).Name + " · " + PortName(evaluation.SourcePortId) +
                (evaluation.SourcePortId == evaluation.DestinationPortId ? "" : " → " + PortName(evaluation.DestinationPortId)) +
                " · " + evaluation.Reason +
                "\nExpected " + CoinsPerDay(evaluation.ProfitPerDay) + " · capital " + DiagnosticMoney(evaluation.Investment) +
                " · payback " + (evaluation.PaybackDays == long.MaxValue ? "unavailable" : evaluation.PaybackDays + " days") +
                "\nScore " + evaluation.Score + " · profit " +
                evaluation.ProfitScore + " · return " + evaluation.ReturnScore + " · reliability " + evaluation.ReliabilityScore +
                " · preference " + evaluation.PreferenceScore, "run-copy");
            if (evaluation.CommittedUntilDay.HasValue)
                Text(card, null, "Ship " + evaluation.ShipId + " · current contribution " + CoinsPerDay(evaluation.CurrentContributionPerDay) +
                    " · switching cost " + Money(evaluation.SwitchingCost) + " · minimum improvement " +
                    CoinsPerDay(evaluation.MinimumImprovementPerDay) + " · commitment through day " + evaluation.CommittedUntilDay.Value, "run-copy");
            if (evaluation.Route != null) AddRouteForecast(card, evaluation.Route);
        }

        private void AddRouteForecast(VisualElement card, NpcRoutePlan route)
        {
            Text(card, null, string.Join(" → ", route.Stops.Select(PortName)) + " → " + PortName(route.Stops[0]) +
                " · " + route.CycleDays + " days per cycle · positioning " + route.PositioningDays + " days" +
                "\nPeak cargo " + Q(route.PeakCargo) + " · working capital " + Money(route.WorkingCapital) +
                " · expected " + CoinsPerDay(route.ProfitPerDay) + "\nPer cycle direct margin " + Money(route.TradingMargin) +
                " · industrial contribution " + Money(route.IndustrialContribution), "run-copy");
            foreach (var leg in route.Legs)
                Text(card, null, PortName(leg.Origin) + " (" + leg.Source + ") → " + PortName(leg.Destination) + " (" + leg.Target +
                    ") · " + Q(leg.Quantity) + " " + Session.Content.GetGood(leg.GoodId).Name + " · buy " + Money(leg.PurchaseCost) +
                    " · net sale " + Money(leg.NetSale) + " · industrial contribution " + Money(leg.IndustrialContribution) +
                    (leg.SourceFacilityId == null ? "" : " · source " + leg.SourceFacilityId) +
                    (leg.DestinationFacilityId == null ? "" : " · customer " + leg.DestinationFacilityId), "run-footnote");
        }

        private static string DiagnosticRate(decimal value, int scale) => (value / scale).ToString("0.####", CultureInfo.InvariantCulture);
        private static string PersonalityText(NpcPersonality traits) => "Risk tolerance " + traits.RiskTolerance +
            " · liquidity preference " + traits.LiquidityPreference + " · adaptability " + traits.Adaptability + " · exploration " + traits.Exploration;
        private string DiagnosticMoney(decimal? value) => value.HasValue ? DiagnosticRate(value.Value, Session.Snapshot.MoneyScale) : "—";
        private string DiagnosticUnitPrice(decimal? unitPrice) => DiagnosticMoney(unitPrice * Session.Snapshot.QuantityScale);
        private string DiagnosticQuantity(decimal value) => DiagnosticRate(value, Session.Snapshot.QuantityScale);
        private string GoodsPerDay(decimal value) => DiagnosticQuantity(value) + " goods/day";
        private string CoinsPerDay(decimal value) => DiagnosticMoney(value) + " coins/day";
    }
}
