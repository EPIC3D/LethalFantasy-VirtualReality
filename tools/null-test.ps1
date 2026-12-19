# Headset-less VR test with the SteamVR null driver.
# Enables the null driver, runs the game copy with auto stereo capture, then restores everything:
# SteamVR settings keys, the mod's capture setting, and stops the processes it started.
param(
    [string]$Game = "D:\dev\beta_1.0.3_clean",
    [int]$Seconds = 60,
    [int]$CaptureEvery = 15,
    [switch]$Flat   # run with -novr: flat reference captures, SteamVR untouched
)
$ErrorActionPreference = "Stop"
$vrs = "D:\Program Files (x86)\Steam\config\steamvr.vrsettings"
$cfg = Join-Path $Game "BepInEx\config\com.epicopy.lethalfantasyvr.cfg"
$py = @'
import json, sys
p, on = sys.argv[1], sys.argv[2] == "1"
try: d = json.load(open(p))
except FileNotFoundError: d = {}
s = d.setdefault("steamvr", {})
if on:
    s.update({"requireHmd": False, "forcedDriver": "null", "activateMultipleDrivers": True})
    d["driver_null"] = {"enable": True}
else:
    for k in ("requireHmd", "forcedDriver", "activateMultipleDrivers"): s.pop(k, None)
    d.pop("driver_null", None)
json.dump(d, open(p, "w"), indent=3)
'@
$pyFile = Join-Path $env:TEMP "lfvr_vrsettings.py"
Set-Content -Path $pyFile -Value $py -Encoding utf8

function Stop-SteamVR { Stop-Process -Name vrmonitor,vrdashboard,vrcompositor,vrserver,vrwebhelper,vrstartup -Force -ErrorAction SilentlyContinue; Start-Sleep 3 }
function Set-Capture([int]$s) { if (Test-Path $cfg) { (Get-Content $cfg) -replace '^AutoCaptureSeconds = .*', "AutoCaptureSeconds = $s" | Set-Content $cfg -Encoding utf8 } }

if (Get-Process LethalFantasy -ErrorAction SilentlyContinue) { throw "The game is already running." }
$p = $null
try {
    if (-not $Flat) { Stop-SteamVR; python $pyFile $vrs 1 }
    Set-Capture $CaptureEvery
    Remove-Item (Join-Path $Game "BepInEx\LFVR_capture_*") -ErrorAction SilentlyContinue
    $exe = Join-Path $Game "LethalFantasy.exe"
    if ($Flat) { $p = Start-Process -FilePath $exe -WorkingDirectory $Game -PassThru -ArgumentList "-novr" }
    else { $p = Start-Process -FilePath $exe -WorkingDirectory $Game -PassThru }
    Start-Sleep $Seconds
    Select-String -Path (Join-Path $Game "BepInEx\LogOutput.log") -Pattern "LethalFantasy VR\]|Exception" | Select-Object -First 25 | ForEach-Object { $_.Line }
    Get-ChildItem (Join-Path $Game "BepInEx\LFVR_capture_*") | ForEach-Object { $_.FullName }
}
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    if (-not $Flat) { Stop-SteamVR; python $pyFile $vrs 0 }
    Set-Capture 0
    Remove-Item $pyFile -ErrorAction SilentlyContinue
    "Restored SteamVR settings and capture setting."
}
