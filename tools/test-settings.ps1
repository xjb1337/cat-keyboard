# Run with Windows PowerShell after build.ps1.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom((Join-Path $root 'dist\CatKeyboard.exe'))

$type = [CatKeyboard.Models.AppSettings]
$load = $type.GetMethod('LoadFromFile', [Reflection.BindingFlags]'Static,NonPublic')
$save = $type.GetMethod('SaveToFile', [Reflection.BindingFlags]'Instance,NonPublic')
$path = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
$statsPath = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())

function Assert-Equal {
    param($Actual, $Expected, [string]$Label)
    if ($Actual -ne $Expected) { throw "Assertion failed for ${Label}: expected '$Expected', got '$Actual'" }
}

function Assert-RoundTrip {
    param($Expected)
    $actual = $load.Invoke($null, @($path.psobject.BaseObject))
    foreach ($property in 'Scale','WindowLeft','ShowBubbles','IsLockedClickThrough','PrivacyMaskStyle','DayCatVariant','NightCatVariant','FixedCatVariant','KeyboardTheme','Accessory','BubbleFilter','SoundProfile','FullscreenBehavior','StatsOverlayMode','SnapToEdges','AltDragWhenLocked','RestReminderEnabled','RestReminderMinutes','ManualPrivacy','LastSettingsTab','AutoCheckUpdates','SkippedUpdateVersion') {
        Assert-Equal $actual.$property $Expected.$property $property
    }
}

try {
    # 1. Full V2 round-trip + legacy BOM load + atomic replacement save
    $settings = [CatKeyboard.Models.AppSettings]::new()
    $settings.Scale = 1.65
    $settings.WindowLeft = -123
    $settings.ShowBubbles = $false
    $settings.IsLockedClickThrough = $true
    $settings.PrivacyMaskStyle = [CatKeyboard.Models.PrivacyMaskStyle]::HideCompletely
    $settings.DayCatVariant = [CatKeyboard.Models.CatVariant]::Orange
    $settings.NightCatVariant = [CatKeyboard.Models.CatVariant]::Tuxedo
    $settings.FixedCatVariant = [CatKeyboard.Models.CatVariant]::Calico
    $settings.KeyboardTheme = [CatKeyboard.Models.KeyboardThemeKind]::MatchaGreen
    $settings.Accessory = [CatKeyboard.Models.CatAccessoryKind]::RoundGlasses
    $settings.BubbleFilter = [CatKeyboard.Models.BubbleFilterMode]::ShortcutsOnly
    $settings.SoundProfile = [CatKeyboard.Models.SoundProfileKind]::PawSoft
    $settings.FullscreenBehavior = [CatKeyboard.Models.FullscreenBehavior]::MuteOnly
    $settings.StatsOverlayMode = [CatKeyboard.Models.StatsOverlayMode]::Always
    $settings.SnapToEdges = $false
    $settings.AltDragWhenLocked = $false
    $settings.RestReminderEnabled = $false
    $settings.RestReminderMinutes = 60
    $settings.ManualPrivacy = $true
    $settings.LastSettingsTab = 4
    $settings.AutoCheckUpdates = $false
    $settings.SkippedUpdateVersion = '2.9.9'
    $save.Invoke($settings, @($path.psobject.BaseObject))
    Assert-RoundTrip $settings

    $json = [IO.File]::ReadAllText($path)
    [IO.File]::WriteAllText($path, $json, [Text.UTF8Encoding]::new($true))
    Assert-RoundTrip $settings

    $settings.Scale = 0.65
    $save.Invoke($settings, @($path.psobject.BaseObject))
    Assert-RoundTrip $settings
    if ([IO.File]::ReadAllBytes($path)[0] -ne 0x7B) { throw 'Unexpected file prefix' }

    # 1b. Backup recovery test when primary settings.json is corrupted
    if (-not (Test-Path ($path + '.bak'))) { throw 'Expected .bak backup file after second save' }
    [IO.File]::WriteAllText($path, '{corrupted json', [Text.UTF8Encoding]::new($false))
    $healed = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $healed.ManualPrivacy $true 'Healed ManualPrivacy from .bak'
    Assert-Equal $healed.LastSettingsTab 4 'Healed LastSettingsTab from .bak'
    [IO.File]::WriteAllText($path, '{corrupted again')
    $healed = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $healed.Scale 1.65 'Repeated recovery preserves the original backup'
    Assert-Equal (([IO.File]::ReadAllText($path) | ConvertFrom-Json).Scale) 1.65 'Repaired primary'

    # Upgrading a global accessory keeps every unedited cat dressed, including after a restart.
    foreach ($breed in [CatKeyboard.Models.CatCatalog]::AllBreeds) {
        Assert-Equal $healed.GetOutfit($breed).Glasses $true "Inherited glasses for $breed"
    }
    $orange = [CatKeyboard.Models.CatVariant]::Orange
    $blue = [CatKeyboard.Models.CatVariant]::Black
    $outfit = $healed.GetOutfit($orange)
    $outfit.Bow = $true
    $outfit.Head = [CatKeyboard.Models.HeadwearKind]::Headphones
    $healed.SetOutfit($orange, $outfit)
    $healed.SetOutfit($blue, [CatKeyboard.Models.CatOutfit]::new())
    $save.Invoke($healed, @($path.psobject.BaseObject))
    $wardrobe = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $wardrobe.GetOutfit($orange) $outfit 'Complete outfit survives restart'
    Assert-Equal $wardrobe.GetOutfit($blue).Glasses $false 'Explicitly bare overrides inherited glasses'
    Assert-Equal $wardrobe.GetOutfit([CatKeyboard.Models.CatVariant]::Calico).Glasses $true 'Other cats retain the legacy accessory'
    $wardrobe.ResetToDefaults($true)
    Assert-Equal $wardrobe.GetOutfit($orange) ([CatKeyboard.Models.CatOutfit]::new()) 'Reset clears the wardrobe'

    # 2. Legacy V1 JSON migration test (no V2Initialized field)
    $legacyJson = '{"Scale":1.25,"Opacity":0.85,"ShiftModeValue":2,"DayStartHour":7,"NightStartHour":19,"ShowBubbles":true,"SoundInitialized":true,"SoundEnabled":true,"SoundVolume":0.5}'
    [IO.File]::WriteAllText($path, $legacyJson, [Text.UTF8Encoding]::new($false))
    $migrated = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $migrated.Scale 1.25 'Legacy Scale'
    Assert-Equal $migrated.V2Initialized $true 'V2Initialized'
    Assert-Equal $migrated.FixedCatVariant ([CatKeyboard.Models.CatVariant]::Black) 'Legacy ForceBlack migration'
    Assert-Equal $migrated.SnapToEdges $true 'Migrated SnapToEdges default'
    Assert-Equal $migrated.RestReminderMinutes 45 'Migrated RestReminderMinutes default'

    # 3. ShiftScheduler 5-breed resolution
    $sched = [CatKeyboard.Models.AppSettings]::new()
    $sched.ShiftMode = [CatKeyboard.Models.ShiftMode]::Auto
    $sched.DayCatVariant = [CatKeyboard.Models.CatVariant]::Calico
    $sched.NightCatVariant = [CatKeyboard.Models.CatVariant]::Tuxedo
    $dayRes = [CatKeyboard.Services.ShiftScheduler]::ResolveVariant($sched, (Get-Date -Hour 10 -Minute 0))
    $nightRes = [CatKeyboard.Services.ShiftScheduler]::ResolveVariant($sched, (Get-Date -Hour 22 -Minute 0))
    Assert-Equal $dayRes ([CatKeyboard.Models.CatVariant]::Calico) 'Auto Day breed'
    Assert-Equal $nightRes ([CatKeyboard.Models.CatVariant]::Tuxedo) 'Auto Night breed'

    # 4. StatsStore save/load/prune
    $storeType = [CatKeyboard.Models.StatsStore]
    $sLoad = $storeType.GetMethod('LoadFromFile', [Reflection.BindingFlags]'Static,NonPublic')
    $sSave = $storeType.GetMethod('SaveToFile', [Reflection.BindingFlags]'Instance,NonPublic')
    $store = [CatKeyboard.Models.StatsStore]::new()
    $today = $store.GetOrCreateDay((Get-Date))
    $today.KeyPresses = 321
    $today.MouseClicks = 88
    $today.PeakWpm = 76
    $today.PetCount = 9
    [void]$sSave.Invoke($store, @($statsPath.psobject.BaseObject))
    $reloadedStats = $sLoad.Invoke($null, @($statsPath.psobject.BaseObject))
    $rToday = $reloadedStats.GetOrCreateDay((Get-Date))
    Assert-Equal $rToday.KeyPresses 321 'Stats KeyPresses'
    Assert-Equal $rToday.PeakWpm 76 'Stats PeakWpm'

    $statsJson = [IO.File]::ReadAllText($statsPath) | ConvertFrom-Json
    $statsJson.Days = @($null) + $statsJson.Days
    [IO.File]::WriteAllText($statsPath, ($statsJson | ConvertTo-Json -Depth 4))
    $ctor = [CatKeyboard.Models.TypingStatsTracker].GetConstructor(
        [Reflection.BindingFlags]'Instance,NonPublic', $null, [type[]]@([string]), $null)
    $tracker = $ctor.Invoke(@($statsPath.psobject.BaseObject))
    Assert-Equal $tracker.Today.KeyPresses 321 'A null day preserves valid history'
    $tracker.Update(10, $true, 10)
    Assert-Equal $tracker.Today.ActiveSeconds 0 'Idle startup'
    $tracker.RecordKeyPress()
    $tracker.RecordKeyPress()
    $tracker.Update(0.5, $true, 10)
    Assert-Equal ($tracker.CurrentWpm -gt 0) $true 'WPM while typing'
    $tracker.Update(600, $true, 10)
    Assert-Equal $tracker.CurrentWpm 0 'WPM after a timer gap'
    Assert-Equal $tracker.ContinuousActiveMinutes 0 'Session after a timer gap'
    Assert-Equal $tracker.Today.ActiveSeconds 30 'Only the active window is credited'

    $tracker.RecordMouseClick()
    $tracker.Update(0.75, $false, 10)
    $tracker.ResetToday()
    $tracker.Update(10, $false, 10)
    Assert-Equal $tracker.Today.ActiveSeconds 0 'Idle after resetting today'
    $tracker.RecordPetInteraction()
    $tracker.Update(0.25, $false, 10)
    Assert-Equal $tracker.Today.ActiveSeconds 0 'Reset clears fractional seconds'
    $tracker.Update(0.75, $false, 10)
    Assert-Equal $tracker.Today.ActiveSeconds 1 'Pet interaction starts activity'

    $locked = [IO.File]::Open($statsPath, 'Open', 'Read', 'None')
    try {
        $tracker.RecordKeyPress()
        $tracker.Flush()
    } finally { $locked.Dispose() }
    $beforeRetry = $sLoad.Invoke($null, @($statsPath.psobject.BaseObject))
    Assert-Equal $beforeRetry.GetOrCreateDay((Get-Date)).KeyPresses 0 'Locked save leaves the prior snapshot'
    $tracker.Flush()
    $afterRetry = $sLoad.Invoke($null, @($statsPath.psobject.BaseObject))
    Assert-Equal $afterRetry.GetOrCreateDay((Get-Date)).KeyPresses 1 'Retry saves pending changes'

    foreach ($interval in 1..20) {
        $tracker.RecordMouseClick()
        $tracker.Update(30, $false, 10)
    }
    Assert-Equal $tracker.IsReminderPending $false 'Suppressed reminder'
    $tracker.Update(0.1, $true, 10)
    Assert-Equal $tracker.IsReminderPending $true 'Due reminder after suppression ends'
    $tracker.Update(300, $true, 10)
    Assert-Equal $tracker.IsReminderPending $false 'Five idle minutes clear a reminder'

    # 5. IconFactory for all 5 breeds + SoundEngine synthesis
    foreach ($b in [CatKeyboard.Models.CatCatalog]::AllBreeds) {
        $ic = [CatKeyboard.Services.IconFactory]::CreateCatIcon($b)
        if ($null -eq $ic) { throw "Icon null for $b" }
        $ic.Dispose()
    }
    $se = [CatKeyboard.Services.SoundEngine]::new()
    $seType = $se.GetType()
    $instanceFlags = [Reflection.BindingFlags]'Instance,NonPublic'
    $clipFor = $seType.GetMethod('GetKeyClip', $instanceFlags)
    $stroke = [CatKeyboard.Services.InputEvent]::new()
    $stroke.VkCode = 13
    $stroke.ScanCode = 28
    $stroke.IsExtended = $true
    Assert-Equal $stroke.PhysicalKey 0x11C 'Keypad enter'
    $stroke.IsExtended = $false
    Assert-Equal $stroke.PhysicalKey 0x1C 'Main return'
    $stroke.VkCode = 81
    $stroke.ScanCode = 30
    Assert-Equal $stroke.PhysicalKey 30 'Physical position survives layout changes'
    $stroke.ProtectedKey = $true
    Assert-Equal $stroke.PhysicalKey 0 'Protected input has no sound signature'
    $hash = [Security.Cryptography.SHA256]::Create()
    foreach ($profile in [Enum]::GetValues([CatKeyboard.Models.SoundProfileKind])) {
        $tones = foreach ($key in 30,31,32,33,57,28,284,14) {
            $samples = $clipFor.Invoke($se, @([int]$profile, $key))
            $bytes = [byte[]]::new($samples.Length * 4)
            [Buffer]::BlockCopy($samples, 0, $bytes, 0, $bytes.Length)
            [Convert]::ToBase64String($hash.ComputeHash($bytes))
        }
        Assert-Equal ($tones | Sort-Object -Unique).Count 8 "Distinct A S D F space return keypad-enter backspace in $profile"
    }
    $hash.Dispose()
    # Render actual voices into PCM at the default volume without opening a system audio device.
    $seType.GetField('_enabled', $instanceFlags).SetValue($se, $true)
    $mix = $seType.GetMethod('MixIntoBuffer', $instanceFlags)
    $energies = foreach ($strike in 1..14) {
        $se.PlayKey([int]30)
        $pcm = [int16[]]::new(2048)
        $mix.Invoke($se, (, $pcm))
        $energy = 0.0
        foreach ($sample in $pcm) { $energy += [double]$sample * $sample }
        $energy
    }
    $range = $energies | Measure-Object -Minimum -Maximum
    $spread = 10 * [Math]::Log10($range.Maximum / $range.Minimum)
    Assert-Equal ($spread -ge 5.8 -and $spread -le 6.1) $true 'Fourteen A strokes span about six dB'
    'Mixed 14 A strokes, {0:N2} dB from lightest to heaviest.' -f $spread
    $se.Dispose()

    $cat = [CatKeyboard.Visuals.CatCanvasRenderer]::new()
    $catType = $cat.GetType()
    $mouseTargetXField = $catType.GetField('_mouseTargetX', $instanceFlags)
    $mouseActivityField = $catType.GetField('_mouseActivityTimer', $instanceFlags)
    $restingCursor = [Windows.Point]::new(202, 145)
    foreach ($frame in 1..580) {
        $cat.UpdateCursorPosition($restingCursor, $false)
        $cat.Update(0.05)
    }
    Assert-Equal $cat.IsSleeping $true 'Idle with a parked cursor allows sleep'
    Assert-Equal $cat.CanThrottleFrameRate $true 'Sleeping idle renderer allows frame throttling'

    # Tiny mouse jitter while sleeping must neither move the virtual mouse nor wake the cat
    $cat.OnMouseMove(0.51, 0.50)
    Assert-Equal $cat.IsSleeping $true 'Tiny mouse jitter keeps sleeping'
    Assert-Equal $cat.CanThrottleFrameRate $true 'Tiny mouse jitter preserves frame throttling'
    Assert-Equal ([double]$mouseTargetXField.GetValue($cat)) 0.0 'Tiny mouse jitter does not move desk mouse while asleep'

    # Mouse wheel scrolling wakes the sleeping cat and activates the mouse paw
    $cat.OnMouseWheel(-120)
    Assert-Equal $cat.IsSleeping $false 'Mouse wheel scroll wakes sleeping cat'
    Assert-Equal $cat.CanThrottleFrameRate $false 'Waking on scroll restores full frame rate'
    Assert-Equal (([double]$mouseActivityField.GetValue($cat)) -gt 0.0) $true 'Mouse wheel scroll activates mouse paw'

    # Put cat back to sleep and verify intentional mouse move wakes it
    foreach ($frame in 1..580) {
        $cat.UpdateCursorPosition($restingCursor, $false)
        $cat.Update(0.05)
    }
    Assert-Equal $cat.IsSleeping $true 'Idle renderer returns to sleep after scroll'
    $cat.OnMouseMove(0.65, 0.50)
    Assert-Equal $cat.IsSleeping $false 'Intentional mouse movement wakes sleeping cat'
    Assert-Equal $cat.CanThrottleFrameRate $false 'Waking on mouse move restores full frame rate'
    Assert-Equal ([Math]::Round([double]$mouseTargetXField.GetValue($cat), 2)) 0.30 'Intentional mouse move updates desk mouse target'
    Assert-Equal (([double]$mouseActivityField.GetValue($cat)) -gt 0.0) $true 'Intentional mouse move activates mouse paw'

    # Put cat back to sleep and verify keystroke also wakes it
    foreach ($frame in 1..580) {
        $cat.UpdateCursorPosition($restingCursor, $false)
        $cat.Update(0.05)
    }
    Assert-Equal $cat.IsSleeping $true 'Idle renderer returns to sleep'
    $cat.OnKeyDown(65)
    Assert-Equal $cat.IsSleeping $false 'First keystroke wakes the cat'
    Assert-Equal $cat.CanThrottleFrameRate $false 'Waking immediately restores full frame rate'

    # 5b. Smooth paw pursuit, heavy key jolt, drowsy/yawn transition, and all 5 breed portraits
    $leftCurrXField = $catType.GetField('_leftCurrNormX', $instanceFlags)
    $leftTargetXField = $catType.GetField('_leftTargetNormX', $instanceFlags)
    $deskJoltField = $catType.GetField('_deskJolt', $instanceFlags)
    $headBounceVelField = $catType.GetField('_headBounceVel', $instanceFlags)
    $drowsyField = $catType.GetField('_drowsyBlend', $instanceFlags)
    $yawnedField = $catType.GetField('_hasYawnedThisIdle', $instanceFlags)

    $cat.OnKeyDown(81) # Q (far left)
    $qTarget = [double]$leftTargetXField.GetValue($cat)
    $qBefore = [double]$leftCurrXField.GetValue($cat)
    Assert-Equal ([Math]::Abs($qBefore - $qTarget) -gt 0.01) $true 'Key press targets smoothly instead of teleporting'
    foreach ($frame in 1..8) { $cat.Update(0.02) }
    $qAfter = [double]$leftCurrXField.GetValue($cat)
    Assert-Equal ([Math]::Abs($qAfter - $qTarget) -lt [Math]::Abs($qBefore - $qTarget)) $true 'Paw smoothly pursues new key position'

    $cat.OnKeyDown(0x0D) # Enter
    Assert-Equal (([double]$deskJoltField.GetValue($cat)) -gt 0.0) $true 'Enter key triggers desk micro-jolt'
    Assert-Equal (([double]$headBounceVelField.GetValue($cat)) -gt 0.0) $true 'Enter key triggers spring head bounce'

    # Advance from wake to ~21s idle: drowsy + yawn before sleep starts at 25s
    $drowsyCat = [CatKeyboard.Visuals.CatCanvasRenderer]::new()
    foreach ($frame in 1..420) {
        $drowsyCat.UpdateCursorPosition($restingCursor, $false)
        $drowsyCat.Update(0.05)
    }
    Assert-Equal $drowsyCat.IsSleeping $false 'Still in pre-sleep drowsy phase at 21s'
    Assert-Equal (([double]$drowsyField.GetValue($drowsyCat)) -gt 0.2) $true 'Drowsy eyelids engage before sleep'
    Assert-Equal ([bool]$yawnedField.GetValue($drowsyCat)) $true 'Cat yawns before falling asleep'

    # Advance remaining 8s to 29s: sleeps cleanly and settles springs for frame throttling
    foreach ($frame in 1..160) {
        $drowsyCat.UpdateCursorPosition($restingCursor, $false)
        $drowsyCat.Update(0.05)
    }
    Assert-Equal $drowsyCat.IsSleeping $true 'Sleeps after drowsy/yawn transition'
    Assert-Equal $drowsyCat.CanThrottleFrameRate $true 'Springs and yawn settle cleanly in sleep'

    $fullOutfit = [CatKeyboard.Models.CatOutfit]::new()
    $fullOutfit.Glasses = $true
    $fullOutfit.Bow = $true
    $fullOutfit.Head = [CatKeyboard.Models.HeadwearKind]::MiniCrown
    foreach ($b in [CatKeyboard.Models.CatCatalog]::AllBreeds) {
        $portrait = $drowsyCat.CreateWardrobePortrait($b, $fullOutfit)
        if ($null -eq $portrait) { throw "Portrait null for $b" }
    }

    # 6. UpdateService semantic version comparison
    Assert-Equal ([CatKeyboard.Services.UpdateService]::NormalizeVersion('v2.1.0-beta.1')) '2.1.0' 'NormalizeVersion'
    Assert-Equal ([CatKeyboard.Services.UpdateService]::CompareVersions('v2.1.0', '2.0.9') -gt 0) $true 'Version 2.1.0 > 2.0.9'
    Assert-Equal ([CatKeyboard.Services.UpdateService]::CompareVersions('2.1.0', 'v2.1.0')) 0 'Version equal'
    Assert-Equal ([CatKeyboard.Services.UpdateService]::CompareVersions('2.0.0', '2.1.0') -lt 0) $true 'Version 2.0.0 < 2.1.0'

    # 7. V4 customizable global hotkeys migration, round-trip, formatting & reset
    $v3Json = '{"Scale":1.1,"V2Initialized":true,"V3Initialized":true}'
    [IO.File]::WriteAllText($path, $v3Json, [Text.UTF8Encoding]::new($false))
    $v4Upgraded = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $v4Upgraded.V4Initialized $true 'V4Initialized auto-migrated'
    Assert-Equal $v4Upgraded.PrivacyHotkey.FormatDisplay() 'Ctrl + Alt + P' 'Default PrivacyHotkey migrated'
    Assert-Equal $v4Upgraded.LockHotkey.FormatDisplay() 'Ctrl + Alt + L' 'Default LockHotkey migrated'
    Assert-Equal $v4Upgraded.MuteHotkey.IsEmpty $true 'Default MuteHotkey empty'
    Assert-Equal $v4Upgraded.NextCatHotkey.IsEmpty $true 'Default NextCatHotkey empty'

    $customPriv = [CatKeyboard.Models.HotkeyBinding]::new()
    $customPriv.Modifiers = [uint32](0x0002 -bor 0x0004)
    $customPriv.VirtualKey = [uint32]0x50
    $customMute = [CatKeyboard.Models.HotkeyBinding]::new()
    $customMute.Modifiers = [uint32]0x0001
    $customMute.VirtualKey = [uint32]0x4D
    $v4Upgraded.PrivacyHotkey = $customPriv
    $v4Upgraded.MuteHotkey = $customMute
    $v4Upgraded.LockHotkey = [CatKeyboard.Models.HotkeyBinding]::Empty
    $save.Invoke($v4Upgraded, @($path.psobject.BaseObject))
    $v4Reloaded = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $v4Reloaded.PrivacyHotkey.FormatDisplay() 'Ctrl + Shift + P' 'Custom PrivacyHotkey round-trip'
    Assert-Equal $v4Reloaded.MuteHotkey.FormatDisplay() 'Alt + M' 'Custom MuteHotkey round-trip'
    Assert-Equal $v4Reloaded.LockHotkey.IsEmpty $true 'Cleared LockHotkey stays empty'
    Assert-Equal ([CatKeyboard.Models.HotkeyBinding]::IsValidBinding(0, 0xA2)) $false 'Bare modifier rejected'
    Assert-Equal ([CatKeyboard.Models.HotkeyBinding]::IsValidBinding(0, 0x77)) $true 'Function key F8 allowed'
    $v4Reloaded.ResetToDefaults($true)
    Assert-Equal $v4Reloaded.PrivacyHotkey.FormatDisplay() 'Ctrl + Alt + P' 'Reset restores PrivacyHotkey'
    Assert-Equal $v4Reloaded.LockHotkey.FormatDisplay() 'Ctrl + Alt + L' 'Reset restores LockHotkey'

    # 8. Portable-aware StatsFilePath, PrivacyGuard distinction & GlobalInputHook modifier reconciliation
    Assert-Equal ([IO.Path]::GetDirectoryName([CatKeyboard.Models.StatsStore]::StatsFilePath)) ([CatKeyboard.Models.AppSettings]::SettingsDirectory) 'StatsStore shares SettingsDirectory'

    $pg = [CatKeyboard.Services.PrivacyGuard]::new()
    Assert-Equal $pg.IsPasswordFocused $true 'PrivacyGuard fails closed initially'
    Assert-Equal $pg.IsConfirmedPasswordField $false 'Unverified focus does not confirm password field'
    $pg.Dispose()

    $reconcile = [CatKeyboard.Services.GlobalInputHook].GetMethod('ReconcileModifierFlag', [Reflection.BindingFlags]'Static,NonPublic')
    Assert-Equal ($reconcile.Invoke($null, @($true, $false))) $false 'Stale modifier cleared when OS key is up'
    Assert-Equal ($reconcile.Invoke($null, @($true, $true))) $true 'Active modifier retained when OS key is down'

    # 9. V5 AutoDockToEdges migration/persistence, EdgeDockHelper & CatCanvasRenderer peeking mode
    $v4OnlyJson = '{"Scale":1.0,"V2Initialized":true,"V3Initialized":true,"V4Initialized":true}'
    [IO.File]::WriteAllText($path, $v4OnlyJson, [Text.UTF8Encoding]::new($false))
    $v5Upgraded = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $v5Upgraded.V5Initialized $true 'V5Initialized auto-migrated'
    Assert-Equal $v5Upgraded.AutoDockToEdges $true 'Default AutoDockToEdges is true'
    $v5Upgraded.AutoDockToEdges = $false
    $save.Invoke($v5Upgraded, @($path.psobject.BaseObject))
    $v5Reloaded = $load.Invoke($null, @($path.psobject.BaseObject))
    Assert-Equal $v5Reloaded.AutoDockToEdges $false 'AutoDockToEdges false round-trip'
    $v5Reloaded.ResetToDefaults($true)
    Assert-Equal $v5Reloaded.AutoDockToEdges $true 'Reset restores AutoDockToEdges'

    $leftScreen = [System.Drawing.Rectangle]::new(0, 0, 1920, 1080)
    $rightScreen = [System.Drawing.Rectangle]::new(1920, 0, 1920, 1080)
    $singleScreens = [System.Drawing.Rectangle[]]@($leftScreen)
    $dualScreens = [System.Drawing.Rectangle[]]@($leftScreen, $rightScreen)

    Assert-Equal ([CatKeyboard.Services.EdgeDockHelper]::DetectEdgeDockTrigger(-25, 410, 0, 1920, 200, $leftScreen, $singleScreens, 500)) ([CatKeyboard.Models.EdgeDockSide]::Left) 'Overdrag left triggers Left dock'
    Assert-Equal ([CatKeyboard.Services.EdgeDockHelper]::DetectEdgeDockTrigger(1540, 410, 0, 1920, 1700, $leftScreen, $singleScreens, 500)) ([CatKeyboard.Models.EdgeDockSide]::Right) 'Overdrag right triggers Right dock'
    Assert-Equal ([CatKeyboard.Services.EdgeDockHelper]::DetectEdgeDockTrigger(0, 410, 0, 1920, 200, $leftScreen, $singleScreens, 500)) ([CatKeyboard.Models.EdgeDockSide]::None) 'Snapped at edge without overdrag stays expanded'
    Assert-Equal ([CatKeyboard.Services.EdgeDockHelper]::DetectEdgeDockTrigger(1540, 410, 0, 1920, 1919, $leftScreen, $dualScreens, 500)) ([CatKeyboard.Models.EdgeDockSide]::None) 'Shared seam between dual monitors does not dock'
    Assert-Equal ([CatKeyboard.Services.EdgeDockHelper]::DetectEdgeDockTrigger(3440, 410, 1920, 3840, 3838, $rightScreen, $dualScreens, 500)) ([CatKeyboard.Models.EdgeDockSide]::Right) 'Outer edge of secondary monitor docks Right'
    Assert-Equal ([CatKeyboard.Services.EdgeDockHelper]::ComputePopOutLeft([CatKeyboard.Models.EdgeDockSide]::Left, 0, 1920, 410)) 14 'PopOut Left keeps 14 DIP margin'
    Assert-Equal ([CatKeyboard.Services.EdgeDockHelper]::ComputePopOutLeft([CatKeyboard.Models.EdgeDockSide]::Right, 0, 1920, 410)) 1496 'PopOut Right keeps 14 DIP margin'

    $cat.DockSide = [CatKeyboard.Models.EdgeDockSide]::Right
    Assert-Equal $cat.Width 76 'Docked peek width'
    Assert-Equal $cat.Height 132 'Docked peek height'
    $cat.Update(0.05)
    $cat.UpdatePeekHover([Windows.Point]::new(40, 66), $true)
    Assert-Equal $cat.CanThrottleFrameRate $false 'Hovered peek stays responsive at full frame rate'
    $cat.DockSide = [CatKeyboard.Models.EdgeDockSide]::None
    $cat.TriggerPopOutBounce()
    Assert-Equal $cat.Width 410 'Undocked width restored'
    Assert-Equal $cat.Height 346 'Undocked height restored'
    Assert-Equal $cat.IsSleeping $false 'Pop-out wakes cat'

    'Passed settings, backup, wardrobe migration, shifts, stats, save retry, reminders, icons, key sounds, sleep/wake, hotkeys, privacy, edge docking, and update version checks.'
}
finally {
    if (Test-Path $path) { [IO.File]::Delete($path) }
    if (Test-Path ($path + '.bak')) { [IO.File]::Delete($path + '.bak') }
    if (Test-Path $statsPath) { [IO.File]::Delete($statsPath) }
}
