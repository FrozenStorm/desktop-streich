# Baut DesktopStreich.exe mit dem C#-Compiler, der in Windows bereits enthalten ist (C# 5, .NET Framework 4.8).
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$fw  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

$refs = @("$fw\WPF\WindowsBase.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\PresentationFramework.dll",
          "$fw\WPF\UIAutomationClient.dll", "$fw\WPF\UIAutomationTypes.dll",
          "$fw\System.Core.dll", "$fw\System.Xaml.dll", "$fw\System.Drawing.dll") | ForEach-Object { "/r:$_" }
$src = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Recurse -Filter *.cs | ForEach-Object FullName

& $csc /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /codepage:65001 `
    "/win32manifest:$PSScriptRoot\src\app.manifest" "/out:$bin\DesktopStreich.exe" $refs $src
if ($LASTEXITCODE) { exit $LASTEXITCODE }
"Fertig: $bin\DesktopStreich.exe"

if ($Test) {
    & $csc /nologo /target:exe /platform:x64 /codepage:65001 "/win32manifest:$PSScriptRoot\src\app.manifest" `
        "/out:$bin\Vergleich.exe" "/r:$fw\System.Drawing.dll" "$PSScriptRoot\tests\Vergleich.cs"
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    & "$bin\Vergleich.exe" "$bin\DesktopStreich.exe" $bin
    exit $LASTEXITCODE
}
