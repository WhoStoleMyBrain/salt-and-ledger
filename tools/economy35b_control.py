"""Build the comparison wrapper over unchanged local 3.5a implementation and DLLs."""
import argparse
import gzip
import json
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess


def prepare(original, binaries, output):
    output.mkdir(parents=True, exist_ok=False)
    for file in (original / 'samples/SaltAndLedger.Demo').glob("Economy35*.cs"):
        if file.name != "Economy35Shocks.cs":
            shutil.copy2(file, output / file.name)
    for dll in ("SaltAndLedger.Simulation.dll", "Newtonsoft.Json.dll"):
        shutil.copy2(binaries / dll, output / dll)
    (output / "Reference.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="SaltAndLedger.Simulation" HintPath="SaltAndLedger.Simulation.dll" />
    <Reference Include="Newtonsoft.Json" HintPath="Newtonsoft.Json.dll" />
  </ItemGroup>
</Project>""", encoding="utf-8")
    (output / "Program.cs").write_text("""using System.IO;
using SaltAndLedger.Simulation;
return Economy35.Run(ContentLoader.Load(File.ReadAllText("data/content.json")), args);
""", encoding="utf-8")
    path = output / "Economy35.cs"
    code = path.read_text(encoding="utf-8")
    code = code.replace('if (suite == "shocks") return Shocks(content.ForExpandingEconomy(), root);', '')
    change = 'File.WriteAllText(path + ".opening", WorldSaveCodec.Save(world));'
    code = code.replace("initial = SaveHash(world);", "initial = SaveHash(world); " + change)
    code = code.replace("final = Hash(save);", 'final = Hash(save); File.WriteAllText(path + ".closing", save);')
    path.write_text(code, encoding="utf-8")
    subprocess.run(["dotnet", "build", str(output), "-c", "Release", "-p:NuGetAudit=false"], check=True)


def compare(lab, target):
    archive = Path("docs/experiments/task-3.5a/metrics.jsonl.gz")
    with gzip.open(archive, "rt", encoding="utf-8") as f:
        matched = [json.loads(next(f)) for _ in range(60)]
    records = []

    def sha(blob):
        return sha256(blob).hexdigest().upper()

    def canonical(path):
        data = json.loads(path.read_text(encoding="utf-8"))
        for k in ["SchemaVersion", "ConfigurationFingerprint", "StateFingerprint"]:
            del data[k]
        return sha(json.dumps(data, separators=(",", ":"), ensure_ascii=False).encode())

    for item in matched:
        if item["Profile"] != "full" or item["Policy"] not in ("neutral", "merchant"):
            continue
        seed, policy = item["Seed"], item["Policy"]
        file = lab / ("original-" + policy) / f"full-{policy}-{seed}.json"
        row = json.loads(file.read_text(encoding="utf-8"))
        a, b = Path(str(file) + ".opening"), Path(str(file) + ".closing")
        if not (row["Initial"] == item["Initial"] == sha(a.read_bytes())
                and row["Final"] == item["Final"] == sha(b.read_bytes())
                and row["Metrics"]["Checks"] == item["Metrics"]["Checks"]):
            raise ValueError(f"3.5a reference changed in {file}")
        records.append(dict(seed=seed, policy=policy, opening=row["Initial"], closing=row["Final"],
                            canonical_opening=canonical(a), canonical_closing=canonical(b)))

    def read(name):
        return {kind: json.loads((lab / ("original-" + kind) / name).read_text(encoding="utf-8"))
                for kind in ("neutral", "merchant")}

    if len(records) != 20:
        raise ValueError("Missing controls")
    target.write_text(json.dumps(dict(manifests=read("manifest-0.json"), performance=read("performance-0.json"),
                                      archive=sha(archive.read_bytes()), records=records), indent=2) + "\n",
                      encoding="utf-8", newline="\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("original", type=Path, help="Local untouched 3.5a source tree")
    parser.add_argument("--collect", type=Path, help="Instead compare reruns under the given lab and write output JSON")
    parser.add_argument("binaries", type=Path)
    parser.add_argument("output", type=Path)
    opts = parser.parse_args()
    if opts.collect:
        compare(opts.collect, opts.output)
    else:
        prepare(opts.original, opts.binaries, opts.output)
