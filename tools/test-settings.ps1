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
    foreach ($property in 'Scale','WindowLeft','ShowBubbles','IsLockedClickThrough','PrivacyMaskStyle','DayCatVariant','NightCatVariant','FixedCatVariant','KeyboardTheme','Accessory','BubbleFilter','SoundProfile','FullscreenBehavior','StatsOverlayMode','SnapToEdges','AltDragWhenLocked','RestReminderEnabled','RestReminderMinutes') {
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
    $save.Invoke($settings, @($path.psobject.BaseObject))
    Assert-RoundTrip $settings

    $json = [IO.File]::ReadAllText($path)
    [IO.File]::WriteAllText($path, $json, [Text.UTF8Encoding]::new($true))
    Assert-RoundTrip $settings

    $settings.Scale = 0.65
    $save.Invoke($settings, @($path.psobject.BaseObject))
    Assert-RoundTrip $settings
    if ([IO.File]::ReadAllBytes($path)[0] -ne 0x7B) { throw 'Unexpected file prefix' }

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
    $sSave.Invoke($store, @($statsPath.psobject.BaseObject))
    $reloadedStats = $sLoad.Invoke($null, @($statsPath.psobject.BaseObject))
    $rToday = $reloadedStats.GetOrCreateDay((Get-Date))
    Assert-Equal $rToday.KeyPresses 321 'Stats KeyPresses'
    Assert-Equal $rToday.PeakWpm 76 'Stats PeakWpm'

    # 5. IconFactory for all 5 breeds + SoundEngine synthesis
    foreach ($b in [CatKeyboard.Models.CatCatalog]::AllBreeds) {
        $ic = [CatKeyboard.Services.IconFactory]::CreateCatIcon($b)
        if ($null -eq $ic) { throw "Icon null for $b" }
        $ic.Dispose()
    }
    $se = [CatKeyboard.Services.SoundEngine]::new()
    $se.SoundProfile = [CatKeyboard.Models.SoundProfileKind]::Clicky
    $se.Dispose()

    'Passed fresh save, legacy BOM load, V1->V2 migration, 5-breed shift, stats store, icons, and sound synthesis.'
}
finally {
    if (Test-Path $path) { [IO.File]::Delete($path) }
    if (Test-Path $statsPath) { [IO.File]::Delete($statsPath) }
}
