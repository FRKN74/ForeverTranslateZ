# Compile ForeverTranslateZ.exe and ForeverHub_Updater.exe using built-in .NET Framework 4.x csc.exe
$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

Stop-Process -Name "ForeverTranslate","ForeverTranslateZ","ForeverHub_Updater" -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

& $csc /nologo /target:winexe /optimize+ /unsafe `
  /r:System.Windows.Forms.dll `
  /r:System.Drawing.dll `
  /r:System.IO.Compression.FileSystem.dll `
  /out:ForeverTranslateZ.exe `
  tools\ForeverTranslateApp.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $csc /nologo /target:winexe /optimize+ `
  /r:System.Windows.Forms.dll `
  /r:System.Drawing.dll `
  /r:System.IO.Compression.FileSystem.dll `
  /out:ForeverHub_Updater.exe `
  tools\ForeverHubUpdater.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-Item ForeverTranslateZ.exe, ForeverHub_Updater.exe | Select-Object Name, @{N="SizeKB";E={[math]::Round($_.Length/1KB,1)}}
