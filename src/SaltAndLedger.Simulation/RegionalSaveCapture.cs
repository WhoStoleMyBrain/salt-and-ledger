using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        internal ContentCatalog SaveContent => content;

        internal RegionalSaveData CaptureSave()
        {
            if (mutating) throw new InvalidOperationException("Cannot save during a regional operation.");
            var identity = state.RunIdentity ?? throw new InvalidOperationException("A save needs a run identity.");
            return new RegionalSaveData
            {
                Identity = new RegionalSaveIdentity { ChallengeId = identity.ChallengeId, CharterId = identity.CharterId,
                    WorldMode = identity.WorldMode, Seed = identity.Seed, GeneratorVersion = identity.GeneratorVersion,
                    Difficulty = identity.Difficulty, PricingMode = identity.LivingPricingMode,
                    ContentVersion = identity.ContentVersion, ValuationVersion = identity.ValuationVersion,
                    CompanyStorageRules = identity.CompanyStorageRules, ItineraryVersion = identity.ItineraryVersion,
                    EconomicRulesVersion = identity.EconomicRulesVersion,
                    Model = identity.Model == SettlementModel.A ? (SettlementModel?)null : identity.Model,
                    SettlementVersion = identity.Model == SettlementModel.A ? (int?)null : identity.SettlementVersion,
                    IncomeVersion = identity.IncomeVersion == 0 ? (int?)null : identity.IncomeVersion,
                    LocalIncomeRate = identity.IncomeVersion == 0 ? (int?)null : identity.LocalIncomeRate,
                    ReplenishmentDays = identity.Model == SettlementModel.C ? identity.ReplenishmentDays : (int?)null,
                    GenerationConfiguration = Newtonsoft.Json.Linq.JObject.Parse(identity.GenerationConfiguration.ToJson()),
                    GenerationConfigurationFingerprint = identity.GenerationConfigurationFingerprint,
                    Commission = identity.Commission == null ? null : new RegionalSaveCommissionPlan
                    {
                        Seed = identity.Commission.Seed, Version = identity.Commission.Version,
                        Signature = identity.Commission.Signature,
                        Goals = identity.Commission.Goals.Select(g => new RegionalSaveCommissionGoal
                        { Id = g.Id, TemplateId = g.TemplateId, CanonicalParameters = g.CanonicalParameters }).ToArray()
                    } },
                Day = state.Day, Revision = state.Revision,
                Ports = state.Ports.Values.Select(port => new RegionalSavePort
                {
                    Flows = identity.Model == SettlementModel.A ? null : port.Flows,
                    Id = port.Id, Cash = port.MarketCash, Inventory = Copy(port.Inventory),
                    Quotes = port.Quotes.Values.Select(q => new RegionalSaveQuote { GoodId = q.GoodId,
                        Bid = q.IsFixed ? q.Bid : 0, Ask = q.IsFixed ? q.Ask : 0, Pricing = q.Pricing }).ToArray(),
                    Facilities = port.Facilities.Select(f => new RegionalSaveSchedule { Id = f.Configuration.Instance.Id,
                        Enabled = f.Enabled, NextDueDay = f.NextDueDay, LastOutcome = f.LastOutcome }).ToArray(),
                    Consumption = port.Consumption.Select(c => new RegionalSaveConsumption
                    {
                        Id = c.Configuration.Id, NextDueDay = c.NextDueDay, LastUnmet = c.LastUnmetQuantity,
                        TotalUnmet = c.TotalUnmetQuantity, LastDesired = c.LastDesiredQuantity,
                        LastConsumed = c.LastConsumedQuantity, LastPayment = c.LastPayment, LastStock = c.LastUnmetStock,
                        LastAffordability = c.LastUnmetAffordability, TotalDesired = c.TotalDesiredQuantity,
                        TotalConsumed = c.TotalConsumedQuantity, TotalPayment = c.TotalPayment,
                        TotalStock = c.TotalUnmetStock, TotalAffordability = c.TotalUnmetAffordability,
                        DemandRemainder = c.DemandRemainder, BaselineDemandRemainder = c.BaselineDemandRemainder,
                        LastBaselineDesired = c.LastBaselineDesiredQuantity
                    }).ToArray(),
                    City = port.City == null ? null : CaptureCity(port.City)
                }).ToArray(),
                Ships = state.Ships.Values.Select(s => new RegionalSaveShip
                {
                    Id = s.Id, Cargo = Copy(s.Cargo), Dock = s.DockedPortId, Origin = s.OriginPortId,
                    Destination = s.DestinationPortId, RemainingDays = s.RemainingTravelDays,
                    VoyageDays = s.VoyageDurationDays, Policy = s.Policy, IndustrialPolicy = s.IndustrialPolicy,
                    IndustrialStage = s.IndustrialStage, AutomationEnabled = s.AutomationEnabled,
                    Itinerary = s.Itinerary == null ? null : CaptureItinerary(s.Itinerary),
                    ItineraryProgress = s.ItineraryProgress == null ? null : CaptureItineraryProgress(s.ItineraryProgress)
                }).ToArray(),
                Companies = state.Companies.Values.Select(company =>
                {
                    var f = state.Accounting.Companies[company.Id];
                    return new RegionalSaveCompany
                    {
                        Id = company.Id, Cash = company.Cash, InitialCash = f.InitialCash,
                        Purchases = f.InventoryPurchases, Revenue = f.SalesRevenue, CostOfGoodsSold = f.CostOfGoodsSold,
                        Npc = company.Npc, Construction = f.ConstructionExpenditure, Wages = f.WagesPaid, FeesPaid = f.FeesPaid,
                        MintReceipts = f.MintReceipts, MintMaterialCost = f.MintMaterialCost,
                        PublicCommissionExpenditure = f.PublicCommissionExpenditure,
                        RewardReceipts = f.RewardReceipts, ProjectExpenditure = f.ProjectExpenditure,
                        ProjectMaterialCost = f.ProjectMaterialCost,
                        SurrenderedQuantities = Copy(f.SurrenderedQuantities),
                        Granted = Copy(f.GrantedQuantities), Purchased = Copy(f.PurchasedQuantities), Sold = Copy(f.SoldQuantities),
                        Produced = Copy(f.ProducedQuantities), Consumed = Copy(f.ConsumedQuantities)
                    };
                }).ToArray(),
                Facilities = state.PrivateFacilities.Values.Select(f => new RegionalSaveFacility
                {
                    Id = f.Id, OwnerId = f.OwnerId, PortId = f.PortId, BlueprintId = f.Blueprint.Id,
                    Enabled = f.Enabled, OperatingRate = f.OperatingRate, Priority = f.Priority,
                    ProductionCredit = f.ProductionCredit, CreatedDay = f.CreatedDay, CompletionDay = f.ConstructionCompletionDay,
                    ConstructionStatus = f.ConstructionStatus, NextProductionDay = f.NextProductionDay,
                    LastOutcome = f.LastOutcome, Inventory = Copy(f.Inventory), Batches = f.BatchesProduced,
                    Wages = f.WagesPaid,
                    Produced = Copy(f.ProducedQuantities), Consumed = Copy(f.ConsumedQuantities),
                    StarterGrant = f.IsStarterGrant, Provenance = f.Provenance, SharedStockpileId = f.SharedStockpileId
                }).ToArray(),
                CompanyStockpiles = !state.UsesPooledCompanyStorage ? null : state.CompanyStockpiles.Values.Select(s =>
                    new RegionalSaveCompanyStockpile { Id = s.Id, OwnerId = s.OwnerId, PortId = s.PortId,
                        Capacity = s.Capacity, Inventory = Copy(s.Inventory), Policy = CaptureWarehousePolicy(s.Policy),
                        Procurement = s.ProcurementCost, Revenue = s.SalesRevenue,
                        ProcurementWait = s.ProcurementWaitReason, SalesWait = s.SalesWaitReason }).ToArray(),
                Stores = state.Accounting.Stores.Values.Select(s => new RegionalSaveStore
                {
                    Id = s.StoreId, OwnerId = s.OwnerId, Goods = s.Goods.Values.Select(g => new RegionalSaveGoodLots
                    {
                        GoodId = g.GoodId, Lots = g.Lots.Select(l => new RegionalSaveLot
                        {
                            Id = l.LotId, Origin = l.Origin, Provenance = l.Provenance,
                            ProductionFacilityId = l.ProductionFacilityId,
                            OriginalQuantity = l.OriginalQuantity, OriginalCost = l.OriginalCost,
                            Start = l.Start, Quantity = l.Quantity
                        }).ToArray()
                    }).ToArray()
                }).ToArray(),
                NextLotId = state.Accounting.NextLotId,
                Economy = state.Economy == null ? null : CaptureEconomy(state.Economy),
                Circulation = state.Circulation == null ? null : CaptureCirculation(state.Circulation),
                EconomicHistory = state.EconomicHistory?.Capture(),
                Investments = state.Investments.ToDictionary(p => p.Key, p => p.Value),
                Sites = state.Sites.ToDictionary(p => p.Key, p => p.Value),
                Towns = state.Towns.ToDictionary(p => p.Key, p => p.Value),
                Opportunities = state.Opportunities == null ? null : CaptureOpportunities(state.Opportunities),
                CommissionHistory = state.CommissionHistory == null ? null : new RegionalSaveCommissionHistory
                {
                    Ships = state.CommissionHistory.Ships.Select(s => new RegionalSaveCommissionShip
                    { ShipId = s.ShipId, AcquisitionOrder = s.AcquisitionOrder, Visits = Copy(s.Visits) }).ToArray(),
                    Markets = state.CommissionHistory.Markets.Select(m => new RegionalSaveCommissionMarket
                    { PortId = m.PortId, GoodId = m.GoodId, PurchasedQuantity = m.PurchasedQuantity,
                        SoldQuantity = m.SoldQuantity }).ToArray()
                },
                Challenge = state.Challenge == null ? null : new RegionalSaveChallenge
                {
                    NetDelivered = state.Challenge.NetDeliveredQuantity, Status = state.Challenge.Status,
                    CompletedDay = state.Challenge.CompletedDay, RegionalConsumed = state.Challenge.RegionalConsumedQuantity,
                    Produced = state.Challenge.ProducedQuantity, Margin = state.Challenge.RealizedGrossMargin
                }
            };
        }

        private static Dictionary<string, T> Copy<T>(IReadOnlyDictionary<string, T> values) =>
            values.OrderBy(v => v.Key, StringComparer.Ordinal).ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal);

        private static RegionalSaveWarehousePolicy CaptureWarehousePolicy(WarehousePolicy policy) =>
            new RegionalSaveWarehousePolicy
            {
                CashReserve = policy.CashReserve,
                Rules = policy.Rules.Select(r => new RegionalSaveWarehouseRule
                {
                    GoodId = r.GoodId, BuyEnabled = r.BuyEnabled, BuyTarget = r.BuyTarget,
                    MaximumBuyPrice = r.MaximumBuyPrice, SellEnabled = r.SellEnabled,
                    SellReserve = r.SellReserve, MinimumSellPrice = r.MinimumSellPrice
                }).ToArray()
            };

        private static RegionalSaveItinerary CaptureItinerary(CargoItineraryPolicy policy) => new RegionalSaveItinerary
        {
            Id = policy.Id, Version = policy.Version,
            Stops = policy.Stops.Select(s => new RegionalSaveItineraryStop
            {
                PortId = s.PortId,
                Commands = s.Commands.Select(c => new RegionalSaveItineraryCommand
                {
                    Kind = (int)c.Kind, GoodId = c.GoodId, MaximumQuantity = c.MaximumQuantity,
                    MinimumQuantity = c.MinimumQuantity, ShortagePolicy = (int)c.ShortagePolicy,
                    MarginalPriceLimit = c.MarginalPriceLimit, CashReserve = c.CashReserve,
                    MaximumExpenditure = c.MaximumExpenditure, WarehouseReserve = c.WarehouseReserve, ContractId = c.ContractId,
                    ProtectCostBasis = c.ProtectCostBasis, ResalePortId = c.ResalePortId
                }).ToArray()
            }).ToArray()
        };

        private static RegionalSaveItineraryProgress CaptureItineraryProgress(CargoItineraryProgress progress) =>
            new RegionalSaveItineraryProgress
            {
                StopIndex = progress.StopIndex, ActionIndex = progress.ActionIndex, Cycle = progress.Cycle,
                LastDecision = (int)progress.LastDecision, LastReason = (int)progress.LastReason,
                LastQuantity = progress.LastQuantity, OperationsDay = progress.OperationsDay,
                OperationsUsed = progress.OperationsUsed
            };

        private static RegionalSaveCity CaptureCity(CitySnapshot c) => new RegionalSaveCity
        {
            Population = c.Population, PopulationDelta = c.PopulationDelta, Cash = c.HouseholdCash,
            Prosperity = c.Prosperity, Reason = c.ProsperityReason, Luxury = c.LuxuryEnabled,
            PurchasingPower = c.PurchasingPowerPercent, Wages = c.TotalWagesReceived, LastWages = c.LastWagesReceived,
            Retail = c.TotalRetailSpend, LastRetail = c.LastRetailSpend, LastDemographicDay = c.LastDemographicDay,
            Healthy = c.HealthyObservations, Deprived = c.DeprivedObservations,
            LuxuryReady = c.LuxuryReadyObservations, LuxuryPoor = c.LuxuryPoorObservations,
            Food = c.FoodWindow.Select(n => new RegionalSaveObservation { Day = n.Day, Desired = n.DesiredQuantity,
                Consumed = n.ConsumedQuantity, Baseline = n.BaselineDesiredQuantity, Stock = n.UnmetStock,
                Affordability = n.UnmetAffordability, Payment = n.Payment }).ToArray()
        };

        private static RegionalSaveEconomy CaptureEconomy(ExpandingEconomySnapshot e) => new RegionalSaveEconomy
        {
            TreasuryCash = e.TreasuryCash, ExternalCash = e.ExternalCash, MintedCurrency = e.MintedCurrency,
            ExternalNetInflow = e.ExternalNetInflow, MintStatus = e.MintStatus, MintCommissionerId = e.MintCommissionerId,
            MintOrderedDay = e.MintOrderedDay, MintCompletionDay = e.MintCompletionDay, NextMintDay = e.NextMintDay,
            MintBatches = e.MintBatches, SilverReserve = e.SilverReserve, SupplierIssuance = e.SupplierIssuance,
            TreasuryIssuance = e.TreasuryIssuance, TreasuryPlanks = e.TreasuryPlanks,
            TreasuryExpenditure = e.TreasuryExpenditure, NextShipNumber = e.NextShipNumber,
            ShipOrders = e.ShipOrders.Select(o => new RegionalSaveShipOrder { ShipId = o.ShipId,
                OwnerId = o.OwnerId, PortId = o.PortId, OrderedDay = o.OrderedDay,
                CompletionDay = o.CompletionDay, PaidCapital = o.PaidCapital }).ToArray(),
            Contracts = e.Contracts.Select(c => new RegionalSaveContract { Id = c.Configuration.Id,
                Delivered = c.DeliveredQuantity, Paid = c.AmountPaid }).ToArray()
        };

        private static RegionalSaveCirculation CaptureCirculation(CirculationSnapshot state) => new RegionalSaveCirculation
        {
            Version = state.Configuration.Version, Mode = state.Configuration.Mode,
            Commercial = state.Commercial.Values.Select(c => new RegionalSaveCommercialCirculation
            {
                OwnerId = c.OwnerId, PortId = c.PortId, GrossLocalSales = c.GrossLocalSales,
                DiscountedGrossSales = c.DiscountedGrossSales,
                FeesPaid = c.FeesPaid, MarketFees = c.MarketFees, HouseholdFees = c.HouseholdFees
            }).ToArray(),
            Towns = state.Towns.Values.Select(t => new RegionalSaveMunicipalCirculation
            {
                PortId = t.PortId, NextReviewDay = t.NextReviewDay, LastReviewDay = t.LastReviewDay,
                TotalLevy = t.TotalLevy, TotalRelief = t.TotalRelief, LastLevy = t.LastLevy, LastRelief = t.LastRelief,
                PayrollReserve = t.PayrollReserve, DuePayroll = t.DuePayroll, FoodReserve = t.FoodReserve,
                LastReason = t.LastReason
            }).ToArray()
        };
    }
}
