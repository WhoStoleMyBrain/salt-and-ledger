// Only in the isolated project's existing PlayMode test assembly.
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
    public sealed class C3TrialTests
    {
        [UnityTest]
        public IEnumerator IsolatedMenuPreviewOpeningDayAndRetry()
        {
            yield return SceneManager.LoadSceneAsync("ArchipelagoLab", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindAnyObjectByType<ArchipelagoLabController>();
            var root = controller.Root;
            void Press(string name)
            {
                var button = root.Q<Button>(name);
                Assert.That(button.enabledInHierarchy, Is.True, name);
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = button;
                    button.SendEvent(submit);
                }
            }

            Assert.That(RunIdentity.DefaultLocalIncomeRate, Is.Zero, "Unchanged production simulation.");
            Press("sandboxMenuButton");
            root.Q<TextField>("seedField").value = "42";
            root.Q<DropdownField>("charterPicker").value = RunScenario.GetCharter(RunScenario.IndustrialCharter).Name;
            Assert.That(controller.SetupIdentity.LocalIncomeRate, Is.EqualTo(1600));
            Press("previewWorldButton");
            Assert.That(controller.CommissionPreview.RunIdentity.LocalIncomeRate, Is.EqualTo(1600));
            Assert.That(controller.CommissionPreview.Ports.Values.All(p => p.Flows.LocalIncome == 0), Is.True);
            Press("commissionMapBackButton"); Press("startRunButton");
            var s = controller.Session;
            Assert.That(s.Identity.LocalIncomeRate, Is.EqualTo(1600));
            var port = s.Player.DockedPortId;
            Assert.That(s.Snapshot.Ports[port].City.Population, Is.EqualTo(55));
            Press("nextDayButton"); Press("port_" + port); Press("modeEconomy");
            Assert.That(s.Snapshot.Towns[port].LocalIncome, Is.EqualTo(88000));
            Assert.That(s.Snapshot.Ports[port].Flows.LocalIncome, Is.EqualTo(88000));
            Assert.That(root.Q<Label>("economyHouseholds").text, Does.Contain("Local income 8.8"));
            var saved = s.SaveText();
            s.LoadSaveText(saved);
            Assert.That(s.SaveText(), Is.EqualTo(saved));
            Press("modeMap"); Press("menuButton"); Press("restartRunButton"); Press("confirmAcceptButton");
            Assert.That(s.Identity.LocalIncomeRate, Is.EqualTo(1600));
            Assert.That(s.Snapshot.Day, Is.Zero);
            Assert.That(s.Snapshot.Ports[port].Flows.LocalIncome, Is.Zero);
        }
    }
}
