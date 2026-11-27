import AppKit

struct CatPalette {
    var furBase: NSColor
    var furLight: NSColor
    var furShadow: NSColor
    var furRim: NSColor
    var earOuter: NSColor
    var earOuterRight: NSColor
    var innerEar: NSColor
    var maskCenter: NSColor
    var maskEdge: NSColor
    var outline: NSColor
    var eyeTop: NSColor
    var eyeBottom: NSColor
    var eyePupil: NSColor
    var nose: NSColor
    var cheekBlush: NSColor
    var pawBase: NSColor
    var pawPad: NSColor

    var deskTop: NSColor
    var deskBottom: NSColor
    var deskEdge: NSColor
    var kbBody: NSColor
    var kbBodyDark: NSColor
    var kbRim: NSColor
    var keyCap: NSColor
    var keyCapMod: NSColor
    var keyCapBorder: NSColor
    var keyLegend: NSColor
    var keyCapLit: NSColor
    var keyCapLitGlow: NSColor
    var keyLegendLit: NSColor
    var mouseBody: NSColor
    var mouseBorder: NSColor
    var mouseLit: NSColor

    var bubbleBg: NSColor
    var bubbleBorder: NSColor
    var bubbleText: NSColor
    var bubblePrivacyBg: NSColor
    var bubblePrivacyBorder: NSColor
    var bubbleShiftBg: NSColor
    var bubbleShiftBorder: NSColor
    var bubbleReminderBg: NSColor
    var bubbleReminderBorder: NSColor
    var accentSpark: NSColor

    private static func rgb(_ r: Int, _ g: Int, _ b: Int, _ a: CGFloat = 1.0) -> NSColor {
        NSColor(srgbRed: CGFloat(r) / 255.0, green: CGFloat(g) / 255.0, blue: CGFloat(b) / 255.0, alpha: a)
    }

    static func forVariant(_ variant: CatVariant, keyboardTheme: KeyboardThemeKind = .auto) -> CatPalette {
        var pal = basePalette(for: variant)
        pal = applyKeyboardTheme(pal, theme: keyboardTheme)
        return pal
    }

    private static func basePalette(for variant: CatVariant) -> CatPalette {
        switch variant {
        case .white:
            return CatPalette(
                furBase: rgb(247, 237, 222), furLight: rgb(255, 250, 242), furShadow: rgb(225, 206, 184),
                furRim: rgb(255, 252, 246), earOuter: rgb(74, 52, 44), earOuterRight: rgb(74, 52, 44),
                innerEar: rgb(216, 152, 150), maskCenter: rgb(74, 52, 44, 0.90), maskEdge: rgb(120, 90, 72, 0.0),
                outline: rgb(64, 46, 40), eyeTop: rgb(88, 188, 252), eyeBottom: rgb(32, 108, 210),
                eyePupil: rgb(22, 26, 42), nose: rgb(58, 40, 36), cheekBlush: rgb(246, 166, 168, 0.45),
                pawBase: rgb(92, 66, 56), pawPad: rgb(226, 156, 158),
                deskTop: rgb(255, 249, 242), deskBottom: rgb(241, 229, 214), deskEdge: rgb(198, 174, 152),
                kbBody: rgb(244, 236, 228), kbBodyDark: rgb(222, 208, 196), kbRim: rgb(164, 142, 126),
                keyCap: rgb(255, 253, 249), keyCapMod: rgb(236, 226, 216), keyCapBorder: rgb(192, 175, 160),
                keyLegend: rgb(92, 74, 62), keyCapLit: rgb(255, 198, 128), keyCapLitGlow: rgb(255, 174, 86),
                keyLegendLit: rgb(72, 44, 24), mouseBody: rgb(252, 246, 238), mouseBorder: rgb(164, 142, 126),
                mouseLit: rgb(255, 198, 128),
                bubbleBg: rgb(255, 253, 248, 0.96), bubbleBorder: rgb(118, 92, 76), bubbleText: rgb(58, 44, 38),
                bubblePrivacyBg: rgb(255, 242, 244, 0.96), bubblePrivacyBorder: rgb(206, 98, 118),
                bubbleShiftBg: rgb(255, 248, 232, 0.97), bubbleShiftBorder: rgb(214, 150, 62),
                bubbleReminderBg: rgb(255, 247, 238, 0.97), bubbleReminderBorder: rgb(204, 120, 92),
                accentSpark: rgb(255, 176, 84)
            )
        case .black:
            return CatPalette(
                furBase: rgb(124, 136, 156), furLight: rgb(156, 168, 188), furShadow: rgb(90, 102, 122),
                furRim: rgb(224, 232, 246, 0.80), earOuter: rgb(112, 124, 144), earOuterRight: rgb(112, 124, 144),
                innerEar: rgb(196, 158, 168), maskCenter: rgb(0, 0, 0, 0.0), maskEdge: rgb(0, 0, 0, 0.0),
                outline: rgb(42, 48, 64), eyeTop: rgb(255, 212, 84), eyeBottom: rgb(216, 128, 22),
                eyePupil: rgb(24, 22, 32), nose: rgb(68, 74, 92), cheekBlush: rgb(238, 152, 166, 0.35),
                pawBase: rgb(120, 132, 152), pawPad: rgb(164, 126, 140),
                deskTop: rgb(58, 66, 88), deskBottom: rgb(40, 46, 64), deskEdge: rgb(104, 118, 150),
                kbBody: rgb(44, 50, 68), kbBodyDark: rgb(30, 35, 50), kbRim: rgb(94, 108, 138),
                keyCap: rgb(68, 76, 100), keyCapMod: rgb(54, 62, 84), keyCapBorder: rgb(98, 110, 140),
                keyLegend: rgb(218, 226, 244), keyCapLit: rgb(255, 204, 104), keyCapLitGlow: rgb(255, 178, 68),
                keyLegendLit: rgb(44, 32, 18), mouseBody: rgb(62, 70, 94), mouseBorder: rgb(108, 122, 154),
                mouseLit: rgb(255, 204, 104),
                bubbleBg: rgb(42, 48, 66, 0.96), bubbleBorder: rgb(138, 156, 194), bubbleText: rgb(242, 246, 255),
                bubblePrivacyBg: rgb(74, 42, 56, 0.96), bubblePrivacyBorder: rgb(236, 122, 146),
                bubbleShiftBg: rgb(48, 56, 82, 0.97), bubbleShiftBorder: rgb(248, 198, 98),
                bubbleReminderBg: rgb(54, 48, 44, 0.97), bubbleReminderBorder: rgb(224, 146, 116),
                accentSpark: rgb(255, 206, 98)
            )
        case .orange:
            var p = basePalette(for: .white)
            p.furBase = rgb(244, 164, 82)
            p.furLight = rgb(255, 204, 134)
            p.furShadow = rgb(212, 124, 48)
            p.earOuter = rgb(226, 134, 54)
            p.earOuterRight = rgb(226, 134, 54)
            p.innerEar = rgb(250, 182, 178)
            p.outline = rgb(88, 52, 28)
            p.eyeTop = rgb(142, 206, 104)
            p.eyeBottom = rgb(78, 148, 56)
            p.nose = rgb(232, 134, 128)
            p.pawBase = rgb(255, 242, 224)
            p.pawPad = rgb(246, 166, 168)
            return p
        case .tuxedo:
            var p = basePalette(for: .black)
            p.furBase = rgb(44, 48, 58)
            p.furLight = rgb(68, 74, 88)
            p.furShadow = rgb(28, 30, 38)
            p.furRim = rgb(228, 234, 246, 0.85)
            p.earOuter = rgb(38, 42, 52)
            p.earOuterRight = rgb(38, 42, 52)
            p.innerEar = rgb(228, 164, 174)
            p.outline = rgb(20, 22, 30)
            p.eyeTop = rgb(134, 226, 152)
            p.eyeBottom = rgb(62, 168, 96)
            p.nose = rgb(236, 156, 168)
            p.pawBase = rgb(250, 250, 252)
            p.pawPad = rgb(242, 162, 174)
            return p
        case .calico:
            var p = basePalette(for: .white)
            p.furBase = rgb(253, 249, 243)
            p.furLight = rgb(255, 254, 251)
            p.furShadow = rgb(230, 218, 204)
            p.earOuter = rgb(236, 140, 64)
            p.earOuterRight = rgb(54, 52, 60)
            p.innerEar = rgb(246, 176, 180)
            p.outline = rgb(62, 48, 42)
            p.eyeTop = rgb(252, 202, 82)
            p.eyeBottom = rgb(198, 124, 34)
            p.nose = rgb(238, 146, 150)
            p.pawBase = rgb(255, 251, 246)
            p.pawPad = rgb(244, 164, 172)
            return p
        }
    }

    static func applyKeyboardTheme(_ p: CatPalette, theme: KeyboardThemeKind) -> CatPalette {
        var pal = p
        switch theme {
        case .auto:
            return pal
        case .warmCream:
            pal.deskTop = rgb(255, 249, 242); pal.deskBottom = rgb(241, 229, 214); pal.deskEdge = rgb(198, 174, 152)
            pal.kbBody = rgb(244, 236, 228); pal.kbBodyDark = rgb(222, 208, 196); pal.kbRim = rgb(164, 142, 126)
            pal.keyCap = rgb(255, 253, 249); pal.keyCapMod = rgb(236, 226, 216); pal.keyCapBorder = rgb(192, 175, 160)
            pal.keyLegend = rgb(92, 74, 62); pal.keyCapLit = rgb(255, 198, 128); pal.keyCapLitGlow = rgb(255, 174, 86)
            pal.keyLegendLit = rgb(72, 44, 24); pal.mouseBody = rgb(252, 246, 238); pal.mouseBorder = rgb(164, 142, 126)
            pal.mouseLit = rgb(255, 198, 128); pal.accentSpark = rgb(255, 176, 84)
        case .nightAmber:
            pal.deskTop = rgb(58, 66, 88); pal.deskBottom = rgb(40, 46, 64); pal.deskEdge = rgb(104, 118, 150)
            pal.kbBody = rgb(44, 50, 68); pal.kbBodyDark = rgb(30, 35, 50); pal.kbRim = rgb(94, 108, 138)
            pal.keyCap = rgb(68, 76, 100); pal.keyCapMod = rgb(54, 62, 84); pal.keyCapBorder = rgb(98, 110, 140)
            pal.keyLegend = rgb(218, 226, 244); pal.keyCapLit = rgb(255, 204, 104); pal.keyCapLitGlow = rgb(255, 178, 68)
            pal.keyLegendLit = rgb(44, 32, 18); pal.mouseBody = rgb(62, 70, 94); pal.mouseBorder = rgb(108, 122, 154)
            pal.mouseLit = rgb(255, 204, 104); pal.accentSpark = rgb(255, 206, 98)
        case .sakuraPink:
            pal.deskTop = rgb(255, 244, 247); pal.deskBottom = rgb(246, 226, 233); pal.deskEdge = rgb(214, 168, 182)
            pal.kbBody = rgb(252, 236, 241); pal.kbBodyDark = rgb(236, 210, 219); pal.kbRim = rgb(196, 148, 164)
            pal.keyCap = rgb(255, 251, 252); pal.keyCapMod = rgb(248, 222, 231); pal.keyCapBorder = rgb(220, 178, 192)
            pal.keyLegend = rgb(124, 72, 92); pal.keyCapLit = rgb(255, 156, 186); pal.keyCapLitGlow = rgb(246, 122, 160)
            pal.keyLegendLit = rgb(88, 32, 52); pal.mouseBody = rgb(255, 246, 249); pal.mouseBorder = rgb(196, 148, 164)
            pal.mouseLit = rgb(255, 156, 186); pal.accentSpark = rgb(246, 134, 172)
        case .matchaGreen:
            pal.deskTop = rgb(244, 249, 241); pal.deskBottom = rgb(226, 236, 220); pal.deskEdge = rgb(164, 186, 154)
            pal.kbBody = rgb(235, 243, 230); pal.kbBodyDark = rgb(212, 224, 204); pal.kbRim = rgb(138, 164, 126)
            pal.keyCap = rgb(250, 253, 248); pal.keyCapMod = rgb(220, 234, 212); pal.keyCapBorder = rgb(174, 194, 164)
            pal.keyLegend = rgb(62, 88, 56); pal.keyCapLit = rgb(154, 212, 132); pal.keyCapLitGlow = rgb(122, 192, 98)
            pal.keyLegendLit = rgb(32, 58, 28); pal.mouseBody = rgb(246, 251, 243); pal.mouseBorder = rgb(138, 164, 126)
            pal.mouseLit = rgb(154, 212, 132); pal.accentSpark = rgb(128, 198, 108)
        case .cyberDark:
            pal.deskTop = rgb(34, 38, 54); pal.deskBottom = rgb(22, 25, 38); pal.deskEdge = rgb(82, 104, 148)
            pal.kbBody = rgb(28, 32, 48); pal.kbBodyDark = rgb(18, 20, 32); pal.kbRim = rgb(78, 114, 168)
            pal.keyCap = rgb(44, 50, 72); pal.keyCapMod = rgb(36, 40, 60); pal.keyCapBorder = rgb(72, 96, 138)
            pal.keyLegend = rgb(166, 234, 255); pal.keyCapLit = rgb(86, 228, 255); pal.keyCapLitGlow = rgb(52, 196, 255)
            pal.keyLegendLit = rgb(16, 36, 52); pal.mouseBody = rgb(40, 46, 66); pal.mouseBorder = rgb(82, 128, 178)
            pal.mouseLit = rgb(86, 228, 255); pal.accentSpark = rgb(92, 230, 255)
        }
        return pal
    }
}
