"""Install the C3 playtest in a disposable copy. The staged simulation stays byte-identical."""
import argparse
from pathlib import Path
import shutil


def prepare(project):
    scripts = Path(__file__).resolve().parent
    root = scripts.parents[3]
    target = project.resolve()
    target.relative_to((root / "work" / "35c" / "unity").resolve())
    if target.name != "trial" or (target / ".isolated-35c-trial").exists():
        raise ValueError("Supply the freshly copied isolated trial project")
    if list((target / "Assets").rglob("*Probe.cs")):
        raise ValueError("Never add a test observer to the playable project")
    folder = Path("Assets/SaltAndLedger")
    runtime = folder / "Runtime/ArchipelagoLab"
    # Both menu paths select the same supported trial. A loaded run and its
    # retry continue to use their own identity, including an explicit zero.
    changes = {
        "ArchipelagoRunSetup.cs": [
            ("generationConfiguration: setupConfiguration) : null;",
             "generationConfiguration: setupConfiguration, localIncomeRate: 1600) : null;"),
            ("Expanding Economy · Seed ", "C3 · 0.16 local income · Seed "),
        ],
        "ArchipelagoCommission.cs": [
            ("generationConfiguration: setupIdentity.GenerationConfiguration);",
             "generationConfiguration: setupIdentity.GenerationConfiguration, localIncomeRate: setupIdentity.LocalIncomeRate);"),
        ],
        "ArchipelagoLabSession.cs": [
            ("RunScenario.MerchantCharter, generationConfiguration: defaultGenerationConfiguration)",
             "RunScenario.MerchantCharter, generationConfiguration: defaultGenerationConfiguration, localIncomeRate: 1600)"),
        ],
        "ArchipelagoRunExperience.cs": [
            ("new RunIdentity(challengeId, charterId)", "new RunIdentity(challengeId, charterId, localIncomeRate: 1600)"),
        ],
    }
    prepared = {}
    for filename, replacements in changes.items():
        dest = target / runtime / filename
        if not dest.resolve().is_relative_to(target) or dest.is_symlink() or dest.stat().st_nlink != 1:
            raise ValueError("Expected an independent copy of the project sources")
        data = (root / "unity" / runtime / filename).read_bytes()
        if dest.read_bytes() != data:
            raise ValueError(f"{filename} is stale or already edited")
        for before, after in replacements:
            if data.count(before.encode()) != 1:
                raise ValueError(f"Check the development override in {filename}")
            data = data.replace(before.encode(), after.encode())
        prepared[dest] = data
    for dest, data in prepared.items():
        dest.write_bytes(data)
    for dest, name in (("Editor", "BuildC3.cs"), ("Tests/PlayMode", "C3TrialTests.cs")):
        shutil.copy2(scripts / name, target / folder / dest / name)
    (target / ".isolated-35c-trial").write_text("C3 only\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    prepare(parser.parse_args().project)
