param([string]$Version = '1.0.4')
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Use a numeric x.y.z version' }
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "dist\v$Version"
$null = New-Item -Path $out -ItemType Directory -Force
$items = @()
foreach ($entry in @(@('qwen','Qianwen'), @('qoder','Qoder'))) {
    $project = Join-Path $root ($entry[0] + '-desktop-pet')
    $file = Join-Path $out ("QwenLady-" + $entry[1] + "-v$Version.exe")
    & (Join-Path $project 'build.ps1') -OutputPath $file | Out-Null
    if ((Get-Item $file).VersionInfo.FileVersion -ne "$Version.0") { throw "Check assembly version: $file" }
    $info = [Diagnostics.ProcessStartInfo]::new($file, '--self-test')
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $proc = [Diagnostics.Process]::Start($info)
    if (!$proc.WaitForExit(20000) -or $proc.ExitCode -ne 0) { throw "Failed self-test: $file ($($proc.ExitCode))" }
    Write-Host "Self-test passed: $file"
    $items += $file
}
$zip = Join-Path $out "QwenLady-All-v$Version.zip"
Compress-Archive -LiteralPath ($items + @((Join-Path $root 'LICENSE'), (Join-Path $root 'README.md'), (Join-Path $root 'docs'), (Join-Path $root 'ASSETS.md'), (Join-Path $root 'THIRD_PARTY_NOTICES.md'), (Join-Path $root 'LICENSES'))) -DestinationPath $zip -Force
$items += $zip
$items | ForEach-Object {
    (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + (Split-Path $_ -Leaf)
} | Set-Content -Encoding Ascii -LiteralPath (Join-Path $out 'SHA256SUMS.txt')
