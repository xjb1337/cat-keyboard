# Run with Windows PowerShell after build.ps1.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom((Join-Path $root 'dist\CatKeyboard.exe'))
$type = [CatKeyboard.Models.AppSettings]
$load = $type.GetMethod('LoadFromFile', [Reflection.BindingFlags]'Static,NonPublic')
$save = $type.GetMethod('SaveToFile', [Reflection.BindingFlags]'Instance,NonPublic')
$path = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())

function Assert-RoundTrip {
    param($Expected)
    $actual = $load.Invoke($null, @($path.psobject.BaseObject))
    foreach ($property in 'Scale','WindowLeft','ShowBubbles','IsLockedClickThrough','PrivacyMaskStyle') {
        if ($actual.$property -ne $Expected.$property) { throw "Round-trip failed for $property" }
    }
}

try {
    $settings = [CatKeyboard.Models.AppSettings]::new()
    $settings.Scale = 1.65
    $settings.WindowLeft = -123
    $settings.ShowBubbles = $false
    $settings.IsLockedClickThrough = $true
    $settings.PrivacyMaskStyle = [CatKeyboard.Models.PrivacyMaskStyle]::HideCompletely
    $save.Invoke($settings, @($path.psobject.BaseObject))
    Assert-RoundTrip $settings

    $json = [IO.File]::ReadAllText($path)
    [IO.File]::WriteAllText($path, $json, [Text.UTF8Encoding]::new($true))
    Assert-RoundTrip $settings

    $settings.Scale = 0.65
    $save.Invoke($settings, @($path.psobject.BaseObject))
    Assert-RoundTrip $settings
    if ([IO.File]::ReadAllBytes($path)[0] -ne 0x7B) { throw 'Unexpected file prefix' }
    'Passed fresh save, legacy BOM load, and replacement save.'
}
finally {
    [IO.File]::Delete($path)
}
