param([switch]$Console, [string]$OutputPath = (Join-Path $PSScriptRoot '千问大小姐.exe'))

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$assets = Join-Path (Split-Path -Parent $root) 'qwen-desktop-pet-assets'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$references = @(
    'Microsoft.CSharp.dll', 'System.Runtime.WindowsRuntime.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Xaml.dll', 'System.Web.Extensions.dll',
    'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll',
    'WPF\UIAutomationClient.dll', 'WPF\UIAutomationTypes.dll'
) | ForEach-Object { Join-Path $framework $_ }

$references += (Get-Item "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\*\System.Runtime.dll").FullName
$references += 'Foundation','Media','Graphics','Storage','Globalization' | ForEach-Object { "$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
$destination = $OutputPath
$argsForCompiler = @(
    '/nologo', '/utf8output', '/codepage:65001', $(if ($Console) {'/target:exe'} else {'/target:winexe'}), '/platform:x64', '/optimize+',
    "/out:$destination",
    ("/win32manifest:" + (Join-Path $root 'QoderGirl.manifest')),
    ("/resource:" + (Join-Path $root 'PetView.xaml') + ",PetView.xaml"),
    ("/resource:" + (Join-Path $root 'SettingsView.xaml') + ",SettingsView.xaml"),
    ("/resource:" + (Join-Path $assets 'qwen-idle.png') + ",QwenIdle.png"),
    ("/resource:" + (Join-Path $assets 'qwen-proud.png') + ",QwenProud.png"),
    ("/resource:" + (Join-Path $assets 'qwen-sad.png') + ",QwenSad.png")
)
$argsForCompiler += $references | ForEach-Object { "/r:$_" }
$argsForCompiler += 'PetAssets.cs', 'HostWindow.cs', 'QuotaReader.cs', 'SettingsWindow.cs', 'PetWindow.cs' | ForEach-Object { Join-Path $root $_ }
$argsForCompiler += Join-Path (Split-Path -Parent $root) 'shared\QuotaFields.cs'
$repo = Split-Path -Parent $root
$argsForCompiler += Join-Path $repo 'shared\AboutWindow.cs'
$argsForCompiler += Join-Path $repo 'shared\LaunchRetry.cs'
$argsForCompiler += Join-Path $repo 'shared\DesktopLink.cs'
$argsForCompiler += Join-Path $repo 'shared\ReleaseCheck.cs'
foreach ($path in 'shared\AboutView.xaml', 'LICENSE', 'ASSETS.md', 'THIRD_PARTY_NOTICES.md', 'LICENSES\CC-BY-NC-SA-4.0.txt') {
    $argsForCompiler += "/resource:$(Join-Path $repo $path),$(Split-Path $path -Leaf)"
}
& (Join-Path $framework 'csc.exe') @argsForCompiler
if ($LASTEXITCODE -ne 0) { throw "The compiler returned $LASTEXITCODE." }
Get-Item -LiteralPath $destination | Select-Object FullName, Length
