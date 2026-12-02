param([ValidateSet('Start','Stop')][string]$Action = 'Start')
$ErrorActionPreference = 'Stop'
if ($Action -eq 'Stop') {
    try { $signal = [Threading.EventWaitHandle]::OpenExisting('Local\IdlePageCodexStop') }
    catch [Threading.WaitHandleCannotBeOpenedException] { return }
    try { [void]$signal.Set() } finally { $signal.Dispose() }
    return
}
$project = Join-Path $PSScriptRoot 'window/IdlePage.Reader.csproj'
$exe = Join-Path $PSScriptRoot 'window/bin/Release/net10.0-windows/IdlePage.Reader.exe'
try { $active = [Threading.Mutex]::OpenExisting('Local\IdlePageCodexReader') }
catch [Threading.WaitHandleCannotBeOpenedException] { $active = $null }
if ($active) { $active.Dispose(); Write-Output 'Reader already running.'; return }
dotnet build $project -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Reader build failed.' }
Start-Process -FilePath $exe -WindowStyle Hidden
