# Builds app\Dora.exe with the C# compiler that ships with Windows. Nothing to install.
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("$net\WPF\PresentationCore.dll", "$net\WPF\PresentationFramework.dll", "$net\WPF\WindowsBase.dll",
    "System.Xaml.dll", "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll", "System.Web.Extensions.dll")
$opts = @("/nologo", "/target:winexe", "/optimize+", "/warn:4", "/platform:x64", "/out:$root\app\Dora.exe", "/win32icon:$root\app\dora.ico")
foreach ($r in $refs) { $opts += "/reference:$r" }
$opts += (Get-ChildItem "$root\src\*.cs").FullName
& "$net\csc.exe" $opts
if ($LASTEXITCODE -eq 0) { "Built $root\app\Dora.exe" }
exit $LASTEXITCODE
