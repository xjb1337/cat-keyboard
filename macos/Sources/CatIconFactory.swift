import AppKit

enum CatIconFactory {
    static func createStatusIcon(for variant: CatVariant, size: CGFloat = 18.0) -> NSImage {
        let pal = CatPalette.forVariant(variant)
        let img = NSImage(size: NSSize(width: size, height: size))
        img.lockFocus()
        defer { img.unlockFocus() }

        guard let ctx = NSGraphicsContext.current?.cgContext else { return img }
        ctx.setShouldAntialias(true)
        let s = size / 32.0

        // Ears (AppKit standard y-up coordinates inside NSImage lockFocus)
        let leftEar = NSBezierPath()
        leftEar.move(to: NSPoint(x: 5 * s, y: 18 * s))
        leftEar.line(to: NSPoint(x: 7 * s, y: 30 * s))
        leftEar.line(to: NSPoint(x: 15 * s, y: 23 * s))
        leftEar.close()
        pal.earOuter.setFill()
        leftEar.fill()
        pal.outline.setStroke()
        leftEar.lineWidth = max(1.0, 1.8 * s)
        leftEar.stroke()

        let rightEar = NSBezierPath()
        rightEar.move(to: NSPoint(x: 27 * s, y: 18 * s))
        rightEar.line(to: NSPoint(x: 25 * s, y: 30 * s))
        rightEar.line(to: NSPoint(x: 17 * s, y: 23 * s))
        rightEar.close()
        pal.earOuterRight.setFill()
        rightEar.fill()
        pal.outline.setStroke()
        rightEar.lineWidth = max(1.0, 1.8 * s)
        rightEar.stroke()

        // Head
        let headRect = NSRect(x: 4 * s, y: 3 * s, width: 24 * s, height: 21 * s)
        let head = NSBezierPath(ovalIn: headRect)
        pal.furBase.setFill()
        head.fill()
        pal.outline.setStroke()
        head.lineWidth = max(1.0, 1.8 * s)
        head.stroke()

        // Breed face mark
        if variant == .white {
            pal.maskCenter.setFill()
            NSBezierPath(ovalIn: NSRect(x: 8.5 * s, y: 7.5 * s, width: 15 * s, height: 11 * s)).fill()
        } else if variant == .tuxedo {
            NSColor.white.setFill()
            NSBezierPath(ovalIn: NSRect(x: 10.5 * s, y: 4.5 * s, width: 11 * s, height: 8 * s)).fill()
        }

        // Eyes
        pal.eyeTop.setFill()
        NSBezierPath(ovalIn: NSRect(x: 9.2 * s, y: 12 * s, width: 4.4 * s, height: 4.8 * s)).fill()
        NSBezierPath(ovalIn: NSRect(x: 18.4 * s, y: 12 * s, width: 4.4 * s, height: 4.8 * s)).fill()

        pal.eyePupil.setFill()
        NSBezierPath(ovalIn: NSRect(x: 10.6 * s, y: 13 * s, width: 2.0 * s, height: 2.8 * s)).fill()
        NSBezierPath(ovalIn: NSRect(x: 19.8 * s, y: 13 * s, width: 2.0 * s, height: 2.8 * s)).fill()

        img.isTemplate = false
        return img
    }
}
