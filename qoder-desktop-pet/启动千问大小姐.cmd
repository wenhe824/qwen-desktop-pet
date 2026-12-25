@echo off
setlocal
set "PET_DIR=%~dp0"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -WindowStyle Hidden -Command "$ErrorActionPreference = 'Stop'; $app = Join-Path $env:LOCALAPPDATA ('QoderGirlWidget\' + [char]0x5343 + [char]0x95EE + [char]0x5927 + [char]0x5C0F + [char]0x59D0 + '.exe'); if (!(Test-Path -LiteralPath $app)) { $app = Join-Path $env:PET_DIR (Split-Path $app -Leaf) }; Start-Process -FilePath $app"
exit /b %errorlevel%
