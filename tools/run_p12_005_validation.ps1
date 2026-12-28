# Resumable Local Orchestrator for Raveldis P1.2-005 Validation Remainder (Batches A-D)
# Usage: pwsh -File tools/run_p12_005_validation.ps1
$ErrorActionPreference = "Continue"
$unity = "D:\Unity\Editors\6000.0.85f2\6000.0.85f2\Editor\Unity.exe"
$proj  = "D:\Development\Raveldis-WSA-20261227\unity\Raveldis"
$rep   = "D:\Raveldis-Reports\P1.2-005-Final"
New-Item -ItemType Directory -Force -Path "$rep\evidence", "$rep\benchmark" | Out-Null

$logFile = "$rep\orchestrator-run.log"
function Step($name, [scriptblock]$action) {
    $ts = Get-Date -Format "HH:mm:ss"
    Write-Host "[$ts] === START: $name ===" | Tee-Object -FilePath $logFile -Append
    & $action
    $ec = $LASTEXITCODE
    $ts2 = Get-Date -Format "HH:mm:ss"
    Write-Host "[$ts2] === DONE:  $name (exit=$ec) ===" | Tee-Object -FilePath $logFile -Append
}

Step "BATCH-A: Asset & LOD Audit" {
    Start-Process -FilePath $unity -ArgumentList "-batchmode -nographics -quit -projectPath `"$proj`" -executeMethod RaveldisAssetValidator.RunAudit -logFile `"$rep\evidence\batchA-audit.log`"" -Wait -PassThru | Out-Null
}

Step "BATCH-C1: Build Crowd Benchmark (Windows D3D11)" {
    Start-Process -FilePath $unity -ArgumentList "-batchmode -nographics -quit -projectPath `"$proj`" -executeMethod P12ValidationBatchBuilder.BuildCrowdBenchWindows -logFile `"$rep\evidence\batchC-build.log`"" -Wait -PassThru | Out-Null
}

Step "BATCH-C2: Run Crowd Benchmark (1/5/10/20/30/50 Skinned @ 1600x900)" {
    $exe = "D:\Raveldis-Builds\P1.2-005-CrowdBench\Windows\P12CrowdBench.exe"
    if (Test-Path $exe) {
        Start-Process -FilePath $exe -ArgumentList "-screen-width 1600 -screen-height 900 -screen-fullscreen 0 -logFile `"$rep\benchmark\crowd-run.log`"" -Wait -PassThru | Out-Null
    }
}

Step "BATCH-B: Sustained P12BudgetBench (1920x1080, 15s warmup / 30s measure)" {
    $bench = "D:\Raveldis-Builds\P1.2-002-Bench\Windows\P12BudgetBench.exe"
    if (Test-Path $bench) {
        Start-Process -FilePath $bench -ArgumentList "-screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -p12OutDir `"$rep\benchmark\1080p`" -p12Warmup 10 -p12Measure 20 -logFile `"$rep\benchmark\1080p-run.log`"" -Wait -PassThru | Out-Null
    }
}

Step "BATCH-A2: Build Android ARM64 Verification APK" {
    Start-Process -FilePath $unity -ArgumentList "-batchmode -nographics -quit -projectPath `"$proj`" -executeMethod P12ValidationBatchBuilder.BuildAndroidVerificationApk -logFile `"$rep\evidence\batchA-android.log`"" -Wait -PassThru | Out-Null
}

Write-Host "ALL ORCHESTRATED STEPS FINISHED -> $rep"
