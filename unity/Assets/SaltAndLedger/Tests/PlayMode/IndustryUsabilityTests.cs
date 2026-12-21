using System.Collections;
using System.Linq;
using NUnit.Framework;
using SaltAndLedger.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SaltAndLedger.UnityHost.Tests
{
    public sealed class IndustryUsabilityTests
    {
        private ArchipelagoLabController controller;
        private VisualElement root;

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            yield return SceneManager.LoadSceneAsync("ArchipelagoLab", LoadSceneMode.Single);
            yield return null;
            controller = Object.FindAnyObjectByType<ArchipelagoLabController>();
            Assert.That(controller, Is.Not.Null);
            controller.TextScale.Apply(ArchipelagoUiScale.Default, false);
            root = controller.Root;
        }

        [UnityTest]
        public IEnumerator FactorySettingsCommitTogetherAndWarehouseEditsApplyWithoutPurchases()
        {
            controller.BeginRun(null, RunScenario.IndustrialCharter);
            Click("openIndustryButton");
            var before = controller.Session.Snapshot;
            var facility = before.PrivateFacilities.Values.Single(f => f.OwnerId == WorldIds.PlayerOwnerId);
            Click("manageFactory_" + facility.Id);
            root.Q<Toggle>("facilityEnabled").value = false;
            Click("facilityRate50"); Click("facilityPriorityHigh");
            Assert.That(controller.Session.Snapshot, Is.SameAs(before));
            Click("applyIndustryPolicy");
            var after = controller.Session.Snapshot;
            var applied = after.PrivateFacilities[facility.Id];
            Assert.That(after.Revision, Is.EqualTo(before.Revision + 1));
            Assert.That(applied.Enabled, Is.False);
            Assert.That(applied.OperatingRate, Is.EqualTo(50));
            Assert.That(applied.Priority, Is.EqualTo(ProductionPriority.High));
            Assert.That(applied.NextProductionDay, Is.EqualTo(facility.NextProductionDay));
            Assert.That(applied.ProductionCredit, Is.EqualTo(facility.ProductionCredit));
            Assert.That(root.Q<Label>("facilityFlowLabel").text, Does.Contain("0 Bread").And.Contain("12d potential"));
            Assert.That(root.Q<Label>("factoryRecipeRateState").text, Is.EqualTo("DAILY RATE"));
            Click("factoryAutomationButton");
            Assert.That(root.Q("warehouseBuyRows").childCount, Is.EqualTo(39));
            root.Q<TextField>("warehouseBuyTarget_grain").value = "2.5";
            root.Q<Toggle>("warehouseBuyEnabled_grain").value = true;
            Click("editWarehouseCashReserve");
            root.Q<TextField>("warehouseCashReserve").value = "80.25";
            Click("closeWarehouseCashReserve");
            var pool = controller.Session.Snapshot.GetFacilityStorage(facility.Id);
            Assert.That(pool.Policy.Rules.Single(rule => rule.GoodId == "grain").BuyTarget, Is.EqualTo(25000));
            Assert.That(pool.Policy.CashReserve, Is.EqualTo(802500));
            Assert.That(pool.Inventory["grain"], Is.EqualTo(before.GetFacilityStorage(facility.Id).Inventory["grain"]));
            Assert.That(controller.Session.Snapshot.Day, Is.EqualTo(before.Day));
            Assert.That(controller.Session.Player.Cash, Is.EqualTo(before.Companies[facility.OwnerId].Cash));
            var saved = controller.Session.Snapshot;
            Click("warehouseSellTab"); Click("industryBackToOverview"); Click("manageFactory_" + facility.Id);
            Assert.That(root.Q<TextField>("facilityOperatingRate").value, Is.EqualTo("50"));
            Assert.That(controller.Session.Snapshot, Is.SameAs(saved));
            yield return null;
        }

        [UnityTest]
        public IEnumerator InvalidWarehouseTargetsAndFactoryRatesCannotApplyOrMutateState()
        {
            controller.BeginRun(null, RunScenario.IndustrialCharter);
            Click("openIndustryButton"); Click("manageFactory_" + controller.Session.Snapshot.PrivateFacilities.Values.Single(f => f.OwnerId == WorldIds.PlayerOwnerId).Id);
            var before = controller.Session.Snapshot;
            root.Q<TextField>("facilityOperatingRate").value = "101";
            Assert.That(root.Q<Button>("applyIndustryPolicy").enabledSelf, Is.False);
            Assert.That(controller.Session.Snapshot, Is.SameAs(before));
            Click("factoryAutomationButton");
            root.Q<TextField>("warehouseBuyTarget_logs").value = "3";
            root.Q<Toggle>("warehouseBuyEnabled_logs").value = true;
            Click("warehouseSellTab");
            root.Q<TextField>("warehouseSellTarget_logs").value = "2";
            var applied = controller.Session.Snapshot;
            root.Q<Toggle>("warehouseSellEnabled_logs").value = true;
            Assert.That(root.Q<Label>("warehousePolicyDraftLabel").text, Does.Contain("Buy target cannot exceed sell reserve"));
            Assert.That(controller.Session.Snapshot, Is.SameAs(applied));
            root.Q<TextField>("warehouseSellTarget_logs").value = "3";
            applied = controller.Session.Snapshot;
            root.Q<TextField>("warehouseSellTarget_logs").value = "1000";
            Assert.That(root.Q<Label>("warehousePolicyDraftLabel").text, Does.Contain("capacity"));
            Assert.That(controller.Session.Snapshot, Is.SameAs(applied));
            root.Q<Foldout>("warehouseAccountingDetails").value = true;
            Click("reloadWarehousePolicy");
            Assert.That(root.Q<TextField>("warehouseSellTarget_logs").value, Is.EqualTo("3"));
            Assert.That(controller.Session.Snapshot, Is.SameAs(applied));
            yield return null;
        }

        [UnityTest]
        public IEnumerator MissingInputsUseLocalQuotesAndFinancialFeedbackUsesCommittedAmounts()
        {
            controller.BeginRun(new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, generationConfiguration: GeneratedWorldFixture.Stocked()));
            OpenBakeryInvestment();
            var facility = controller.Session.Snapshot.PrivateFacilities.Values.Single(f => f.OwnerId == WorldIds.PlayerOwnerId);
            var preview = controller.Session.Snapshot.PreviewWarehouseTrade(facility.OwnerId, facility.Id,
                new TradeCommand(TradeDirection.Buy, "flour", 10000));
            var ask = controller.Session.Snapshot.GetMarketQuote(facility.PortId, "flour").Ask.Value;
            Assert.That(root.Q<Label>("facilityStateLabel").text, Does.Contain("waiting for inputs"));
            Assert.That(root.Q<Label>("facilityInputsSummary").text, Does.Contain("Flour 0/1").And.Contain("Logs 0/0.15"));
            Assert.That(root.Q<Label>("factoryPayroll").text, Does.Contain("Wages " + controller.Session.Coins(facility.Blueprint.WagePerBatch) + " / full day"));
            Assert.That(root.Q<Label>("facilityInputStatusLabel").text, Does.Contain("next buy " + ask));
            Assert.That(root.Q<Label>("facilityInputStatusLabel").text, Does.Contain("exact " + controller.Session.Coins(preview.TotalAmount) + " for 1"));
            BuyFactoryInput("flour");
            Assert.That(root.Q<Label>("warehouseAutomationAccounting").text, Does.Contain("Actual purchases " + controller.Session.Coins(preview.TotalAmount)));
            Assert.That(root.Q<Label>("facilityStatsLabel").text, Does.Contain("Capital paid " + controller.Session.Coins(facility.ConstructionCost)));
            Assert.That(root.Q<Label>("facilityStatsLabel").text, Does.Contain("Warehouse purchases and sales appear on the Warehouse tab"));
            Assert.That(root.Q<Label>("facilityStatsLabel").text, Does.Not.Contain("Inputs remain in this facility's separate store"));
            Assert.That(root.Q<Label>("facilityStatsLabel").text, Does.Contain("Shared inputs can serve other local facilities"));
            Assert.That(root.Q<Label>("facilityInputStatusLabel").text, Does.Contain("Flour: warehouse 1/1 · missing 0"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ConstructionControlsShowExactTimelineAndNoCompletionDayBatch()
        {
            foreach (var difficulty in new[] { RunDifficulty.Normal, RunDifficulty.SlowFoundations })
            {
                controller.BeginRun(new RunIdentity(null, RunScenario.MerchantCharter, difficulty: difficulty,
                    generationConfiguration: GeneratedWorldFixture.Stocked()));
                OpenBakeryInvestment();
                var schedule = controller.Session.Snapshot.PreviewConstructionSchedule(controller.Session.Player.OwnerId,
                    WorldIds.BakeryBlueprint);
                Assert.That(root.Q<Label>("facilityScheduleDetail").text, Does.Contain("day " + schedule.FirstProductionDay));
                var facility = controller.Session.Snapshot.PrivateFacilities.Values.Single(f => f.OwnerId == WorldIds.PlayerOwnerId);
                Assert.That(facility.IsOperational, Is.EqualTo(difficulty == RunDifficulty.Normal));
                var capital = controller.Session.Snapshot.Accounting.Companies[facility.OwnerId].ConstructionExpenditure;
                foreach (var good in new[] { "Flour", "Logs" })
                {
                    BuyFactoryInput(good.ToLowerInvariant());
                }
                Click("applyIndustryPolicy");
                var manualPurchases = controller.Session.Snapshot.GetFacilityStorage(facility.Id).ProcurementCost;
                if (difficulty == RunDifficulty.SlowFoundations)
                {
                    Assert.That(root.Q<Label>("facilityStateLabel").text, Does.Contain("2 days remaining"));
                    Assert.That(root.Q<Label>("facilityScheduleLabel").text, Is.EqualTo("First eligible D" + schedule.FirstProductionDay));
                    Assert.That(root.Q<Label>("facilityScheduleDetail").text, Does.Contain("completion day 2"));
                    Assert.That(root.Q<Label>("facilityFlowLabel").text, Does.Contain("0 Bread"), "Pending factories have no enabled production potential.");
                }
                for (var day = 1; day <= schedule.FirstProductionDay; day++)
                {
                    Click("closeIndustryButton"); Click("nextDayButton"); Click("openIndustryButton"); Click("manageFactory_" + facility.Id);
                    facility = controller.Session.Snapshot.PrivateFacilities[facility.Id];
                    Assert.That(facility.BatchesProduced, day < schedule.FirstProductionDay ? Is.Zero : Is.EqualTo(1));
                    Assert.That(controller.Session.Snapshot.Accounting.Companies[facility.OwnerId].ConstructionExpenditure, Is.EqualTo(capital));
                    if (difficulty == RunDifficulty.SlowFoundations && day <= 2)
                    {
                        Assert.That(controller.Session.Snapshot.GetFacilityStorage(facility.Id).ProcurementCost, Is.EqualTo(manualPurchases));
                        Assert.That(facility.ConstructionDaysRemaining, Is.EqualTo(2 - day));
                        Assert.That(facility.IsOperational, Is.EqualTo(day == 2));
                    }
                    yield return null;
                }
                Click("closeIndustryButton");
            }
        }

        [UnityTest]
        public IEnumerator StarterGrantAndPhysicalShippingLinkAreTransparentAndOpeningIsPassive()
        {
            controller.BeginRun(new RunIdentity(null, RunScenario.IndustrialCharter, difficulty: RunDifficulty.SlowFoundations));
            Click("openIndustryButton"); Click("manageFactory_" + controller.Session.Snapshot.PrivateFacilities.Values.Single(f => f.OwnerId == WorldIds.PlayerOwnerId).Id);
            Assert.That(root.Q<Label>("facilityScheduleDetail").text, Does.Contain("Already-built starter grant"));
            Assert.That(root.Q<Label>("facilityStatsLabel").text, Does.Contain("Capital paid 0"));
            Assert.That(root.Q<Label>("industryShippingLabel").text, Does.Contain("NO CONFIGURED TOWN-STOCK SHIPPING"));
            var before = controller.Session.Snapshot;
            root.Q<Foldout>("industryAdvancedFoldout").value = true;
            root.Q<Foldout>("industryShippingFoldout").value = true;
            Click("industryShippingButton");
            Assert.That(controller.Screen, Is.EqualTo(ArchipelagoScreen.RoutePlanner));
            Assert.That(controller.Session.Snapshot, Is.SameAs(before));
            Click("itineraryBackButton");
            Assert.That(controller.Session.Snapshot, Is.SameAs(before));
            Assert.That(controller.Session.Snapshot.Day, Is.Zero);
            Assert.That(controller.Session.Player.CargoUnits, Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator WarehouseBuysBeforeProductionAndRetainsUnsoldOutputWithExactFeedback() =>
            CheckWarehouseWait(SettlementModel.C);

        [UnityTest]
        public IEnumerator LegacyCheckWarehouseWait() => CheckWarehouseWait(SettlementModel.A);

        private IEnumerator CheckWarehouseWait(SettlementModel model)
        {
            controller.BeginRun(new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, generationConfiguration: GeneratedWorldFixture.Stocked(), model: model));
            OpenBakeryInvestment();
            var facility = controller.Session.Snapshot.PrivateFacilities.Values.Single(f => f.OwnerId == WorldIds.PlayerOwnerId);
            Click("factoryAutomationButton");
            foreach (var good in new[] { "flour", "logs" })
            {
                root.Q<Toggle>("warehouseBuyEnabled_" + good).value = true;
                root.Q<TextField>("warehouseBuyTarget_" + good).value = "3";
                root.Q<TextField>("warehouseBuyPrice_" + good).value = "1";
            }
            Click("closeIndustryButton"); Click("nextDayButton"); Click("openIndustryButton"); Click("manageFactory_" + facility.Id);
            var pool = controller.Session.Snapshot.GetFacilityStorage(facility.Id);
            Assert.That(pool.ProcurementWaitReason, Is.EqualTo(IndustryWaitReason.BuyPriceLimit));
            Assert.That(root.Q<Label>("facilityInputStatusLabel").text, Does.Contain("ask exceeds limit"));
            Click("factoryAutomationButton");
            foreach (var good in new[] { "flour", "logs" }) root.Q<TextField>("warehouseBuyPrice_" + good).value = "0";
            var expected = controller.Session.Snapshot.PreviewWarehouseAutomation(facility.OwnerId, facility.PortId, TradeDirection.Buy, "flour",
                new WarehousePolicy(0, new[] { new WarehouseCommodityRule("flour", true, 30000, 0, false, 0, 0) }));
            Assert.That(root.Q("warehouseBuyRow_flour").tooltip, Does.Contain(controller.Session.Quantity(expected.Quantity)));
            Assert.That(root.Q("warehouseBuyRow_flour").tooltip, Does.Contain(controller.Session.Coins(expected.TotalAmount)));
            Click("warehouseSellTab");
            root.Q<Toggle>("warehouseSellEnabled_bread").value = true;
            root.Q<TextField>("warehouseSellPrice_bread").value = "999";
            Click("closeIndustryButton"); Click("nextDayButton"); Click("openIndustryButton"); Click("manageFactory_" + facility.Id);
            facility = controller.Session.Snapshot.PrivateFacilities[facility.Id];
            pool = controller.Session.Snapshot.GetFacilityStorage(facility.Id);
            Assert.That(facility.BatchesProduced, Is.EqualTo(1));
            Assert.That(pool.Inventory["bread"], Is.GreaterThan(0));
            Assert.That(pool.ProcurementCost, Is.GreaterThan(0));
            Assert.That(pool.SalesRevenue, Is.Zero);
            if (model == SettlementModel.C)
            {
                Assert.That(controller.Session.Snapshot.PurchaseDemandAt(facility.PortId, "bread").Remaining, Is.Zero);
                Assert.That(pool.SalesWaitReason, Is.EqualTo(IndustryWaitReason.Demand));
                Assert.That(root.Q<Label>("warehouseAutomationAccounting").text, Does.Contain("local demand limit reached"));
            }
            else
            {
                Assert.That(pool.SalesWaitReason, Is.EqualTo(IndustryWaitReason.SellPriceLimit));
                Assert.That(root.Q<Label>("warehouseAutomationAccounting").text, Does.Contain("bid below limit"));
            }
            Assert.That(root.Q<Label>("facilityStatsLabel").text, Does.Contain("paid wages " + controller.Session.Coins(facility.WagesPaid)));
            Click("factoryAutomationButton");
            var flow = EconomicSignals.CommodityFlow(controller.Session.Snapshot, controller.Session.Content, facility.PortId, "bread", facility.OwnerId);
            Assert.That(root.Q("warehouseSellRow_bread").tooltip,
                Does.Contain(controller.Session.Quantity(flow.EnabledProductionQuantity) + " output"));
            yield return null;
        }

        private void OpenBakeryInvestment()
        {
            Click("openIndustryButton");
            Click("construct_" + WorldIds.BakeryBlueprint);
        }

        private void BuyFactoryInput(string good)
        {
            Click("factoryWarehouseButton");
            root.Q<TextField>("quantityField").value = "1";
            Submit(root.Q("tradeGood_" + good).Q<Button>("rightArrow"));
            Click("closeTradeButton");
            Assert.That(controller.IndustryIsOpen, Is.True);
        }

        private void Submit(Button button)
        {
            Assert.That(button, Is.Not.Null);
            Assert.That(button.enabledInHierarchy, Is.True, button.name);
            button.Focus();
            using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); }
        }

        private void Click(string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.enabledInHierarchy, Is.True, name);
            button.Focus();
            using (var evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button; button.SendEvent(evt);
            }
        }
    }
}
