$ErrorActionPreference = 'Stop'

Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
public static class U {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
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
    public static string EditText(IntPtr h) { StringBuilder sb = new StringBuilder(512); SendMessageText(h, 0x000D, (IntPtr)512, sb); return sb.ToString(); }
    public static string Class(IntPtr h) { StringBuilder sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
    public static void Click(IntPtr h) { SendMessage(h, 0x00F5, IntPtr.Zero, IntPtr.Zero); }
    public static void PostClick(IntPtr h) { PostMessage(h, 0x00F5, IntPtr.Zero, IntPtr.Zero); }
}
"@

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[U]::SetProcessDPIAware() | Out-Null
# clear any latched Esc state from an interrupted previous run
[U]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)

function Shot([string]$file, [IntPtr]$hwnd) {
    $r = New-Object U+RECT
    [U]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
    $b = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size($w, $h)))
    $b.Save($file)
    $g.Dispose(); $b.Dispose()
    Write-Host "saved $file ($w x $h)"
}

Get-Process kBot -ErrorAction SilentlyContinue | Stop-Process -Force
$exe = Join-Path $PSScriptRoot '..\..\kBot.exe'
$p = Start-Process $exe -ArgumentList '--no-splash' -PassThru
$hwnd = [IntPtr]::Zero
for ($i = 0; $i -lt 50; $i++) {
    Start-Sleep -Milliseconds 200
    $p.Refresh()
    if ($p.MainWindowHandle -ne [IntPtr]::Zero) { $hwnd = $p.MainWindowHandle; break }
}
Start-Sleep -Milliseconds 500
Shot 'C:\Users\krist\AppData\Local\Temp\opencode\kb_main.png' $hwnd

# --- Guide window ---
$children = [U]::Children($hwnd)
$guideBtn = @($children | Where-Object { [U]::Class($_) -like '*.BUTTON.*' -and [U]::Text($_) -eq 'kBot Guide' })[0]
[U]::PostClick($guideBtn)
Start-Sleep -Milliseconds 700
$help = [U]::TopWindows() | Where-Object { [U]::Text($_) -eq 'kBot Guide' } | Select-Object -First 1
if ($help) {
    Shot 'C:\Users\krist\AppData\Local\Temp\opencode\kb_guide.png' $help
    [U]::PostMessage($help, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Start-Sleep -Milliseconds 300
    Write-Host "guide closed"
} else {
    Write-Host "GUIDE WINDOW NOT FOUND"
}

# --- Box overlay ---
$children = [U]::Children($hwnd)
$boxBtn = @($children | Where-Object { [U]::Class($_) -like '*.BUTTON.*' -and [U]::Text($_) -eq 'Set Box' })[0]
[U]::PostClick($boxBtn)
Start-Sleep -Milliseconds 700
$overlay = [U]::TopWindows() | Where-Object { [U]::Text($_) -eq 'Box select' } | Select-Object -First 1
if ($overlay) {
    Shot 'C:\Users\krist\AppData\Local\Temp\opencode\kb_box.png' $overlay
    [U]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 350
    [U]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 700
    $status = [U]::Children($hwnd) | Where-Object { [U]::Class($_) -like '*.STATIC.*' -and [U]::Text($_) -like '*Box selection cancelled*' }
    if ($status) { Write-Host "box overlay cancelled via Esc" } else { Write-Host "ESC DID NOT CANCEL (status not found)" }
} else {
    Write-Host "BOX OVERLAY NOT FOUND"
}

# --- Box overlay: drag capture writes the coordinates into the editor ---
[U]::PostClick($boxBtn)
Start-Sleep -Milliseconds 700
$overlay = [U]::TopWindows() | Where-Object { [U]::Text($_) -eq 'Box select' } | Select-Object -First 1
if ($overlay) {
    $lp1 = [IntPtr](100 -bor (100 -shl 16))
    $lp2 = [IntPtr](300 -bor (250 -shl 16))
    [U]::PostMessage($overlay, 0x0201, [IntPtr]1, $lp1) | Out-Null
    [U]::PostMessage($overlay, 0x0200, [IntPtr]1, $lp2) | Out-Null
    [U]::PostMessage($overlay, 0x0202, [IntPtr]0, $lp2) | Out-Null
    Start-Sleep -Milliseconds 700
    $edits = [U]::Children($hwnd) | Where-Object { [U]::Class($_) -like '*.EDIT.*' }
    $texts = @($edits | ForEach-Object { [U]::EditText($_) })
    if (($texts -contains '100') -and ($texts -contains '300') -and ($texts -contains '250')) {
        Write-Host "box drag captured into editor fields (100,100)-(300,250)"
    } else {
        Write-Host ("BOX DRAG FAILED: edits=" + ($texts -join ' | '))
    }
} else {
    Write-Host "BOX OVERLAY NOT FOUND (drag test)"
}

# --- real mouse input must be captured by the overlay (no click-through) ---
$origCursor = [System.Windows.Forms.Cursor]::Position
[U]::PostClick($boxBtn)
Start-Sleep -Milliseconds 700
$overlay = [U]::TopWindows() | Where-Object { [U]::Text($_) -eq 'Box select' } | Select-Object -First 1
if ($overlay) {
    [U]::SetCursorPos(140, 130) | Out-Null
    [U]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [U]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 250
    [U]::SetCursorPos(340, 210) | Out-Null
    [U]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [U]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 700
    $edits = [U]::Children($hwnd) | Where-Object { [U]::Class($_) -like '*.EDIT.*' }
    $texts = @($edits | ForEach-Object { [U]::EditText($_) })
    if (($texts -contains '140') -and ($texts -contains '340') -and ($texts -contains '210')) {
        Write-Host "real mouse clicks are captured by the box overlay"
    } else {
        Write-Host ("REAL MOUSE NOT CAPTURED: " + ($texts -join ' | '))
    }
} else {
    Write-Host "BOX OVERLAY NOT FOUND (real mouse test)"
}
[U]::SetCursorPos($origCursor.X, $origCursor.Y) | Out-Null

# --- AI Neural Engine model entry shows a not-implemented popup ---
$children = [U]::Children($hwnd)
$combos = @($children | Where-Object { [U]::Class($_) -like '*.COMBOBOX.*' })
$modelCombo = @($combos | Where-Object { [U]::SendMessage($_, 0x0146, [IntPtr]::Zero, [IntPtr]::Zero).ToInt32() -eq 6 })[0]
if ($modelCombo) {
    $cr = New-Object 'U+RECT'
    [U]::GetWindowRect($modelCombo, [ref]$cr) | Out-Null
    [U]::SendMessage($modelCombo, 0x014F, [IntPtr]1, [IntPtr]::Zero) | Out-Null   # open the dropdown
    Start-Sleep -Milliseconds 400
    $lbox = [U]::TopWindows() | Where-Object {
        if ([U]::Class($_) -ne 'ComboLBox') { return $false }
        $r = New-Object 'U+RECT'
        [U]::GetWindowRect($_, [ref]$r) | Out-Null
        return ($r.Left -eq $cr.Left -and $r.Top -eq $cr.Bottom)
    } | Select-Object -First 1
    if ($lbox) {
        $buf = [System.Runtime.InteropServices.Marshal]::AllocHGlobal(16)
        [U]::SendMessage($lbox, 0x0198, [IntPtr]5, $buf) | Out-Null                  # LB_GETITEMRECT item 5
        $ir = [System.Runtime.InteropServices.Marshal]::PtrToStructure($buf, [Type]'U+RECT')
        [System.Runtime.InteropServices.Marshal]::FreeHGlobal($buf)
        $x = [int](($ir.Left + $ir.Right) / 2)
        $y = [int](($ir.Top + $ir.Bottom) / 2)
        $lp = [IntPtr]($x -bor ($y -shl 16))
        [U]::PostMessage($lbox, 0x0201, [IntPtr]1, $lp) | Out-Null               # click the item
        [U]::PostMessage($lbox, 0x0202, [IntPtr]0, $lp) | Out-Null
        Start-Sleep -Milliseconds 900
        $aiDlg = [U]::TopWindows() | Where-Object { [U]::Text($_) -eq 'AI Neural Engine' } | Select-Object -First 1
        if ($aiDlg) {
            Shot 'C:\Users\krist\AppData\Local\Temp\opencode\kb_ai_popup.png' $aiDlg
            $dlgText = (@([U]::Children($aiDlg) | ForEach-Object { [U]::Text($_) }) -join ' ')
            $okBtn = @([U]::Children($aiDlg) | Where-Object { [U]::Class($_) -like '*.BUTTON.*' -and [U]::Text($_) -eq 'OK' })[0]
            if ($dlgText -like '*NPU*') { Write-Host "AI popup mentions the NPU requirement" } else { Write-Host "AI POPUP TEXT MISSING NPU: $dlgText" }
            [U]::PostClick($okBtn)
            Start-Sleep -Milliseconds 600
            $sel = [U]::SendMessage($modelCombo, 0x0147, [IntPtr]::Zero, [IntPtr]::Zero).ToInt32()
            $stillOpen = [U]::TopWindows() | Where-Object { [U]::Text($_) -eq 'AI Neural Engine' } | Select-Object -First 1
            if (-not $stillOpen -and $sel -eq 0) {
                Write-Host "AI Neural Engine popup shown, OK closes it, selection reverted to Combined"
            } else {
                Write-Host "AI POPUP CHECK FAILED: sel=$sel open=$([bool]$stillOpen)"
            }
        } else {
            Write-Host "AI NEURAL ENGINE POPUP NOT FOUND"
        }
    } else {
        Write-Host "COMBO DROPDOWN NOT FOUND"
    }
} else {
    Write-Host "MODEL COMBO NOT FOUND"
}

# --- Motion Lab opens, renders and closes ---
$children = [U]::Children($hwnd)
$labBtn = @($children | Where-Object { [U]::Class($_) -like '*.BUTTON.*' -and [U]::Text($_) -eq 'kBot Motion Lab' })[0]
[U]::PostClick($labBtn)
Start-Sleep -Milliseconds 1800
$lab = [U]::TopWindows() | Where-Object { [U]::Text($_) -eq 'kBot Motion Lab' } | Select-Object -First 1
if ($lab) {
    Shot 'C:\Users\krist\AppData\Local\Temp\opencode\kb_lab.png' $lab
    $mainIcon = [U]::SendMessage($hwnd, 0x007F, [IntPtr]1, [IntPtr]::Zero)
    $labIcon = [U]::SendMessage($lab, 0x007F, [IntPtr]1, [IntPtr]::Zero)
    if ($mainIcon -ne [IntPtr]::Zero -and $mainIcon -eq $labIcon) {
        Write-Host "motion lab uses the same kBot icon as the main window"
    } else {
        Write-Host "ICON MISMATCH main=$mainIcon lab=$labIcon"
    }
    [U]::PostMessage($lab, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Start-Sleep -Milliseconds 400
    Write-Host "motion lab opened and closed"
} else {
    Write-Host "MOTION LAB NOT FOUND"
}

[U]::PostMessage($hwnd, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
$p.WaitForExit(5000) | Out-Null
Write-Host "done"

