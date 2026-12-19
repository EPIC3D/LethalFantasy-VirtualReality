# Clean VR test start: SteamVR first (and fully up), then the game. Reports whether VR started.
param([string]$GameDir = "D:\dev\beta_1.0.3_clean", [int]$Timeout = 90)

$steamvr = "D:\Program Files (x86)\Steam\steamapps\common\iVRy\bin\win64\iVRyLauncher.exe"   # iVRy starts SteamVR itself
$log = Join-Path $GameDir "BepInEx\LogOutput.log"

Get-Process LethalFantasy -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep 2

if ($true) {
    # always restart SteamVR: resets the iVRy demo timer (and half-started leftovers block a clean start)
    $vr = { Get-Process | Where-Object { $_.Name -match '^vr(server|monitor|dashboard|webhelper|startup|compositor)$' -or $_.Name -match '^ivry' } }
    if (& $vr) {
        Start-Process "vrmonitor://quitsteamvr" -ErrorAction SilentlyContinue   # graceful quit first
        $t = 0; while ((& $vr) -and $t -lt 20) { Start-Sleep 1; $t++ }
        & $vr | Stop-Process -Force -ErrorAction SilentlyContinue                # leftovers, compositor included
    }
    Start-Sleep 5
    Write-Host "Starting iVRy (it starts SteamVR)..."
    Start-Process $steamvr
    $t = 0
    while (-not (Get-Process vrcompositor -ErrorAction SilentlyContinue) -and $t -lt $Timeout) { Start-Sleep 2; $t += 2 }
    if ($t -ge $Timeout) { Write-Host "SteamVR did not come up."; exit 1 }
    Start-Sleep 10   # let the HMD driver (iVRy) settle
}
Write-Host "SteamVR running. Starting game..."

Start-Process (Join-Path $GameDir "LethalFantasy.exe") -WorkingDirectory $GameDir
$t = 0
while ($t -lt $Timeout) {
    Start-Sleep 3; $t += 3
    if (-not (Get-Process LethalFantasy -ErrorAction SilentlyContinue)) { Write-Host "Game exited."; exit 1 }
    $l = Select-String $log -Pattern "No OpenXR|VR host \(re\)created|Perf:" -ErrorAction SilentlyContinue | Select-Object -Last 1
    if ($l) { Write-Host $l.Line; if ($l.Line -match "No OpenXR") { exit 1 } else { exit 0 } }
}
Write-Host "No VR status in the log yet."
