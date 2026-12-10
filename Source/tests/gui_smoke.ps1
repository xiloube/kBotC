$ErrorActionPreference = 'Stop'

Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
public static class W {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="SendMessageW")] public static extern IntPtr SendMessageText(IntPtr h, uint msg, IntPtr wp, StringBuilder lp);

    public struct RECT { public int Left, Top, Right, Bottom; }

    public static List<IntPtr> Children(IntPtr parent) {
        List<IntPtr> list = new List<IntPtr>();
        EnumChildWindows(parent, delegate(IntPtr h, IntPtr l) { list.Add(h); return true; }, IntPtr.Zero);
        return list;
    }
    public static List<IntPtr> TopWindows() {
        List<IntPtr> list = new List<IntPtr>();
        EnumWindows(delegate(IntPtr h, IntPtr l) { list.Add(h); return true; }, IntPtr.Zero);
        return list;
    }
    public static string Text(IntPtr h) { StringBuilder sb = new StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString(); }
    public static string Class(IntPtr h) { StringBuilder sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
    public static string EditText(IntPtr h) { StringBuilder sb = new StringBuilder(512); SendMessageText(h, 0x000D, (IntPtr)512, sb); return sb.ToString(); }
    public static int Count(IntPtr h) { return SendMessage(h, 0x018B, IntPtr.Zero, IntPtr.Zero).ToInt32(); }
    public static string ItemText(IntPtr h, int index) { StringBuilder sb = new StringBuilder(512); SendMessageText(h, 0x0189, (IntPtr)index, sb); return sb.ToString(); }
    public static void PostClick(IntPtr h) { PostMessage(h, 0x00F5, IntPtr.Zero, IntPtr.Zero); }
    public static void Click(IntPtr h) { SendMessage(h, 0x00F5, IntPtr.Zero, IntPtr.Zero); }
    public static int Width(IntPtr h) { RECT r; GetWindowRect(h, out r); return r.Right - r.Left; }
}
"@

$fail = 0
function Check($cond, $what) {
    if ($cond) { Write-Host "PASS $what" } else { Write-Host "FAIL $what"; $script:fail++ }
}

$exe = Join-Path $PSScriptRoot '..\..\kBot.exe'
Get-Process kBot -ErrorAction SilentlyContinue | Stop-Process -Force
$p = Start-Process $exe -ArgumentList '--no-splash' -PassThru
$hwnd = [IntPtr]::Zero
for ($i = 0; $i -lt 50; $i++) {
    Start-Sleep -Milliseconds 200
    $p.Refresh()
    if ($p.MainWindowHandle -ne [IntPtr]::Zero) { $hwnd = $p.MainWindowHandle; break }
}
Check ($hwnd -ne [IntPtr]::Zero) 'main window created'
if ($hwnd -eq [IntPtr]::Zero) { exit 1 }

$children = [W]::Children($hwnd)
$classes = @{}
foreach ($c in $children) { $classes[[W]::Class($c)] = $true }
$classList = @($classes.Keys)
Check ((@($classList | Where-Object { $_ -like '*.BUTTON.*' }).Count -gt 0) -and
       (@($classList | Where-Object { $_ -like '*.EDIT.*' }).Count -gt 0) -and
       (@($classList | Where-Object { $_ -like '*.LISTBOX.*' }).Count -gt 0)) 'main controls present'

$buttons = @($children | Where-Object { [W]::Class($_) -like '*.BUTTON.*' })
$waitBtn = @($buttons | Where-Object { [W]::Text($_) -eq '+ Wait' })[0]
Check ($null -ne $waitBtn) '+ Wait button found'
$lists = @($children | Where-Object { [W]::Class($_) -like '*.LISTBOX.*' })
$stepList = @($lists | Sort-Object { [W]::Width($_) } -Descending)[0]

[W]::Click($waitBtn)
Start-Sleep -Milliseconds 400
Check ([W]::Count($stepList) -eq 1) ('+ Wait added a step (count=' + [W]::Count($stepList) + ')')

$edits = @($children | Where-Object { [W]::Class($_) -like '*.EDIT.*' })
$editTexts = @($edits | ForEach-Object { [W]::EditText($_) })
Check ($editTexts -contains '500') 'editor loaded the new step (delay 500)'

$clearBtn = @($buttons | Where-Object { [W]::Text($_) -eq 'Clear' })[0]

# --- Clear now asks for confirmation ---
[W]::PostClick($clearBtn)
Start-Sleep -Milliseconds 500
$confirm = @([W]::TopWindows() | Where-Object { [W]::Text($_) -eq 'Clear kBot Steps' })[0]
Check ($null -ne $confirm) 'Clear asks for confirmation'
$noBtn = @([W]::Children($confirm) | Where-Object { [W]::Class($_) -like '*.BUTTON.*' -and [W]::Text($_) -eq 'No' })[0]
[W]::Click($noBtn)
Start-Sleep -Milliseconds 300
Check ([W]::Count($stepList) -eq 1) 'No keeps the steps'

[W]::PostClick($clearBtn)
Start-Sleep -Milliseconds 500
$confirm = @([W]::TopWindows() | Where-Object { [W]::Text($_) -eq 'Clear kBot Steps' })[0]
$yesBtn = @([W]::Children($confirm) | Where-Object { [W]::Class($_) -like '*.BUTTON.*' -and [W]::Text($_) -eq 'Yes' })[0]
[W]::Click($yesBtn)
Start-Sleep -Milliseconds 300
Check ([W]::Count($stepList) -eq 0) 'Clear removed the steps'

# --- Ctrl+Z restores them ---
[W]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)
[W]::PostMessage($hwnd, 0x0100, [IntPtr]0x5A, [IntPtr]::Zero) | Out-Null
[W]::PostMessage($hwnd, 0x0101, [IntPtr]0x5A, [IntPtr]::Zero) | Out-Null
[W]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 300
Check ([W]::Count($stepList) -eq 1) 'Ctrl+Z restores the cleared step'

# clean up again for the playback section
[W]::PostClick($clearBtn)
Start-Sleep -Milliseconds 500
$confirm = @([W]::TopWindows() | Where-Object { [W]::Text($_) -eq 'Clear kBot Steps' })[0]
$yesBtn = @([W]::Children($confirm) | Where-Object { [W]::Class($_) -like '*.BUTTON.*' -and [W]::Text($_) -eq 'Yes' })[0]
[W]::Click($yesBtn)
Start-Sleep -Milliseconds 300

# --- add two wait steps and play them ---
[W]::Click($waitBtn)
Start-Sleep -Milliseconds 150
[W]::Click($waitBtn)
Start-Sleep -Milliseconds 300
Check ([W]::Count($stepList) -eq 2) ('two wait steps added (count=' + [W]::Count($stepList) + ')')

$playBtn = @($buttons | Where-Object { [W]::Text($_) -eq 'Play (F10)' })[0]
Check ($null -ne $playBtn) 'Play button found'
[W]::PostMessage($hwnd, 0x0312, [IntPtr]4, [IntPtr]::Zero) | Out-Null
Start-Sleep -Seconds 4
Check ([W]::Text($playBtn) -eq 'Play (F10)') ('playback finished (button=' + [W]::Text($playBtn) + ')')

$loopEntries = @()
foreach ($l in $lists) {
    for ($i = 0; $i -lt [W]::Count($l); $i++) {
        $t = [W]::ItemText($l, $i)
        if ($t -like 'Loop 1:*') { $loopEntries += $t }
    }
}
Check ($loopEntries.Count -ge 1) ('loop time logged (' + ($loopEntries -join ', ') + ')')

$recordBtn = @($buttons | Where-Object { [W]::Text($_) -eq 'Record (F9)' })[0]
Check ($null -ne $recordBtn) 'Record button found'
[W]::PostMessage($hwnd, 0x0312, [IntPtr]3, [IntPtr]::Zero) | Out-Null
Start-Sleep -Milliseconds 500
Check ([W]::Text($recordBtn) -eq 'Stop (F9)') ('F9 starts recording (button=' + [W]::Text($recordBtn) + ')')
[W]::PostMessage($hwnd, 0x0312, [IntPtr]3, [IntPtr]::Zero) | Out-Null
Start-Sleep -Milliseconds 500
Check ([W]::Text($recordBtn) -eq 'Record (F9)') ('F9 stops recording (button=' + [W]::Text($recordBtn) + ')')

[W]::PostMessage($hwnd, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
$exited = $p.WaitForExit(5000)
Check $exited 'app exits cleanly'

Write-Host ''
if ($fail -eq 0) { Write-Host 'ALL GUI CHECKS PASSED'; exit 0 } else { Write-Host "$fail GUI CHECK(S) FAILED"; exit 1 }
