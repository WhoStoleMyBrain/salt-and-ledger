# Run from a checkout already staged with tools/prepare_unity.py.
# Requires Unity CLI and the project's pinned licensed Windows Editor.
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$work = Join-Path $root ('work/35c/unity/reproduction-' + [guid]::NewGuid().ToString('N'))
$project = Join-Path $work 'project'
$clean = Join-Path $work 'clean'
$trial = Join-Path $work 'trial'
Write-Output "Retaining the isolated projects, logs and private slots in $work"
foreach ($copy in $project, $clean, $trial) {
    New-Item -ItemType Directory -Path $copy -ErrorAction Stop | Out-Null
    foreach ($folder in 'Assets','Packages','ProjectSettings') {
        $dest = New-Item -ItemType Directory -Path (Join-Path $copy $folder) -ErrorAction Stop
        Get-ChildItem -LiteralPath (Join-Path $root "unity/$folder") -Force |
            Where-Object { $_.Name -notin '_Recovery','_Recovery.meta' } |
            Copy-Item -Destination $dest.FullName -Recurse -ErrorAction Stop
    }
}
# Build a playable copy from ordinary scene sources. Never inject test code here.
unity run $clean --format json --log-file "$work/clean.log" --no-tail -- -job-worker-count 1 -executeMethod SaltAndLedger.UnityHost.Editor.ArchipelagoLabBuild.BuildWindowsMono
if ($LASTEXITCODE -ne 0) { throw "Windows player build failed. Inspect $work/clean.log" }
Write-Output "Launch $clean/Builds/ArchipelagoLab/Windows/SaltAndLedger.ArchipelagoLab.exe"
# A separate C3 development copy uses the same DLL, other save paths and no observer.
python "$PSScriptRoot/trial.py" "$trial"
if ($LASTEXITCODE -ne 0) { throw 'Development copy setup failed.' }
unity run $trial --format json --log-file "$work/trial.log" --no-tail -- -job-worker-count 1 -executeMethod SaltAndLedger.UnityHost.Editor.BuildC3.Build
if ($LASTEXITCODE -ne 0) { throw "C3 build failed. Inspect $work/trial.log" }
Write-Output "C3 launch path $trial/Builds/ArchipelagoLab/Windows/SaltAndLedger.ArchipelagoLab.exe"
unity test $trial --mode PlayMode --filter C3TrialTests --output "$work/trial-test.xml" --format json -- -job-worker-count 1 -logFile "$work/trial-test.log"
if ($LASTEXITCODE -ne 0) { throw 'C3 test failed.' }
Get-FileHash -LiteralPath "$project/Assets/Generated/Simulation/SaltAndLedger.Simulation.dll" -ErrorAction Stop
$failed = @()
foreach ($mode in 'EditMode','PlayMode') {
    unity test $project --mode $mode --output "$work/$mode.xml" --format json -- -job-worker-count 2 -logFile "$work/$mode.log"
    if ($LASTEXITCODE -ne 0) { $failed += $mode }
}

# Compile the observer only into this development copy.
Copy-Item -LiteralPath "$PSScriptRoot/Unity35cProbe.cs" -Destination "$project/Assets/SaltAndLedger/Runtime/ArchipelagoLab" -ErrorAction Stop
unity run $project --format json --log-file "$work/build.log" --no-tail -- -job-worker-count 1 -executeMethod SaltAndLedger.UnityHost.Editor.ArchipelagoLabBuild.BuildWindowsMono
if ($LASTEXITCODE -ne 0) { throw "Windows player build failed. Inspect $work/build.log" }
$exe = Join-Path $project 'Builds/ArchipelagoLab/Windows/SaltAndLedger.ArchipelagoLab.exe'
foreach ($resolution in '1366x768','1920x1080') {
    $width,$height = $resolution.Split('x')
    $dest = Join-Path $work $resolution
    New-Item -ItemType Directory -Path $dest -ErrorAction Stop | Out-Null
    $arguments = @('-screen-fullscreen','0','-force-d3d11','-popupwindow','-screen-width',$width,'-screen-height',$height,
        '-logFile',('"' + $dest + '/player.log"'),'-check35c',('"' + $dest + '"'))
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
            $case.concerns.Count -or $case.checks.Count -ne 63 -or $captures.Count -ne 14 -or
            $case.measurements.goodsSelected -ne 39 -or $case.measurements.cargo -ne 20000) {
            $failed += $case.label
        }
    }
}
Write-Output "Inspect the captured PNG files and checks.json for each size in $work"
if ($failed.Count -gt 0) { throw ('Review failures in ' + ($failed -join ', ')) }
