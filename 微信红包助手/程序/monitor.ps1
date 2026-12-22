# Desktop adaptation of Frostfox12/wx-grab d22f7a4, MIT. See LICENSE.
param([Parameter(Mandatory=$true)][int]$OwnerId,[switch]$ObserveOnly)
$ErrorActionPreference = 'Stop'
$owner = Get-Process -Id $OwnerId
if ($owner.ProcessName -ne '微信红包助手') { exit 8 }
function Emit([string]$eventName) { [Console]::WriteLine($eventName) }
function CheckOwner { if ($owner.HasExited) { exit 0 } }
Emit 'BOOT'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class W32G {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flag);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point pt);
  [StructLayout(LayoutKind.Sequential)] public struct Input {
    public uint type;
    public Mouse mi;
  }
  [StructLayout(LayoutKind.Sequential)] public struct Mouse {
    public int x,y;
    public uint data,flags,time;
    public UIntPtr extra;
  }
  [DllImport("user32.dll")] static extern uint SendInput(uint n, Input[] i, int length);
  public static bool Matches(IntPtr h, System.Drawing.Point p, uint pid) {
    uint owner;
    var hit=WindowFromPoint(p);
    GetWindowThreadProcessId(hit, out owner);
    return owner==pid && GetAncestor(hit,2)==GetAncestor(h,2) && GetForegroundWindow()==GetAncestor(h,2);
  }
  public static bool Press(IntPtr h,int x,int y,uint pid){
    var p=new System.Drawing.Point(x,y);
    if(!Matches(h,p,pid) || !SetCursorPos(x,y)) return false;
    System.Drawing.Point now;
    if(!GetCursorPos(out now) || now!=p || !Matches(h,p,pid)) return false;
    Input[] clicks=new Input[2]; clicks[0].mi.flags=2; clicks[1].mi.flags=4;
    return SendInput(2,clicks,Marshal.SizeOf(typeof(Input)))==2;
  }
}
"@

# Events are emitted as fixed codes, never names, text or coordinates.
function Log([string]$m) {
  if ($m.StartsWith('DETECT ')) { Emit 'DETECT' }
  elseif ($m.StartsWith('SWITCH ')) { Emit 'SWITCH' }
  elseif ($m.StartsWith('no dialog after') -or $m.StartsWith('ClickOpenRetry failed')) { Emit 'MISS' }
  elseif ($m.StartsWith('WaitCloseDetail:')) { Emit 'TIMEOUT' }
  elseif ($m.StartsWith('DEAD ')) { Emit 'SKIP' }
}
function BlockClick {
  if (((Get-Date)-$script:blocked).TotalSeconds -ge 3) { Emit 'BLOCKED'; $script:blocked=Get-Date }
  Start-Sleep -Milliseconds 200
  throw 'blocked'
}
function EnsureFg([IntPtr]$h) {
  CheckOwner
  if ($ObserveOnly -or -not [W32G]::IsWindowVisible($h) -or [W32G]::IsIconic($h)) { BlockClick }
  $script:activeWindow=$h
  if ([W32G]::GetForegroundWindow() -ne $h) {
    [void][W32G]::SetForegroundWindow($h)
    Start-Sleep -Milliseconds 35
  }
}
function Click([int]$x,[int]$y) {
  CheckOwner
  if ($ObserveOnly -or -not [W32G]::Press($script:activeWindow,$x,$y,$script:wxId)) { BlockClick }
}
$gBmp = New-Object System.Drawing.Bitmap 1,1
$gGr = [System.Drawing.Graphics]::FromImage($gBmp)

function IsWarmCard($c) {
  return ($c.R -ge 145 -and $c.R -gt ($c.G + 24) -and $c.G -ge ($c.B - 8) -and $c.R -gt ($c.B + 48))
}
function CardAt([int]$x, [int]$y) {
  try {
    foreach ($offset in @(0,-18,18,-36,36)) {
      $gGr.CopyFromScreen($x + $offset, $y, 0, 0, (New-Object System.Drawing.Size 1,1))
      if (IsWarmCard ($gBmp.GetPixel(0, 0))) { return $true }
    }
    return $false
  } catch { return $false }
}

$AE = [System.Windows.Automation.AutomationElement]
$TS = [System.Windows.Automation.TreeScope]
$TC = [System.Windows.Automation.Condition]::TrueCondition
$NPE = $AE::NameProperty
$CPE = $AE::ClassNameProperty

function PC([string]$cls) { return (New-Object System.Windows.Automation.PropertyCondition($CPE, $cls)) }
function PN([string]$name) { return (New-Object System.Windows.Automation.PropertyCondition($NPE, $name)) }
$condXV   = PC 'mmui::XTableView'
$condRL   = PC 'mmui::RecyclerListView'
$condMask = PC 'mmui::RedEnvelopeMaskView'
$condCov  = PC 'mmui::PayRedEnvelopeCoverView'
$condDlg  = New-Object System.Windows.Automation.OrCondition($condMask, $condCov)
$condXBtn = PC 'mmui::XButton'
$condDet  = PC 'mmui::PayRedEnvelopeDetailView'
$condOpenBtn = New-Object System.Windows.Automation.AndCondition($condXBtn, (New-Object System.Windows.Automation.OrCondition((PN '拆开'), (PN '开'), (PN '開'), (PN '开红包'), (PN '拆开红包'), (PN '拆'))))
$condCloseBtn = New-Object System.Windows.Automation.AndCondition($condXBtn, (PN '关闭'))
$condOpenOrDlg = New-Object System.Windows.Automation.OrCondition($condOpenBtn, $condDlg)
$condSubWin = PC 'MMUIRenderSubWindowHW'
$condDetailWin = PC 'mmui::PayRedEnvelopDetailWindow'

# safe close: never a title-bar button (window close sits at y=0)
function SafeCloseRect($btn) {
  try {
    $r = $btn.Current.BoundingRectangle
    if ([int]$r.Top -le 100) { return $null }
    if ([int]$r.Width -le 0 -or [int]$r.Height -le 0 -or [int]$r.Width -gt 160) { return $null }
    return $r
  } catch { return $null }
}

function ClickCloseSafe($btn, [string]$tag) {
  $r = SafeCloseRect $btn
  if ($null -eq $r) { return $false }
  $cx = [int]($r.X + $r.Width / 2); $cy = [int]($r.Y + $r.Height / 2)
  Log "$tag at $cx,$cy"
  EnsureFg $script:hwnd
  Click $cx $cy
  return $true
}

function ClickOpenBtn($main, $ob) {
  if ($null -eq $ob) { return $false }
  try {
    $now = Get-Date
    if ($script:openClickedAt -and (($now - $script:openClickedAt).TotalMilliseconds -lt 1500)) { return $false }
    $r = $ob.Current.BoundingRectangle
    if ([int]$r.Width -le 0 -or [int]$r.Height -le 0) { return $false }
    $cx = [int]($r.X + $r.Width / 2); $cy = [int]($r.Y + $r.Height / 2)
    EnsureFg $script:hwnd
    Click $cx $cy
    $script:openClickedAt = $now
    $script:dlgSince = $null
    $script:pendingDeadKey = $null
    Emit 'OPEN'
    return $true
  } catch { return $false }
}

# poll directly for the open button (single FindFirst per iteration, no mask check in the hot loop)
function GetOpenBtn($main) {
  try {
    $mask = $main.FindFirst($TS::Descendants, $condDlg)
    if ($null -eq $mask -or $mask.Current.IsOffscreen) { return $null }
    $ob = $mask.FindFirst($TS::Descendants, $condOpenBtn)
    if ($null -eq $ob) { $ob = $main.FindFirst($TS::Descendants, $condOpenBtn) }
    if ($null -ne $ob -and -not $mask.Current.BoundingRectangle.Contains($ob.Current.BoundingRectangle)) { return $null }
    if ($null -ne $ob) {
      $r = $ob.Current.BoundingRectangle
      if ($r.Width -gt 0 -and $r.Height -gt 0) { return $ob }
    }
  } catch {}
  return $null
}

function WaitOpenBtn($main, [int]$timeoutMs) {
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
    $ob = GetOpenBtn $main
    if ($null -ne $ob) { return $ob }
  }
  return $null
}

function ClickOpenRetry($main, [int]$timeoutMs) {
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  $sawBtn = 0
  while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
    $ob = GetOpenBtn $main
    if ($null -ne $ob) {
      $sawBtn++
      if ($sawBtn -eq 1) { Log ("open-btn visible after " + $sw.ElapsedMilliseconds + "ms") }
      if (ClickOpenBtn $main $ob) { return $true }
    }
    Start-Sleep -Milliseconds 15
  }
  if ($sawBtn -gt 0) { Log "ClickOpenRetry failed: sawBtn=$sawBtn elapsed=$($sw.ElapsedMilliseconds)ms" }
  return $false
}

# wait for either the '拆开' button or the envelope dialog to show up
function WaitClaimUi($main, [int]$timeoutMs) {
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
    try {
      $el = $main.FindFirst($TS::Descendants, $condOpenOrDlg)
      if ($null -ne $el) {
        $ec = $el.Current
        $rr = $ec.BoundingRectangle
        if ($ec.ClassName -eq 'mmui::XButton') {
          if ($rr.Width -gt 0 -and $rr.Height -gt 0) { return 'open' }
        } elseif ($rr.Width -gt 0 -and $rr.Height -gt 0 -and -not $ec.IsOffscreen) {
          $script:dlgInfo = "$($ec.ClassName) rect=$([int]$rr.X),$([int]$rr.Y),$([int]$rr.Width)x$([int]$rr.Height)"
          return 'dlg'
        }
      }
    } catch {}
  }
  return 'none'
}

function HandleDialogFast($main) {
  $el = $main.FindFirst($TS::Descendants, $condDlg)
  if ($null -ne $el) {
    try { $er = $el.Current.BoundingRectangle; if ($er.Width -le 0 -or $er.Height -le 0 -or $el.Current.IsOffscreen) { $el = $null } } catch { $el = $null }
  }
  if ($null -eq $el) { $script:dlgSince = $null; return $false }
  $now = Get-Date
  $ob = GetOpenBtn $main
  if ($null -ne $ob) {
    if (ClickOpenBtn $main $ob) { return $true }
    return $true
  }
  if ($null -eq $script:dlgSince) { $script:dlgSince = $now }
  $waited = ($now - $script:dlgSince).TotalMilliseconds
  $sinceOpen = if ($script:openClickedAt) { ($now - $script:openClickedAt).TotalMilliseconds } else { 99999 }
  $readyClose = ($waited -ge 700) -or ($sinceOpen -ge 350 -and $sinceOpen -lt 8000)
  if (-not $readyClose) { return $true }
  # close button: main window scope is fine now because SafeCloseRect rejects the title-bar X (top <= 100)
  $cb = $el.FindFirst($TS::Descendants, $condCloseBtn)
  if ($null -eq $cb) {
    $btns = $el.FindAll($TS::Descendants, $condXBtn)
    foreach ($b in $btns) {
      try { $c = $b.Current; if ($c.Name -eq '关闭' -and [int]$c.BoundingRectangle.Top -gt 100) { $cb = $b; break } } catch {}
    }
  }
  if ($null -eq $cb) { return $true }
  if (ClickCloseSafe $cb "CLICK close") {
    if ($script:pendingDeadKey -and -not $script:openClickedAt) {
      $script:dead[$script:pendingDeadKey] = $true
      Log "DEAD [$($script:pendingDeadKey)]"
    }
    $script:pendingDeadKey = $null
    Start-Sleep -Milliseconds 40
    $script:dlgSince = $null
    $script:openClickedAt = $null
  }
  return $true
}

function CloseDetailIfOpen($main) {
  $wins = $null
  try { $wins = $AE::RootElement.FindAll($TS::Children, $condDetailWin) } catch { $wins = $null }
  if ($null -eq $wins -or $wins.Count -eq 0) { $script:detailSeen=$false; return $false }
  foreach ($w in $wins) {
    try {
      if ($w.Current.ProcessId -ne $script:wxId) { continue }
      if (-not $script:detailSeen) { Emit 'DETAIL'; $script:detailSeen=$true }
      $scope = $w
      $cb = $scope.FindFirst($TS::Descendants, $condCloseBtn)
      if ($null -eq $cb) {
        $btns = $scope.FindAll($TS::Descendants, $condXBtn)
        foreach ($b in $btns) {
          try { $c = $b.Current; if ($c.Name -eq '关闭' -and [int]$c.BoundingRectangle.Top -gt 100) { $cb = $b; break } } catch {}
        }
      }
      $r = SafeCloseRect $cb
      if ($null -eq $r) { continue }
      $cx = [int]($r.X + $r.Width / 2); $cy = [int]($r.Y + $r.Height / 2)
      $dh = [IntPtr]$w.Current.NativeWindowHandle
      Log "CLOSE detail at $cx,$cy"
      EnsureFg $dh
      Click $cx $cy
      Start-Sleep -Milliseconds 50
      $script:openClickedAt = $null
      $script:pendingDeadKey = $null
      return $true
    } catch { Log ("CLOSE detail err " + $_.Exception.Message) }
  }
  return $false
}

function WaitCloseDetail($main, [int]$timeoutMs) {
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  $saw = $false
  while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
    $dw = $null
    try { $dw = $AE::RootElement.FindAll($TS::Children, $condDetailWin) } catch { $dw = $null }
    if ($null -ne $dw -and $dw.Count -gt 0) {
      $saw = $true
      if (CloseDetailIfOpen $main) {
        Log ("DETAIL closed after " + $sw.ElapsedMilliseconds + "ms")
        return $true
      }
    }
    Start-Sleep -Milliseconds 25
  }
  Log ("WaitCloseDetail: sawDetail=$saw elapsed=" + $sw.ElapsedMilliseconds + "ms")
  return $false
}

function GetCachedList($main, $cond, [string]$key) {
  $el = $script:cache[$key]
  if ($null -ne $el) { return $el }
  $el = $main.FindFirst($TS::Descendants, $cond)
  $script:cache[$key] = $el
  return $el
}

function GrabBubbles($main, [string]$curName) {
  $script:listOK=$false
  $rl = $null
  try { $rl = GetCachedList $main $condRL 'rl' } catch { $script:cache['rl'] = $null }
  if ($null -eq $rl) { return $false }
  $kids = $null
  try { $kids = $rl.FindAll($TS::Children, $TC) } catch { $script:cache['rl'] = $null; return $false }
  $script:listOK=$true
  foreach ($k in $kids) {
    try {
      $kc = $k.Current
      if ($kc.ClassName -ne 'mmui::ChatBubbleItemView') { continue }
      $name = $kc.Name -replace '\r?\n', ' '
      if ($name -notmatch '微信红包') { continue }
      if ($name -match '已领取|已被领完|已过期|已撤回|已存入') { continue }
      $r = $kc.BoundingRectangle
      if ($kc.IsOffscreen -or $r.Width -le 0 -or $r.Height -le 0) { continue }
      $deadKey = "$curName|$name|$([int]$r.X),$([int]$r.Y),$([int]$r.Height)"
      if ($script:dead.ContainsKey($deadKey)) { continue }
      $key = "$curName|$([int]$r.X),$([int]$r.Y),$([int]$r.Height),$name"
      if ($script:lastTried.ContainsKey($key) -and ((Get-Date) - $script:lastTried[$key]).TotalSeconds -lt 3) { continue }
      if ($ObserveOnly) {
        if (-not $script:observed.ContainsKey($key)) { Emit 'DETECT'; $script:observed[$key]=$true }
        continue
      }
      $cy = [int]($r.Y + $r.Height / 2)
      $lx = [int]($r.X + [math]::Min(285*$script:ratio, $r.Width*0.45))
      $rx = [int]($r.X + $r.Width - [math]::Min(260*$script:ratio, $r.Width*0.45))
      $script:lastTried[$key] = Get-Date
      EnsureFg $script:hwnd
      $leftCard = CardAt $lx $cy
      $rightCard = CardAt $rx $cy
      if (-not $leftCard -and -not $rightCard) {
        $script:lastTried[$key] = (Get-Date).AddSeconds(12)
        Emit 'NOCARD'
        continue
      }
      $firstX = $lx; $secondX = $rx
      if (-not $leftCard -and $rightCard) { $firstX = $rx; $secondX = $lx }
      $script:pendingDeadKey = $deadKey
      Log "DETECT [$name] in [$curName] rect=$([int]$r.X),$([int]$r.Y),$([int]$r.Width)x$([int]$r.Height) card L=$leftCard R=$rightCard click $firstX,$cy"
      EnsureFg $script:hwnd
      Click $firstX $cy
      $st = WaitClaimUi $main 800
      if ($st -eq 'dlg') { Log "click $firstX,$cy -> ui=$st [$($script:dlgInfo)]" } else { Log "click $firstX,$cy -> ui=$st" }
      if ($st -eq 'open') {
        if (ClickOpenRetry $main 1500) { [void](WaitCloseDetail $main 5000) }
        return $true
      }
      if ($st -eq 'dlg') {
        if (ClickOpenRetry $main 4500) { [void](WaitCloseDetail $main 5000) }
        else {
          $script:dlgSince = (Get-Date).AddMilliseconds(-800)
          [void](HandleDialogFast $main)
        }
        return $true
      }
      if (-not ($leftCard -and $rightCard) -or -not (CardAt $secondX $cy)) {
        Emit 'MISS'
        $script:pendingDeadKey=$null
        $script:lastTried[$key]=(Get-Date).AddSeconds(12)
        return $true
      }
      Log "no dialog, try other side $secondX,$cy"
      EnsureFg $script:hwnd
      Click $secondX $cy
      $st = WaitClaimUi $main 800
      if ($st -eq 'dlg') { Log "click $secondX,$cy -> ui=$st [$($script:dlgInfo)]" } else { Log "click $secondX,$cy -> ui=$st" }
      if ($st -eq 'open') {
        if (ClickOpenRetry $main 1500) { [void](WaitCloseDetail $main 5000) }
        return $true
      }
      if ($st -eq 'dlg') {
        if (ClickOpenRetry $main 2500) { [void](WaitCloseDetail $main 5000) }
        else {
          $script:dlgSince = (Get-Date).AddMilliseconds(-800)
          [void](HandleDialogFast $main)
        }
        return $true
      }
      $script:pendingDeadKey = $null
      $script:lastTried[$key] = (Get-Date).AddSeconds(15)
      Log "no dialog after both clicks, cooldown"
      return $true
    } catch {}
  }
  return $false
}

$script:blocked = [DateTime]::MinValue
$script:observed = @{}
$script:detailSeen=$false
$script:wxId=0
$script:ratio=1.0
$state = ''
$lastBeat = [DateTime]::MinValue
$lastRefresh = [DateTime]::MinValue
$lastClean = Get-Date
function State([string]$s) {
  if ($script:state -ne $s -or ((Get-Date) - $script:lastBeat).TotalSeconds -gt 1.5) {
    $script:state=$s
    $script:lastBeat=Get-Date
    Emit $s
  }
}
$script:lastTried = @{}
$script:dead = @{}
$script:pendingDeadKey = $null
$script:dlgSince = $null
$script:openClickedAt = $null
$script:hwnd = [IntPtr]::Zero
$script:cache = @{}
$seenSig = @{}
$script:n = 0
$script:curChat = ""
$hwnd = [IntPtr]::Zero
$main = $null
Emit 'READY'
while ($true) {
  CheckOwner
  try {
    if (((Get-Date)-$lastClean).TotalMinutes -gt 30) {
      $script:observed=@{}; $script:lastTried=@{}; $script:dead=@{}; $seenSig=@{}; $lastClean=Get-Date
    }
    if ($null -eq $main -or ((Get-Date)-$lastRefresh).TotalSeconds -gt 2) {
      $lastRefresh=Get-Date
      $pids = @(Get-Process -Name Weixin -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
      if ($pids.Count -eq 0) { State 'NOWX'; $main=$null; Start-Sleep -Milliseconds 800; continue }
      $wins = $AE::RootElement.FindAll($TS::Children, (PC 'mmui::MainWindow'))
      $targets=@(foreach ($w in $wins) { if ($pids -contains $w.Current.ProcessId) { $w } })
      if ($targets.Count -ne 1) {
        if ($targets.Count -gt 1) { State 'MULTI' } else { State 'NOMAIN' }
        $main=$null; Start-Sleep -Milliseconds 750; continue
      }
      $main=$targets[0]
      $newH=[IntPtr]$main.Current.NativeWindowHandle
      $script:wxId=$main.Current.ProcessId
      if ($newH -ne $hwnd) { $hwnd=$newH; $script:cache=@{}; $seenSig=@{} }
      $script:hwnd=$hwnd
      try { $script:ratio=[math]::Max(96,[W32G]::GetDpiForWindow($hwnd))/144.0 } catch {}
    }
    if ($hwnd -eq [IntPtr]::Zero -or [W32G]::IsIconic($hwnd) -or -not [W32G]::IsWindowVisible($hwnd)) {
      State 'HIDDEN'; Start-Sleep -Milliseconds 500; continue
    }
    if ($ObserveOnly) {
      [void](GrabBubbles $main '')
      if ($script:listOK) { State 'WATCH' } else { State 'NOLIST' }
      Start-Sleep -Milliseconds 300
      continue
    }
    Start-Sleep -Milliseconds 45
    if ($script:listOK -or $null -ne $script:cache['xv']) { State 'ACTIVE' } else { State 'NOLIST' }
    if (($null -ne $script:openClickedAt) -or ($script:n % 5 -eq 0)) { if (CloseDetailIfOpen $main) { $script:n++; continue } }
    if ($null -ne $script:openClickedAt) {
      if (((Get-Date) - $script:openClickedAt).TotalMilliseconds -gt 5000) { $script:openClickedAt = $null }
    }

    if (HandleDialogFast $main) { $script:n++; continue }

    if (($script:n % 2) -eq 0) {
      $tv = $null
      try { $tv = GetCachedList $main $condXV 'xv' } catch { $script:cache['xv'] = $null }
      if ($null -ne $tv) {
        try { $cells = $tv.FindAll($TS::Children, $TC) } catch { $script:cache['xv'] = $null; $cells = $null }
        if ($null -ne $cells) {
          $switchTo = $null
          $curName = $script:curChat
          foreach ($cell in $cells) {
            try {
              if ($cell.Current.IsOffscreen) { continue }
              $cn = $cell.Current.Name
              $chat = ($cn -split '\r?\n')[0].Trim()
              $sel = $false
              try { $pat = $cell.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern); $sel = $pat.Current.IsSelected } catch {}
              if ($sel) { $curName = $chat; if ($script:curChat -ne $chat) { Log "CURCHAT [$chat]" }; $script:curChat = $chat; $seenSig[$chat] = $cn }
              if ($cn -notmatch '微信红包|恭喜发财|大吉大利') { continue }
              if ($cn -match '领取了你的红包|领取了自己发的红包|已领完|已过期|退款') { continue }
              if ($sel) { continue }
              if ($seenSig.ContainsKey($chat) -and $seenSig[$chat] -eq $cn) { continue }
              $switchTo = @{ El = $cell; Name = $cn; Chat = $chat }
              break
            } catch {}
          }
          if ($null -ne $switchTo) {
            $r = $switchTo.El.Current.BoundingRectangle
            $cx = [int]($r.X + $r.Width / 2); $cy = [int]($r.Y + $r.Height / 2)
            Log "SWITCH [$($switchTo.Chat)] at $cx,$cy"
            EnsureFg $hwnd
            Click $cx $cy
            Start-Sleep -Milliseconds 250
            $seenSig[$switchTo.Chat] = $switchTo.Name
            $script:curChat = $switchTo.Chat
            $script:cache['rl'] = $null
            $sw2 = [System.Diagnostics.Stopwatch]::StartNew()
            while ($sw2.ElapsedMilliseconds -lt 700) {
              if (HandleDialogFast $main) { break }
              if (GrabBubbles $main $switchTo.Chat) { break }
            }
            $script:n++
            continue
          }
        }
      }
    }

    [void](GrabBubbles $main $script:curChat)
    $script:n++
  } catch {
    if ($_.Exception.Message -ne 'blocked') { State 'UIERR' }
    $script:cache = @{}
    $main=$null
    Start-Sleep -Milliseconds 400
  }
}

