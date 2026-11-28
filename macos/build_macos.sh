#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"
REPO_DIR="$(cd "$ROOT_DIR/.." && pwd)"
SRC_DIR="$ROOT_DIR/Sources"
BUILD_DIR="$ROOT_DIR/.build"
DIST_DIR="$REPO_DIR/dist"
APP_BUNDLE="$DIST_DIR/CatKeyboard.app"
ZIP_OUT="$DIST_DIR/CatKeyboard-macOS.zip"
VERSION="2.3.0"

rm -rf "$BUILD_DIR" "$APP_BUNDLE" "$ZIP_OUT"
mkdir -p "$BUILD_DIR" "$DIST_DIR"

SOURCES=("$SRC_DIR"/*.swift)

echo "Compiling CatKeyboard for arm64..."
swiftc -swift-version 5 -O -target arm64-apple-macos12.0 \
  -framework AppKit -framework CoreGraphics -framework Carbon -framework AVFoundation \
  "${SOURCES[@]}" -o "$BUILD_DIR/CatKeyboard-arm64"

echo "Compiling CatKeyboard for x86_64..."
swiftc -swift-version 5 -O -target x86_64-apple-macos12.0 \
  -framework AppKit -framework CoreGraphics -framework Carbon -framework AVFoundation \
  "${SOURCES[@]}" -o "$BUILD_DIR/CatKeyboard-x86_64"

echo "Creating Universal Binary..."
lipo -create -output "$BUILD_DIR/CatKeyboard" \
  "$BUILD_DIR/CatKeyboard-arm64" \
  "$BUILD_DIR/CatKeyboard-x86_64"

echo "Generating vector AppIcon.icns..."
ICONSET_DIR="$BUILD_DIR/AppIcon.iconset"
mkdir -p "$ICONSET_DIR"
cat > "$BUILD_DIR/gen_icon.swift" << 'EOF'
import AppKit

let outDir = CommandLine.arguments[1]
let sizes: [(String, CGFloat)] = [
    ("icon_16x16.png", 16), ("icon_16x16@2x.png", 32),
    ("icon_32x32.png", 32), ("icon_32x32@2x.png", 64),
    ("icon_128x128.png", 128), ("icon_128x128@2x.png", 256),
    ("icon_256x256.png", 256), ("icon_256x256@2x.png", 512),
    ("icon_512x512.png", 512), ("icon_512x512@2x.png", 1024)
]

func rgb(_ r: Int, _ g: Int, _ b: Int, _ a: CGFloat = 1) -> NSColor {
    NSColor(srgbRed: CGFloat(r)/255, green: CGFloat(g)/255, blue: CGFloat(b)/255, alpha: a)
}

for (name, px) in sizes {
    let rep = NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: Int(px), pixelsHigh: Int(px),
        bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
        colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
    )!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    let s = px / 64.0

    // Rounded warm card backdrop
    let bg = NSBezierPath(roundedRect: NSRect(x: 4*s, y: 4*s, width: 56*s, height: 56*s), xRadius: 14*s, yRadius: 14*s)
    rgb(250, 245, 236).setFill(); bg.fill()
    rgb(218, 198, 178).setStroke(); bg.lineWidth = max(1, 2*s); bg.stroke()

    // Ears
    let le = NSBezierPath()
    le.move(to: NSPoint(x: 14*s, y: 34*s)); le.line(to: NSPoint(x: 17*s, y: 54*s)); le.line(to: NSPoint(x: 30*s, y: 44*s)); le.close()
    rgb(74, 52, 44).setFill(); le.fill()
    let re = NSBezierPath()
    re.move(to: NSPoint(x: 50*s, y: 34*s)); re.line(to: NSPoint(x: 47*s, y: 54*s)); re.line(to: NSPoint(x: 34*s, y: 44*s)); re.close()
    rgb(74, 52, 44).setFill(); re.fill()

    // Head
    let head = NSBezierPath(ovalIn: NSRect(x: 12*s, y: 12*s, width: 40*s, height: 35*s))
    rgb(245, 233, 216).setFill(); head.fill()
    rgb(64, 46, 40).setStroke(); head.lineWidth = max(1, 2.6*s); head.stroke()

    // Siamese mask & sapphire eyes
    rgb(76, 52, 42, 0.85).setFill()
    NSBezierPath(ovalIn: NSRect(x: 19*s, y: 18*s, width: 26*s, height: 19*s)).fill()
    rgb(62, 156, 238).setFill()
    NSBezierPath(ovalIn: NSRect(x: 20*s, y: 24*s, width: 8*s, height: 8.5*s)).fill()
    NSBezierPath(ovalIn: NSRect(x: 36*s, y: 24*s, width: 8*s, height: 8.5*s)).fill()
    rgb(22, 26, 42).setFill()
    NSBezierPath(ovalIn: NSRect(x: 22.5*s, y: 25.5*s, width: 3.5*s, height: 5*s)).fill()
    NSBezierPath(ovalIn: NSRect(x: 38.5*s, y: 25.5*s, width: 3.5*s, height: 5*s)).fill()
    NSColor.white.setFill()
    NSBezierPath(ovalIn: NSRect(x: 21.5*s, y: 28.5*s, width: 2.5*s, height: 2.5*s)).fill()
    NSBezierPath(ovalIn: NSRect(x: 37.5*s, y: 28.5*s, width: 2.5*s, height: 2.5*s)).fill()

    NSGraphicsContext.restoreGraphicsState()
    let data = rep.representation(using: .png, properties: [:])!
    try data.write(to: URL(fileURLWithPath: "\(outDir)/\(name)"))
}
EOF
swift "$BUILD_DIR/gen_icon.swift" "$ICONSET_DIR"
iconutil -c icns "$ICONSET_DIR" -o "$BUILD_DIR/AppIcon.icns"

echo "Assembling CatKeyboard.app..."
mkdir -p "$APP_BUNDLE/Contents/MacOS" "$APP_BUNDLE/Contents/Resources"
cp "$BUILD_DIR/CatKeyboard" "$APP_BUNDLE/Contents/MacOS/CatKeyboard"
chmod +x "$APP_BUNDLE/Contents/MacOS/CatKeyboard"
cp "$BUILD_DIR/AppIcon.icns" "$APP_BUNDLE/Contents/Resources/AppIcon.icns"
cp "$ROOT_DIR/Resources/apply-update.sh" "$APP_BUNDLE/Contents/Resources/apply-update.sh"

cat > "$APP_BUNDLE/Contents/Info.plist" << EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleDevelopmentRegion</key>
    <string>zh_CN</string>
    <key>CFBundleExecutable</key>
    <string>CatKeyboard</string>
    <key>CFBundleIconFile</key>
    <string>AppIcon</string>
    <key>CFBundleIdentifier</key>
    <string>com.catkeyboard.app</string>
    <key>CFBundleInfoDictionaryVersion</key>
    <string>6.0</string>
    <key>CFBundleName</key>
    <string>CatKeyboard</string>
    <key>CFBundleDisplayName</key>
    <string>猫猫敲键盘</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleShortVersionString</key>
    <string>${VERSION}</string>
    <key>CFBundleVersion</key>
    <string>${VERSION}</string>
    <key>LSMinimumSystemVersion</key>
    <string>12.0</string>
    <key>LSUIElement</key>
    <true/>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
EOF

codesign --force --deep --sign - "$APP_BUNDLE" || true
ditto -c -k --sequesterRsrc --keepParent "$APP_BUNDLE" "$ZIP_OUT"
rm -rf "$BUILD_DIR"

echo "Build succeeded: $APP_BUNDLE"
echo "Archive ready: $ZIP_OUT ($(du -h "$ZIP_OUT" | awk '{print $1}'))"
