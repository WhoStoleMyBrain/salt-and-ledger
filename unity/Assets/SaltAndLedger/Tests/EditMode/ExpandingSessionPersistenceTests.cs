using System;
using System.Linq;
using NUnit.Framework;
using SaltAndLedger.Simulation;
using UnityEngine;

namespace SaltAndLedger.UnityHost.Tests
{
    public sealed class ExpandingSessionPersistenceTests
    {
        private ArchipelagoLabSession Session(bool stocked = false)
        {
            var session = new ArchipelagoLabSession(ContentLoader.Load(Resources.Load<TextAsset>("CanonicalContent").text));
            session.StartRun(new RunIdentity(null, RunScenario.MerchantCharter, RunWorldMode.ExpandingEconomy, 42,
                generationConfiguration: stocked ? GeneratedWorldFixture.Stocked() : WorldGenerationConfiguration.Default));
            return session;
        }

        [Test]
        public void SaveLoadRestoresExactEconomyAndClearsTransientPlayback()
        {
            var session = Session();
            session.NextDay();
            var saved = session.SaveText();
            Assert.That(session.HasUnsavedChanges, Is.True);
            session.MarkSaved();
            Assert.That(session.HasUnsavedChanges, Is.False);
            session.NextDay();
            session.Play();
            Assert.That(session.HasUnsavedChanges, Is.True);
            session.LoadSaveText(saved);
            Assert.That(session.SaveText(), Is.EqualTo(saved));
            Assert.That(session.IsPlaying, Is.False);
            Assert.That(session.HasUnsavedChanges, Is.False);
            Assert.That(session.Journal, Is.Empty);
            Assert.That(session.PlayerInputs, Is.Zero);
            Assert.That(session.Content.Goods.Count, Is.EqualTo(39));
            var identity = session.Identity;
            session.Reset();
            Assert.That(session.Identity, Is.EqualTo(identity));
            Assert.That(session.Snapshot.Day, Is.Zero);
            Assert.That(session.HasUnsavedChanges, Is.True);
            session.StartRun(new RunIdentity(null, RunScenario.MerchantCharter));
            Assert.That(session.Content.Goods.Count, Is.EqualTo(39));
            Assert.That(session.Snapshot.Economy, Is.Not.Null);
        }

        [TestCase(0)]
        [TestCase(1600)]
        public void SessionResumesTheSavedHouseholdRateAndUsesTheCurrentDefaultOnlyForANewGame(int rate)
        {
            var session = Session();
            Assert.That(session.Identity.LocalIncomeRate, Is.EqualTo(RunIdentity.DefaultLocalIncomeRate));
            session.StartRun(new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, localIncomeRate: rate));
            var port = session.Player.DockedPortId;
            var population = session.Snapshot.Ports[port].City.Population;
            Assert.That(session.Snapshot.Ports[port].Flows.LocalIncome, Is.Zero);
            session.NextDay();
            var first = (long)population * rate;
            Assert.That(session.Snapshot.Towns[port].LocalIncome, Is.EqualTo(first));
            var saved = session.SaveText();
            if (rate == 0) StringAssert.DoesNotContain("LocalIncomeRate", saved);
            var expected = first + (long)session.Snapshot.Ports[port].City.Population * rate;
            session.NextDay();
            var continued = session.SaveText();
            session.LoadSaveText(saved);
            Assert.That(session.SaveText(), Is.EqualTo(saved));
            Assert.That(session.Identity.LocalIncomeRate, Is.EqualTo(rate));
            Assert.That(session.Snapshot.Ports[port].Flows.LocalIncome, Is.EqualTo(first));
            session.NextDay();
            Assert.That(session.Snapshot.Ports[port].Flows.LocalIncome, Is.EqualTo(expected));
            Assert.That(session.SaveText(), Is.EqualTo(continued));
            session.Reset();
            Assert.That(session.Identity.LocalIncomeRate, Is.EqualTo(rate));
            Assert.That(session.Snapshot.Ports[port].Flows.LocalIncome, Is.Zero);
            session.StartRun(new RunIdentity(null, RunScenario.MerchantCharter));
            Assert.That(session.Identity.LocalIncomeRate, Is.EqualTo(RunIdentity.DefaultLocalIncomeRate));
        }

        [Test]
        public void LegacySlotsKeepTheirRulesAndComparisonSlotsCannotReplaceThePlayerWorld()
        {
            var session = Session();
            Assert.That(session.Identity.Model, Is.EqualTo(SettlementModel.C));
            StringAssert.Contains("\"SchemaVersion\":13", session.SaveText());
            var trial = Session();
            trial.StartRun(new RunIdentity(null, RunScenario.MerchantCharter, model: SettlementModel.B));
            var comparison = trial.SaveText();
            trial.StartRun(new RunIdentity(null, RunScenario.MerchantCharter, model: SettlementModel.A));
            trial.NextDay();
            var legacy = trial.SaveText();
            StringAssert.Contains("\"SchemaVersion\":12", legacy);
            session.LoadSaveText(legacy);
            Assert.That(session.Identity.Model, Is.EqualTo(SettlementModel.A));
            Assert.That(session.SaveText(), Is.EqualTo(legacy));
            var before = session.Snapshot;
            Assert.Throws<InvalidOperationException>(() => session.LoadSaveText(comparison));
            Assert.That(session.Snapshot, Is.SameAs(before));
            session.NextDay();
            trial.NextDay();
            Assert.That(session.SaveText(), Is.EqualTo(trial.SaveText()));
            session.Reset();
            Assert.That(session.Snapshot.Model, Is.EqualTo(SettlementModel.A));
        }

        [Test]
        public void CorruptLoadPreservesCurrentSnapshotSelectionAndPlayback()
        {
            var session = Session();
            session.SelectShip(WorldIds.PlayerShipId);
            session.Play();
            var before = session.Snapshot;
            var selection = session.SelectedShipId;
            Assert.Throws<WorldSaveException>(() => session.LoadSaveText("{invalid"));
            Assert.That(session.Snapshot, Is.SameAs(before));
            Assert.That(session.SelectedShipId, Is.EqualTo(selection));
            Assert.That(session.IsPlaying, Is.True);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        public void UnsupportedSchemaPreservesTheActiveSession(int schema)
        {
            var session = Session();
            var saved = Newtonsoft.Json.Linq.JObject.Parse(session.SaveText());
            saved["SchemaVersion"] = schema;
            session.SelectShip(session.Player.Id);
            session.Play();
            var before = session.Snapshot;
            Assert.Throws<WorldSaveException>(() => session.LoadSaveText(saved.ToString()));
            Assert.That(session.Snapshot, Is.SameAs(before));
            Assert.That(session.SelectedShipId, Is.EqualTo(session.Player.Id));
            Assert.That(session.IsPlaying, Is.True);
        }

        [Test]
        public void CommissionedShipsHaveIndependentTargetsAndPolicies()
        {
            var session = Session(true);
            var economy = session.Snapshot.Economy;
            session.SelectPort(economy.Configuration.ShipwrightPortId);
            Assert.That(session.CommissionShip().Development.Single().Outcome, Is.EqualTo(DevelopmentOutcome.Started));
            for (var day = 0; day < economy.Configuration.ShipConstructionDays; day++) session.NextDay();
            Assert.That(session.OwnedShips.Count, Is.EqualTo(2));
            session.SelectShip("player_ship_2");
            var starter = session.Snapshot.Ships[WorldIds.PlayerShipId];
            var route = new CargoItineraryPolicy("second_ship", new[] {
                new CargoItineraryStop(economy.Configuration.ShipwrightPortId, new[] {
                    new CargoItineraryCommand(CargoItineraryCommandKind.BuyFromMarket, "planks", 20000) }),
                new CargoItineraryStop(economy.Configuration.SilverPortId, new[] {
                    new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "planks", 20000) }) });
            session.ApplyItinerary(route);
            session.SetAutomationEnabled(true);
            Assert.That(session.Player.Id, Is.EqualTo("player_ship_2"));
            Assert.That(session.Snapshot.Ships[WorldIds.PlayerShipId].Policy, Is.SameAs(starter.Policy));
            Assert.That(session.Snapshot.Ships[WorldIds.PlayerShipId].AutomationEnabled, Is.False);
            var npc = session.Snapshot.Ships[GeneratedWorldFixture.Npc(session.Snapshot)];
            session.SelectShip(npc.Id);
            Assert.That(session.Player.Id, Is.EqualTo("player_ship_2"));
            session.SelectPort(economy.Configuration.ShipwrightPortId);
            session.SetAutomationEnabled(false);
            Assert.That(session.Snapshot.Ships["player_ship_2"].AutomationEnabled, Is.False);
            Assert.That(session.Snapshot.Ships[npc.Id].AutomationEnabled, Is.EqualTo(npc.AutomationEnabled));
            Assert.That(session.Snapshot.Ships[npc.Id].Itinerary, Is.SameAs(npc.Itinerary));
            var saved = session.SaveText();
            session.LoadSaveText(saved);
            Assert.That(session.OwnedShips.Count, Is.EqualTo(2));
            Assert.That(session.SaveText(), Is.EqualTo(saved));
        }

        [Test]
        public void OpeningMarketCannotSupplyAPaidHullOrMillWithoutTheMaterials()
        {
            var session = Session();
            var start = session.Snapshot;
            session.SelectPort(start.Economy.Configuration.ShipwrightPortId);
            Assert.That(session.CommissionShip().Development.Single().Outcome, Is.EqualTo(DevelopmentOutcome.InsufficientStock));
            var mill = start.IndustryBlueprints.Values.Single(b => b.BuildingId == "mill");
            session.SelectPort(mill.EligiblePortIds[0]);
            var preview = start.PreviewBill(session.Player.OwnerId, session.SelectedPortId, mill.Id);
            Assert.That(preview.Lines.Single(l => l.Good == "tools").Missing, Is.EqualTo(10000));
            session.Construct(mill.Id);
            Assert.That(session.Snapshot, Is.SameAs(start));
        }

        [Test]
        public void RepeatedMillConstructionAndFractionalFormattingUseAuthoritativeUnits()
        {
            var session = Session(true);
            var blueprint = session.Snapshot.IndustryBlueprints.Values.Single(b => b.BuildingId == "mill");
            session.SelectPort(blueprint.EligiblePortIds[0]);
            session.Construct(blueprint.Id);
            session.Construct(blueprint.Id);
            Assert.That(session.Snapshot.PrivateFacilities.Values.Count(f => f.Blueprint.Id == blueprint.Id), Is.EqualTo(2));
            Assert.That(session.Quantity(7500), Is.EqualTo("0.75"));
            Assert.That(session.Coins(15001), Is.EqualTo("1.5001"));
            Assert.That(session.WholeOrderQuantity(2), Is.EqualTo(20000));
        }

    }
}
