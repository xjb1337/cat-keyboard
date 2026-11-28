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
    $restingCursor = [Windows.Point]::new(202, 145)
    foreach ($frame in 1..580) {
        $cat.UpdateCursorPosition($restingCursor, $false)
        if ($frame % 8 -eq 0) { $cat.OnMouseWheel(120) }
        $cat.Update(0.05)
    }
    Assert-Equal $cat.IsSleeping $true 'Reading and a parked cursor allow sleep'
    $cat.OnMouseWheel(-120)
    Assert-Equal $cat.IsSleeping $true 'A sleeping cat stays asleep on scroll'
    $cat.OnKeyDown(65)
    Assert-Equal $cat.IsSleeping $false 'First keystroke wakes the cat'

    # 6. UpdateService semantic version comparison
    Assert-Equal ([CatKeyboard.Services.UpdateService]::NormalizeVersion('v2.1.0-beta.1')) '2.1.0' 'NormalizeVersion'
    Assert-Equal ([CatKeyboard.Services.UpdateService]::CompareVersions('v2.1.0', '2.0.9') -gt 0) $true 'Version 2.1.0 > 2.0.9'
    Assert-Equal ([CatKeyboard.Services.UpdateService]::CompareVersions('2.1.0', 'v2.1.0')) 0 'Version equal'
    Assert-Equal ([CatKeyboard.Services.UpdateService]::CompareVersions('2.0.0', '2.1.0') -lt 0) $true 'Version 2.0.0 < 2.1.0'

    'Passed settings, backup, wardrobe migration, shifts, stats, save retry, reminders, icons, key sounds, sleep/wake, and update version checks.'
}
finally {
    if (Test-Path $path) { [IO.File]::Delete($path) }
    if (Test-Path ($path + '.bak')) { [IO.File]::Delete($path + '.bak') }
    if (Test-Path $statsPath) { [IO.File]::Delete($statsPath) }
}
