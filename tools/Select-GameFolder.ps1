param(
    [string]$CurrentGameFolder,
    [string]$ProjectDirectory,
    [switch]$ListOnly,
    [switch]$ForcePrompt
)

# Picks the Bannerlord game folder a build deploys into and saves it in GameFolder.user.props.
# Candidates are the testing instances Bannerlord Environment Manager (BEM) keeps under the GamesRoot it records in
# instances.json (each instance folder holds an instance.json naming its GameFolder), plus the folder saved last time.
# An instance whose game folder is referenced rather than owned (BEM's resting install) is never offered, since no
# development build belongs there. With one candidate the build uses it without asking; with several, a
# picker opens with the saved target preselected. A build given -p:GameFolder never runs this script.

$ErrorActionPreference = 'Stop'

function ConvertTo-GameRoot {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $null }
    $candidate = $Path.Trim().Trim('"')
    if ([System.IO.Path]::GetFileName($candidate.TrimEnd('\')) -ieq 'Modules') {
        $candidate = Split-Path -Parent $candidate
    }
    if (Test-Path -LiteralPath (Join-Path $candidate 'Modules') -PathType Container) {
        return (Resolve-Path -LiteralPath $candidate).Path.TrimEnd('\')
    }
    return $null
}

function Get-BemGamesRoot {
    if ($env:BANNERLORD_BEM_LIBRARY_DIR) { return $env:BANNERLORD_BEM_LIBRARY_DIR }
    if (-not $env:LOCALAPPDATA) { return $null }
    $file = Join-Path $env:LOCALAPPDATA 'Bannerlord Environment Manager\instances.json'
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { return $null }
    try { return (Get-Content -LiteralPath $file -Raw | ConvertFrom-Json).GamesRoot } catch { return $null }
}

$candidates = [System.Collections.Generic.List[object]]::new()
$excluded = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

$gamesRoot = Get-BemGamesRoot
if ($gamesRoot -and (Test-Path -LiteralPath $gamesRoot -PathType Container)) {
    foreach ($dir in Get-ChildItem -LiteralPath $gamesRoot -Directory -ErrorAction SilentlyContinue | Sort-Object Name) {
        if ($dir.Name.StartsWith('.')) { continue }
        $info = $null
        $infoFile = Join-Path $dir.FullName 'instance.json'
        if (Test-Path -LiteralPath $infoFile -PathType Leaf) {
            try { $info = Get-Content -LiteralPath $infoFile -Raw | ConvertFrom-Json } catch { $info = $null }
        }
        $folder = if ($info -and $info.GameFolder) { $info.GameFolder } else { Join-Path $dir.FullName 'Game' }
        $root = ConvertTo-GameRoot $folder
        if (-not $root) { continue }
        if ($info -and $info.GameFolderIsReferenced) { [void]$excluded.Add($root); continue }
        $detail = @()
        if ($info -and $info.RecordedGameVersion) { $detail += "Game $($info.RecordedGameVersion)" }
        if ($info -and $info.Branch -and $info.Branch -ne 'public') { $detail += "$($info.Branch) branch" }
        if ($info -and $info.Purpose -and $info.Purpose -ne 'Unspecified') { $detail += $info.Purpose }
        $name = if ($info -and $info.ChosenName) { $info.ChosenName } else { $dir.Name }
        $candidates.Add([pscustomobject]@{ Name = $name; Detail = ($detail -join '  |  '); GameFolder = $root })
    }
}

$current = ConvertTo-GameRoot $CurrentGameFolder
if ($current -and -not $excluded.Contains($current) -and -not ($candidates | Where-Object GameFolder -eq $current)) {
    $candidates.Insert(0, [pscustomobject]@{ Name = (Split-Path -Leaf (Split-Path -Parent $current)); Detail = 'Saved target'; GameFolder = $current })
}

if ($ListOnly) {
    $candidates | ForEach-Object { Write-Output $_.GameFolder }
    exit 0
}

$propsPath = Join-Path $ProjectDirectory 'GameFolder.user.props'

function Read-SavedGameFolder {
    if (-not (Test-Path -LiteralPath $propsPath -PathType Leaf)) { return $null }
    try {
        [xml]$saved = [System.IO.File]::ReadAllText($propsPath)
        $root = ConvertTo-GameRoot ([string]$saved.Project.PropertyGroup.GameFolder)
        if ($root -and -not $excluded.Contains($root)) { return $root }
    } catch {
        Write-Warning "Could not read the saved game folder: $($_.Exception.Message)"
    }
    return $null
}

function Save-GameFolder {
    param([string]$Folder)
    $escaped = [System.Security.SecurityElement]::Escape($Folder)
    $contents = @"
<Project>
  <PropertyGroup>
    <GameFolder>$escaped</GameFolder>
    <_SavedGameFolder>$escaped</_SavedGameFolder>
  </PropertyGroup>
</Project>
"@
    [System.IO.File]::WriteAllText($propsPath, $contents, [System.Text.UTF8Encoding]::new($false))
}

function Show-Picker {
    param($Items, [string]$Preselect)

    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    [System.Windows.Forms.Application]::EnableVisualStyles()

    # Picker colors.
    $black = [System.Drawing.ColorTranslator]::FromHtml('#000000')
    $graphite = [System.Drawing.ColorTranslator]::FromHtml('#1A1A1A')
    $gold = [System.Drawing.ColorTranslator]::FromHtml('#FFDA00')
    $champagne = [System.Drawing.ColorTranslator]::FromHtml('#FFF1B3')
    $steel = [System.Drawing.ColorTranslator]::FromHtml('#A6A6A6')
    $hairline = [System.Drawing.ColorTranslator]::FromHtml('#333333')
    $raised = [System.Drawing.ColorTranslator]::FromHtml('#2E2E2E')
    $hover = [System.Drawing.ColorTranslator]::FromHtml('#3D3D3D')
    $muted = [System.Drawing.ColorTranslator]::FromHtml('#8A8A8A')

    $font = New-Object System.Drawing.Font('Segoe UI', 10.5)
    $fontBold = New-Object System.Drawing.Font('Segoe UI Semibold', 12)
    $fontSmall = New-Object System.Drawing.Font('Segoe UI', 9)
    $fontTitle = New-Object System.Drawing.Font('Segoe UI Semibold', 15)

    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'Choose Build Target'
    $form.BackColor = $black
    $form.ForeColor = $champagne
    $form.Font = $font
    $form.FormBorderStyle = 'FixedDialog'
    $form.MaximizeBox = $false
    $form.MinimizeBox = $false
    $form.StartPosition = 'CenterScreen'
    $form.ClientSize = New-Object System.Drawing.Size(560, 420)
    $form.TopMost = $true
    $form.KeyPreview = $true

    $title = New-Object System.Windows.Forms.Label
    $title.Text = 'Choose Build Target'
    $title.Font = $fontTitle
    $title.ForeColor = $gold
    $title.AutoSize = $true
    $title.Location = New-Object System.Drawing.Point(20, 16)
    $form.Controls.Add($title)

    $sub = New-Object System.Windows.Forms.Label
    $projectName = Split-Path -Leaf $ProjectDirectory
    $sub.Text = "The Bannerlord instance $projectName deploys into."
    $sub.ForeColor = $steel
    $sub.AutoSize = $true
    $sub.Location = New-Object System.Drawing.Point(22, 50)
    $form.Controls.Add($sub)

    $list = New-Object System.Windows.Forms.ListBox
    $list.DrawMode = 'OwnerDrawFixed'
    $list.ItemHeight = 60
    $list.BorderStyle = 'None'
    $list.BackColor = $graphite
    $list.ForeColor = $champagne
    $list.IntegralHeight = $false
    $list.Location = New-Object System.Drawing.Point(20, 82)
    $list.Size = New-Object System.Drawing.Size(520, 260)
    foreach ($item in $Items) { [void]$list.Items.Add($item) }
    $list.add_DrawItem({
        param($s, $e)
        if ($e.Index -lt 0) { return }
        $it = $s.Items[$e.Index]
        $selected = ($e.State -band [System.Windows.Forms.DrawItemState]::Selected) -ne 0
        $g = $e.Graphics
        $g.TextRenderingHint = 'ClearTypeGridFit'
        $back = if ($selected) { $raised } else { $graphite }
        $g.FillRectangle((New-Object System.Drawing.SolidBrush($back)), $e.Bounds)
        $g.DrawLine((New-Object System.Drawing.Pen($hairline)), $e.Bounds.Left, $e.Bounds.Bottom - 1, $e.Bounds.Right, $e.Bounds.Bottom - 1)
        if ($selected) {
            $g.FillRectangle((New-Object System.Drawing.SolidBrush($gold)), $e.Bounds.Left, $e.Bounds.Top, 4, $e.Bounds.Height - 1)
        }
        $nameBrush = New-Object System.Drawing.SolidBrush($(if ($selected) { $gold } else { $champagne }))
        $g.DrawString($it.Name, $fontBold, $nameBrush, $e.Bounds.Left + 16, $e.Bounds.Top + 6)
        $line2 = if ($it.Detail) { $it.Detail } else { $it.GameFolder }
        $g.DrawString($line2, $fontSmall, (New-Object System.Drawing.SolidBrush($steel)), $e.Bounds.Left + 16, $e.Bounds.Top + 30)
        if ($it.Detail) {
            $w = $g.MeasureString($it.Detail + '    ', $fontSmall).Width
            $g.DrawString($it.GameFolder, $fontSmall, (New-Object System.Drawing.SolidBrush($muted)), $e.Bounds.Left + 16 + $w, $e.Bounds.Top + 30)
        }
    })
    $form.Controls.Add($list)

    $tips = New-Object System.Windows.Forms.ToolTip

    function New-Button([string]$text, [int]$x, [int]$w, [bool]$primary) {
        $b = New-Object System.Windows.Forms.Button
        $b.Text = $text
        $b.FlatStyle = 'Flat'
        $b.Size = New-Object System.Drawing.Size($w, 36)
        $b.Location = New-Object System.Drawing.Point($x, 362)
        $b.Cursor = 'Hand'
        if ($primary) {
            $b.BackColor = $gold; $b.ForeColor = $black
            $b.FlatAppearance.BorderSize = 0
            $b.FlatAppearance.MouseOverBackColor = [System.Drawing.ColorTranslator]::FromHtml('#C9A800')
            $b.Font = New-Object System.Drawing.Font('Segoe UI Semibold', 10.5)
        } else {
            $b.BackColor = $black; $b.ForeColor = $champagne
            $b.FlatAppearance.BorderColor = $hairline
            $b.FlatAppearance.MouseOverBackColor = $hover
        }
        $form.Controls.Add($b)
        return $b
    }

    $browse = New-Button 'Browse...' 20 110 $false
    $tips.SetToolTip($browse, 'Pick a game folder that is not a BEM instance.')
    $cancel = New-Button 'Cancel' 300 110 $false
    $tips.SetToolTip($cancel, 'Keep the current target and build into it.')
    $ok = New-Button 'Build Here' 420 120 $true
    $tips.SetToolTip($ok, 'Deploy into the selected instance and remember it for next time.')

    $script:picked = $null
    $ok.add_Click({ if ($list.SelectedItem) { $script:picked = $list.SelectedItem.GameFolder; $form.Close() } })
    $list.add_DoubleClick({ if ($list.SelectedItem) { $script:picked = $list.SelectedItem.GameFolder; $form.Close() } })
    $cancel.add_Click({ $form.Close() })
    $browse.add_Click({
        $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
        $dialog.Description = 'Select the Bannerlord game folder that contains Modules.'
        $dialog.ShowNewFolderButton = $false
        if ($gamesRoot -and (Test-Path -LiteralPath $gamesRoot)) { $dialog.SelectedPath = $gamesRoot }
        if ($dialog.ShowDialog($form) -eq 'OK') {
            $root = ConvertTo-GameRoot $dialog.SelectedPath
            if ($root -and -not $excluded.Contains($root)) { $script:picked = $root; $form.Close() }
            else { [void][System.Windows.Forms.MessageBox]::Show($form, 'That folder has no Modules folder, or it is the resting install. Pick a testing instance''s game folder.', 'Not a Build Target') }
        }
        $dialog.Dispose()
    })
    $form.add_KeyDown({
        param($s, $e)
        if ($e.KeyCode -eq 'Enter') { $ok.PerformClick() }
        elseif ($e.KeyCode -eq 'Escape') { $form.Close() }
    })

    $index = 0
    for ($i = 0; $i -lt $list.Items.Count; $i++) {
        if ($list.Items[$i].GameFolder -eq $Preselect) { $index = $i }
    }
    if ($list.Items.Count) { $list.SelectedIndex = $index }
    $form.add_HandleCreated({
        # Dark title bar (DWMWA_USE_IMMERSIVE_DARK_MODE) so the frame matches the dark window.
        try {
            if (-not ('BannerlordPicker.Dwm' -as [type])) {
                Add-Type -Namespace BannerlordPicker -Name Dwm -MemberDefinition '[DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);'
            }
            $on = 1
            [void][BannerlordPicker.Dwm]::DwmSetWindowAttribute($form.Handle, 20, [ref]$on, 4)
        } catch { }
    })
    $form.add_Shown({ $form.Activate(); $list.Focus() })
    [void]$form.ShowDialog()
    $form.Dispose()
    return $script:picked
}

$propsExistedAtStart = Test-Path -LiteralPath $propsPath -PathType Leaf
$propsWriteTimeAtStart = if ($propsExistedAtStart) { (Get-Item -LiteralPath $propsPath).LastWriteTimeUtc } else { [DateTime]::MinValue }

# One picker per project at a time: the net472 and net6 inner builds both reach here, and the second takes the
# first's answer instead of asking again. An IDE that builds them one after the other starts the second only
# after the first saved, so a pick saved in the last minute also counts as this build's answer.
$pickerMutex = [System.Threading.Mutex]::new($false, 'Local\BannerlordTemplate.GameFolderPicker')
$ownsPickerMutex = $false
try {
    try { $ownsPickerMutex = $pickerMutex.WaitOne() } catch [System.Threading.AbandonedMutexException] { $ownsPickerMutex = $true }

    $saved = Read-SavedGameFolder
    $writtenByAnotherBuild = (Test-Path -LiteralPath $propsPath -PathType Leaf) -and
        (-not $propsExistedAtStart -or (Get-Item -LiteralPath $propsPath).LastWriteTimeUtc -gt $propsWriteTimeAtStart -or
         ([DateTime]::UtcNow - (Get-Item -LiteralPath $propsPath).LastWriteTimeUtc).TotalSeconds -lt 60)
    if ($saved -and ($writtenByAnotherBuild -or -not $ForcePrompt)) { Write-Output $saved; return }

    $default = if ($saved) { $saved } elseif ($candidates.Count) { $candidates[0].GameFolder } else { $null }
    if ($saved -and -not ($candidates | Where-Object GameFolder -eq $saved)) {
        $candidates.Insert(0, [pscustomobject]@{ Name = (Split-Path -Leaf (Split-Path -Parent $saved)); Detail = 'Saved target'; GameFolder = $saved })
    }

    # Nothing to choose between, or no desktop to ask on: use the default without a window.
    $interactive = [Environment]::UserInteractive -and [System.Diagnostics.Process]::GetCurrentProcess().SessionId -ne 0
    if ($candidates.Count -le 1 -or -not $interactive) {
        if ($default) {
            if ($default -ne $saved) { Save-GameFolder $default }
            Write-Output $default
        }
        return
    }

    $picked = Show-Picker $candidates $default
    if (-not $picked) { if ($saved) { Write-Output $saved }; return }
    Save-GameFolder $picked
    Write-Output $picked
} finally {
    if ($ownsPickerMutex) { $pickerMutex.ReleaseMutex() }
    $pickerMutex.Dispose()
}
