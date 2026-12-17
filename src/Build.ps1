$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -Type Directory -Force ..\dist | Out-Null
& "$fx\csc.exe" /nologo /optimize+ /target:winexe /platform:x64 /win32icon:NetReview.ico /win32manifest:app.manifest /out:..\dist\NetReview.exe /r:"$fx\WPF\PresentationFramework.dll" /r:"$fx\WPF\PresentationCore.dll" /r:"$fx\WPF\WindowsBase.dll" /r:System.ServiceProcess.dll /r:System.Runtime.Serialization.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /resource:Main.xaml,Main.xaml *.cs
if($LASTEXITCODE){throw 'Build failed'}
} finally {Pop-Location}
