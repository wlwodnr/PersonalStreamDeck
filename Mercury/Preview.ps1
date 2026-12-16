using namespace System.Windows.Forms
param([ValidateRange(1,4)][int]$StartLayout=1)
Add-Type -AssemblyName System.Windows.Forms
$ErrorActionPreference='Stop'
$refs=[Form].Assembly.GetReferencedAssemblies().Name | Where-Object {$_ -match 'Windows|Drawing|ComponentModel'}
Add-Type -Path "$PSScriptRoot/TouchPanel.cs" -ReferencedAssemblies (@('System.Windows.Forms')+$refs)
$screen=[Screen]::AllScreens | Where-Object { !$_.Primary -and $_.Bounds.Width -eq 1024 -and $_.Bounds.Height -eq 600 }
if (@($screen).Count -ne 1){throw 'Expected one 1024x600 secondary screen'}
$photos=foreach($n in 1..4){[Drawing.Bitmap]::new("$PSScriptRoot/D-$n.png")}
$form=[TouchPanel]::new()
$form.FormBorderStyle='None'
$form.StartPosition='Manual'
$form.Bounds=$screen.Bounds
$form.BackgroundImageLayout='None'
$grid=[Drawing.Rectangle]::new(348,148,660,368)
$names='기본','게임','작업'
$layouts=@(($StartLayout-1),1,2)
$script:profile=0
$script:origin=$null
$script:offset=0
$track=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#292738'))
$active=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#5266eb'))
$label=[Drawing.Font]::new('Malgun Gothic',20,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$format=[Drawing.StringFormat]::new()
$format.Alignment=$format.LineAlignment='Center'
function Draw-Pill($graphics,$brush,$x,$width){
 $path=[Drawing.Drawing2D.GraphicsPath]::new()
 $path.AddArc($x,528,56,56,90,180)
 $path.AddArc(($x+$width-56),528,56,56,270,180)
 $path.CloseFigure()
 $graphics.FillPath($brush,$path)
 $path.Dispose()
}
$timer=[Timer]::new()
$timer.Interval=350
$timer.Add_Tick({$timer.Stop();$script:hit=$null;$form.Invalidate()})
function Show-Layout([int]$index){
 $script:v=($index+4)%4
 $script:hit=$null
 $layouts[$script:profile]=$script:v
 $form.Text="Mercury D-$($script:v+1) - $($names[$script:profile])"
 $form.BackgroundImage=$photos[$script:v]
 $form.Invalidate()
}
Show-Layout $layouts[0]
$motion=[Timer]::new()
$motion.Interval=15
$clock=[Diagnostics.Stopwatch]::new()
function Update-Page {
 $t=[Math]::Min(1.0,$clock.Elapsed.TotalMilliseconds/160.0)
 $script:offset=$script:startOffset*[Math]::Pow(1-$t,3)
 if($t -ge 1){
  $motion.Stop()
  $script:offset=0
 }
 $form.Invalidate()
}
$motion.Add_Tick({Update-Page})
$form.Add_Paint({param($sender,$e)
 $g=$e.Graphics
 $g.SmoothingMode='AntiAlias'
 $g.TextRenderingHint='AntiAliasGridFit'
 $bg=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#171721'))
 if($script:offset -ne 0){
  $state=$g.Save()
  $g.SetClip($grid)
  $g.FillRectangle($bg,$grid)
  $step=[Math]::Sign($script:offset)
  foreach($n in 0,$step){
   $page=$script:profile+$n
   if($page -notin 0..2){continue}
   $dest=$grid
   $dest.X+=[int](672*$n-$script:offset)
   $g.DrawImage($photos[$layouts[$page]],$dest,$grid,[Drawing.GraphicsUnit]::Pixel)
  }
  $g.Restore($state)
 }
 $g.FillRectangle($bg,346,526,664,60)
 $bg.Dispose()
 Draw-Pill $g $track 348 660
 $progress=[Math]::Clamp([double]($script:profile+$script:offset/672),0.0,2.0)
 Draw-Pill $g $active (348+220*$progress) 220
 foreach($i in 0..2){
  $g.DrawString($names[$i],$label,[Drawing.Brushes]::White,[Drawing.PointF]::new((458+220*$i),555),$format)
 }
 if($script:hit){
  $brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(120,150,134,255))
  $e.Graphics.FillRectangle($brush,$script:hit)
  $brush.Dispose()
 }
})
$form.Add_MouseDown({param($sender,$e)
 if($e.Button -ne 'Left'){return}
 $motion.Stop()
 $timer.Stop()
 $script:hit=$null
 $script:offset=0
 $script:origin=$e.Location
 $script:moved=$false
 $form.Invalidate()
})
function Invoke-PreviewTap($e){
 if($e.X -ge 16 -and $e.X -lt 336 -and $e.Y -ge 500 -and $e.Y -lt 584){
  Show-Layout ([math]::Floor(($e.X-16)/82))
 }elseif($e.X -ge 348 -and $e.X -lt 1008 -and $e.Y -ge 148 -and $e.Y -lt 516){
  $dx=672/@(4,4,5,6)[$script:v];$dy=380/@(3,4,4,4)[$script:v]
  $rx=($e.X-348)%$dx;$ry=($e.Y-148)%$dy
  if($rx -lt ($dx-12) -and $ry -lt ($dy-12)){
   $script:hit=[Drawing.RectangleF]::new(($e.X-$rx+3),($e.Y-$ry+3),($dx-18),($dy-18))
   $timer.Stop();$timer.Start();$form.Invalidate()
  }
 }elseif($e.X -gt 944 -and $e.Y -lt 80){$form.Close()}
}
function Reset-Swipe {
 $script:origin=$null
 $script:offset=0
 $form.Invalidate()
}
$form.Add_MouseCaptureChanged({if($null -ne $script:origin -and !$form.Capture){Reset-Swipe}})
$form.Add_MouseMove({param($sender,$e)
 if($null -eq $script:origin){return}
 $distance=$script:origin.X-$e.X
 $vertical=[Math]::Abs($script:origin.Y-$e.Y)
 if([Math]::Abs($distance) -gt 12 -or $vertical -gt 12){$script:moved=$true}
 if(!$script:moved){return}
 $script:offset=0
 if([Math]::Abs($distance) -gt 1.5*$vertical){
  $delta=[Math]::Sign($distance)
  if($script:profile+$delta -in 0..2){
   $script:offset=$delta*[Math]::Min(672,[Math]::Abs($distance))
  }else{$script:offset=$delta*[Math]::Min(32,[Math]::Abs($distance)/5.0)}
 }
 $form.Invalidate()
})
$form.Add_MouseUp({param($sender,$e)
 if($null -eq $script:origin -or $e.Button -ne 'Left'){return}
 $distance=$script:origin.X-$e.X
 $vertical=[Math]::Abs($script:origin.Y-$e.Y)
 $start=$script:origin
 $script:origin=$null
 $next=$script:profile+[Math]::Sign($distance)
 if([Math]::Abs($distance) -ge 48 -and [Math]::Abs($distance) -gt 1.5*$vertical -and $next -in 0..2){
  $script:offset-=672*($next-$script:profile)
  $script:profile=$next
  Show-Layout $layouts[$next]
 }elseif(!$script:moved -and [Math]::Abs($distance) -le 12 -and $vertical -le 12){
  Invoke-PreviewTap $start
  return
 }
 if($script:offset -ne 0){
  $script:startOffset=$script:offset
  $clock.Restart()
  $motion.Start()
 }
})
$form.Add_KeyDown({param($sender,$e)
 switch($e.KeyCode.ToString()){'Escape'{$form.Close()}'Left'{Show-Layout ($script:v-1)}'Right'{Show-Layout ($script:v+1)}}
})
[Application]::Run($form)
$timer.Dispose()
$motion.Dispose()
foreach($item in $track,$active,$label,$format){$item.Dispose()}
foreach($photo in $photos){$photo.Dispose()}
