$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$sdk = (dotnet --list-sdks | Select-Object -Last 1).Split(' ')[0]
$compiler = "$env:ProgramFiles\dotnet\sdk\$sdk\Roslyn\bincore\csc.dll"
$refs = 'mscorlib','System','System.Core','System.Xml','System.Drawing','System.Windows.Forms','System.Runtime.Serialization','System.Xaml','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase'
$argsList = @('/nologo','/nostdlib','/noconfig','/target:winexe','/optimize+','/deterministic+','/utf8output','/codepage:65001','/out:日常清单.exe','/win32manifest:app.manifest')
foreach ($lib in $refs) { $argsList += "/r:$fx\$lib.dll" }
if (Test-Path 'daily.ico') { $argsList += '/win32icon:daily.ico' }
dotnet $compiler @argsList Model.cs Art.cs Panel.cs Planner.cs Program.cs
exit $LASTEXITCODE
