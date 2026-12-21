// Editor only. Installed solely by trial.py in a fresh, isolated development copy.
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SaltAndLedger.UnityHost.Editor
{
    public static class BuildC3
    {
        public static void Build()
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "..", ".isolated-35c-trial")))
                throw new BuildFailedException("Use trial.py in a fresh isolated copy.");
            PlayerSettings.companyName = "SaltAndLedgerPlaytests";
            PlayerSettings.productName = "SaltAndLedger-35c-C3";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "org.saltandledger.playtest.c3");
            ArchipelagoLabBuild.BuildWindowsMono();
        }
    }
}
