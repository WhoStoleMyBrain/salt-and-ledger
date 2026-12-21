# Run from a checkout already staged with tools/prepare_unity.py.
# Requires Unity CLI and the project's pinned licensed Windows Editor.
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$work = Join-Path $root ('work/35b/unity/reproduction-' + [guid]::NewGuid().ToString('N'))
$project = Join-Path $work 'project'
New-Item -ItemType Directory -Path $project -ErrorAction Stop | Out-Null
Write-Output "Retaining the isolated project, logs and private slots in $work"
foreach ($folder in 'Assets','Packages','ProjectSettings') {
    Copy-Item -LiteralPath (Join-Path $root "unity/$folder") -Destination $project -Recurse -ErrorAction Stop
}
Get-FileHash -LiteralPath "$project/Assets/Generated/Simulation/SaltAndLedger.Simulation.dll" -ErrorAction Stop
$failed = @()
foreach ($mode in 'EditMode','PlayMode') {
    unity test $project --mode $mode --output "$work/$mode.xml" --format json -- -job-worker-count 2 -logFile "$work/$mode.log"
    if ($LASTEXITCODE -ne 0) { $failed += $mode }
}

# Compile the observer only into this development copy.
Copy-Item -LiteralPath "$PSScriptRoot/Unity35bProbe.cs" -Destination "$project/Assets/SaltAndLedger/Runtime/ArchipelagoLab" -ErrorAction Stop
unity run $project --format json --log-file "$work/build.log" --no-tail -- -job-worker-count 2 -executeMethod SaltAndLedger.UnityHost.Editor.ArchipelagoLabBuild.BuildWindowsMono
if ($LASTEXITCODE -ne 0) { throw "Windows player build failed. Inspect $work/build.log" }
$exe = Join-Path $project 'Builds/ArchipelagoLab/Windows/SaltAndLedger.ArchipelagoLab.exe'
foreach ($resolution in '1366x768','1920x1080') {
    $width,$height = $resolution.Split('x')
    $dest = Join-Path $work $resolution
    New-Item -ItemType Directory -Path $dest -ErrorAction Stop | Out-Null
    $arguments = @('-screen-fullscreen','0','-force-d3d11','-popupwindow','-screen-width',$width,'-screen-height',$height,
        '-logFile',('"' + $dest + '/player.log"'),'-check35b',('"' + $dest + '"'))
    $process = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -ArgumentList $arguments -PassThru
    if (!$process.WaitForExit(900000)) { throw "Inspect $dest/player.log. The player remains open." }
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$dest/checks.json")) {
        $failed += $resolution
        continue
    }
    $cases = Get-Content -LiteralPath "$dest/checks.json" -Raw | ConvertFrom-Json
    if (@($cases).Count -ne 4) { $failed += $resolution }
    foreach ($case in $cases) {
        $captures = @(Get-ChildItem -LiteralPath $dest -Filter ($case.label + '-*.png'))
        if ($case.width -ne $width -or $case.height -ne $height -or $case.failure -or $case.errors.Count -or
            $case.concerns.Count -or $case.checks.Count -ne 47 -or $captures.Count -ne 11 -or
            $case.measurements.goodsSelected -ne 39 -or $case.measurements.cargo -ne 20000) {
            $failed += $case.label
        }
    }
}
Write-Output "Inspect the captured PNG files and checks.json for each size in $work"
if ($failed.Count -gt 0) { throw ('Review failures in ' + ($failed -join ', ')) }
