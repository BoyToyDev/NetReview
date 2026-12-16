$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$asm=[Reflection.Assembly]::LoadFile((Resolve-Path (Join-Path $PSScriptRoot '../dist/NetReview.exe')).Path)
$method=$asm.GetType('App').GetMethod('RefreshLog',[Reflection.BindingFlags]'NonPublic,Static')
$b=New-Object Windows.Controls.TextBox
$b.Height=190;$b.Width=300;$b.VerticalScrollBarVisibility='Auto';$b.IsReadOnly=$true
$size=New-Object Windows.Size(300,190);$rect=New-Object Windows.Rect(0,0,300,190)
function LayoutLog {1..3 | ForEach-Object {$b.Measure($size);$b.Arrange($rect);$b.UpdateLayout(); [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)}}
function UpdateLog([string]$s,[bool]$prepend=$false){$method.Invoke($null,@($b.psobject.BaseObject,$s,$prepend));LayoutLog; "$($b.VerticalOffset) $($b.ExtentHeight) $($b.ViewportHeight) $($b.SelectedText)"}
$lines=(1..150 | ForEach-Object {"Test row $_"}) -join "`r`n"
$hostPanel=[Windows.Interop.HwndSource]::new([Windows.Interop.HwndSourceParameters]@{WindowName="Test";Width=300;Height=190;WindowStyle=0});$hostPanel.RootVisual=$b;$b.Text=$lines;LayoutLog
$b.ScrollToVerticalOffset(300); LayoutLog;$y=$b.VerticalOffset
if($y -lt 100){throw "layout $y $($b.ExtentHeight) $($b.ViewportHeight)"}
$b.Select($lines.IndexOf('Test row 24'),11)
UpdateLog ($lines+"`r`nnext")
if($b.VerticalOffset -ne $y){throw "append"}
UpdateLog ("header`r`n"+$lines)
if($b.VerticalOffset -le $y -or $b.SelectedText -ne 'Test row 24'){throw 'middle'}
$y=$b.VerticalOffset;UpdateLog ("new event`r`n"+$b.Text) $true
if($b.VerticalOffset -le $y){throw 'events'}
$b.Select(0,0);$b.ScrollToEnd();LayoutLog
UpdateLog ($b.Text+"`r`nmore`r`nmore")
if([Math]::Abs($b.VerticalOffset+$b.ViewportHeight-$b.ExtentHeight) -gt 1){throw 'end'}
$b.ScrollToHome();LayoutLog
UpdateLog ($b.Text+"`r`nmore")
if($b.VerticalOffset -gt 0){throw 'top'}





$hostPanel.Dispose()
