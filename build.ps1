$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$DistDir = Join-Path $Root "dist"
$AssetsDir = Join-Path $Root "assets"
$OutExe = Join-Path $DistDir "CatKeyboard.exe"
$IconPath = Join-Path $AssetsDir "cat.ico"
$ManifestPath = Join-Path $Root "app.manifest"

New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
New-Item -ItemType Directory -Force -Path $AssetsDir | Out-Null

# Generate cute illustrated Siamese cat icon for the executable
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap 64, 64
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$furBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(245, 233, 216))
$earBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(74, 52, 44))
$innerBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(216, 152, 150))
$outPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(64, 46, 40)), 3.8
$outPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

$leftEar = @((New-Object System.Drawing.Point 10,28), (New-Object System.Drawing.Point 14,6), (New-Object System.Drawing.Point 30,18))
$rightEar = @((New-Object System.Drawing.Point 54,28), (New-Object System.Drawing.Point 50,6), (New-Object System.Drawing.Point 34,18))
$g.FillPolygon($earBrush, $leftEar)
$g.DrawPolygon($outPen, $leftEar)
$g.FillPolygon($earBrush, $rightEar)
$g.DrawPolygon($outPen, $rightEar)

$leftIn = @((New-Object System.Drawing.Point 16,24), (New-Object System.Drawing.Point 18,12), (New-Object System.Drawing.Point 26,20))
$rightIn = @((New-Object System.Drawing.Point 48,24), (New-Object System.Drawing.Point 46,12), (New-Object System.Drawing.Point 38,20))
$g.FillPolygon($innerBrush, $leftIn)
$g.FillPolygon($innerBrush, $rightIn)

$g.FillEllipse($furBrush, 8, 16, 48, 42)
$g.DrawEllipse($outPen, 8, 16, 48, 42)

# Seal-point dark chocolate mask
$maskBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(215, 76, 52, 42))
$g.FillEllipse($maskBrush, 16, 26, 32, 23)

# Vivid sapphire eyes
$eyeBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(62, 156, 238))
$pupilBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(22, 26, 42))
$g.FillEllipse($eyeBrush, 18, 29, 9, 10)
$g.FillEllipse($eyeBrush, 37, 29, 9, 10)
$g.FillEllipse($pupilBrush, 21, 31, 4, 6)
$g.FillEllipse($pupilBrush, 40, 31, 4, 6)
$g.FillEllipse([System.Drawing.Brushes]::White, 20, 30, 3, 3)
$g.FillEllipse([System.Drawing.Brushes]::White, 39, 30, 3, 3)

$mouthPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(236, 218, 200)), 2.8
$mouthPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$mouthPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$g.DrawArc($mouthPen, 25, 39, 7, 6, 10, 160)
$g.DrawArc($mouthPen, 32, 39, 7, 6, 10, 160)

$g.Dispose()
$hIcon = $bmp.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($hIcon)
$fs = New-Object System.IO.FileStream $IconPath, ([System.IO.FileMode]::Create)
$icon.Save($fs)
$fs.Close()
$icon.Dispose()
$bmp.Dispose()

# Locate .NET Framework 4.x csc.exe and WPF assemblies
$FxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$Csc = Join-Path $FxDir "csc.exe"
$WpfDir = Join-Path $FxDir "WPF"

if (-not (Test-Path $Csc)) {
    throw "csc.exe not found at $Csc"
}

$Sources = Get-ChildItem -Path (Join-Path $Root "src") -Recurse -Filter "*.cs" | ForEach-Object { $_.FullName }

$ArgsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/utf8output",
    "/win32manifest:$ManifestPath",
    "/win32icon:$IconPath",
    "/out:$OutExe",
    "/r:$WpfDir\PresentationFramework.dll",
    "/r:$WpfDir\PresentationCore.dll",
    "/r:$WpfDir\WindowsBase.dll",
    "/r:$WpfDir\UIAutomationClient.dll",
    "/r:$WpfDir\UIAutomationTypes.dll",
    "/r:$FxDir\System.Xaml.dll",
    "/r:$FxDir\System.Windows.Forms.dll",
    "/r:$FxDir\System.Drawing.dll",
    "/r:$FxDir\System.Runtime.Serialization.dll",
    "/r:$FxDir\System.Core.dll"
) + $Sources

Write-Host "Compiling CatKeyboard.exe..."
& $Csc @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$sizeKB = [Math]::Round((Get-Item $OutExe).Length / 1024.0, 1)
Write-Host "Build succeeded: $OutExe ($sizeKB KB)"
