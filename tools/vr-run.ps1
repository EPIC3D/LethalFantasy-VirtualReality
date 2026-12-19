# Clean VR test start: SteamVR first (and fully up), then the game. Reports whether VR started.
param([string]$GameDir = "D:\dev\beta_1.0.3_clean", [int]$Timeout = 90)

$steamvr = "D:\Program Files (x86)\Steam\steamapps\common\SteamVR\bin\win64\vrstartup.exe"
$log = Join-Path $GameDir "BepInEx\LogOutput.log"

Get-Process LethalFantasy -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep 2

if (-not (Get-Process vrcompositor -ErrorAction SilentlyContinue)) {
    # half-started leftovers (vrserver without compositor) block a clean start
    Get-Process | Where-Object { $_.Name -match '^vr(server|monitor|dashboard|webhelper|startup)$' } | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep 3
    Write-Host "Starting SteamVR..."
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
