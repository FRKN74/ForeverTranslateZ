# Compile ForeverTranslateZ.exe and ForeverHub_Updater.exe with embedded FTZ icon
$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

Stop-Process -Name "ForeverTranslate","ForeverTranslateZ","ForeverHub_Updater" -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

& $csc /nologo /target:winexe /optimize+ /unsafe `
  /win32icon:tools\ftz.ico `
  /r:System.Windows.Forms.dll `
  /r:System.Drawing.dll `
  /r:System.IO.Compression.FileSystem.dll `
  /out:ForeverTranslateZ.exe `
  tools\ForeverTranslateApp.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $csc /nologo /target:winexe /optimize+ `
  /win32icon:tools\hub_f.ico `
  /r:System.Windows.Forms.dll `
  /r:System.Drawing.dll `
  /r:System.IO.Compression.FileSystem.dll `
  /out:ForeverHub_Updater.exe `
  tools\ForeverHubUpdater.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-Item ForeverTranslateZ.exe, ForeverHub_Updater.exe | Select-Object Name, @{N="SizeKB";E={[math]::Round($_.Length/1KB,1)}}
