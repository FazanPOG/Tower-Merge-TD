# Runs PlayMode tests in batch mode. Close the Unity Editor on this project first (batch mode needs the project lock).
#   .\Tools\RunTests.ps1                         # fast suite (~2-5 min): save progress + gameplay rules
#   .\Tools\RunTests.ps1 -Autoplay               # + bots play every level (~45 min)
#   .\Tools\RunTests.ps1 -Autoplay -Levels 2-10 -Profiles GunOnly
param(
    [string]$UnityPath = "E:\Unity\Editor\2022.3.45f1\Editor\Unity.exe",
    [string]$OutDir = (Join-Path $PSScriptRoot "..\Logs\Tests"),
    [switch]$Autoplay,
    [string]$Levels = "",
    [string]$Profiles = "GunOnly,Mixed"
)

$projectPath = Resolve-Path (Join-Path $PSScriptRoot "..")
New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir = Resolve-Path $OutDir

$arguments = @(
    "-batchmode", "-projectPath", "`"$projectPath`"",
    "-runTests", "-testPlatform", "PlayMode", "-assemblyNames", "Assembly-CSharp",
    "-testResults", "`"$OutDir\results.xml`"",
    "-logFile", "`"$OutDir\unity.log`""
)

if ($Autoplay) {
    $env:TMTD_AUTOPLAY = "1"
    $env:TMTD_OUT = "$OutDir"
    $env:TMTD_PROFILES = $Profiles
    if ($Levels) { $env:TMTD_LEVELS = $Levels } else { Remove-Item Env:TMTD_LEVELS -ErrorAction SilentlyContinue }
}
else {
    Remove-Item Env:TMTD_AUTOPLAY -ErrorAction SilentlyContinue
}

$process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -Wait -PassThru -NoNewWindow
[xml]$results = Get-Content "$OutDir\results.xml"
$run = $results.'test-run'
Write-Output "Passed: $($run.passed)  Failed: $($run.failed)  Skipped: $($run.skipped)  (exit $($process.ExitCode))"
$results.SelectNodes("//test-case[@result='Failed']") | ForEach-Object {
    Write-Output ("FAIL {0}: {1}" -f $_.name, ($_.failure.message.InnerText -replace '\s+', ' ').Substring(0, [Math]::Min(160, ($_.failure.message.InnerText -replace '\s+', ' ').Length)))
}
Write-Output "Log: $OutDir\unity.log"
exit $process.ExitCode
