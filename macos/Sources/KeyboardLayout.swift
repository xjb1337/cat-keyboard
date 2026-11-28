import Foundation
import Carbon.HIToolbox

enum PawSide {
    case left
    case right
    case either
}

final class KeyCapSpec {
    let keyCode: Int
    let label: String
    let x: Double
    let y: Double
    let width: Double
    let isModifier: Bool
    var isHeld: Bool = false
    var glow: Double = 0.0

    init(keyCode: Int, label: String, x: Double, y: Double, width: Double, isModifier: Bool = false) {
        self.keyCode = keyCode
        self.label = label
        self.x = x
        self.y = y
        self.width = width
        self.isModifier = isModifier
    }
}

final class FullKeyboardModel {
    static let totalUnitsX: Double = 15.0
    static let rowCount: Double = 6.0

    private(set) var keys: [KeyCapSpec] = []
    private var codeMap: [Int: KeyCapSpec] = [:]

    var hasActiveGlow: Bool {
        keys.contains { $0.isHeld || $0.glow > 0.01 }
    }

    init() {
        buildMacAnsiLayout()
    }

    private func addKey(_ code: Int, _ label: String, _ x: inout Double, _ row: Double, _ w: Double, mod: Bool = false) {
        let spec = KeyCapSpec(keyCode: code, label: label, x: x, y: row, width: w, isModifier: mod)
        keys.append(spec)
        if code >= 0 && codeMap[code] == nil {
            codeMap[code] = spec
        }
        x += w
    }

    private func buildMacAnsiLayout() {
        // Row 0: Esc + F1..F12 + Del
        var x = 0.0
        addKey(kVK_Escape, "Esc", &x, 0, 1.0, mod: true)
        x += 0.25
        let f1_4 = [(kVK_F1,"F1"),(kVK_F2,"F2"),(kVK_F3,"F3"),(kVK_F4,"F4")]
        for (c, l) in f1_4 { addKey(c, l, &x, 0, 0.92, mod: true) }
        x += 0.20
        let f5_8 = [(kVK_F5,"F5"),(kVK_F6,"F6"),(kVK_F7,"F7"),(kVK_F8,"F8")]
        for (c, l) in f5_8 { addKey(c, l, &x, 0, 0.92, mod: true) }
        x += 0.20
        let f9_12 = [(kVK_F9,"F9"),(kVK_F10,"F10"),(kVK_F11,"F11"),(kVK_F12,"F12")]
        for (c, l) in f9_12 { addKey(c, l, &x, 0, 0.92, mod: true) }
        x += 0.21
        addKey(kVK_ForwardDelete, "Del", &x, 0, 1.10, mod: true)

        // Row 1: Number row
        x = 0.0
        let row1 = [
            (kVK_ANSI_Grave,"`"),(kVK_ANSI_1,"1"),(kVK_ANSI_2,"2"),(kVK_ANSI_3,"3"),
            (kVK_ANSI_4,"4"),(kVK_ANSI_5,"5"),(kVK_ANSI_6,"6"),(kVK_ANSI_7,"7"),
            (kVK_ANSI_8,"8"),(kVK_ANSI_9,"9"),(kVK_ANSI_0,"0"),(kVK_ANSI_Minus,"-"),(kVK_ANSI_Equal,"=")
        ]
        for (c, l) in row1 { addKey(c, l, &x, 1, 1.0) }
        addKey(kVK_Delete, "⌫", &x, 1, 2.0, mod: true)

        // Row 2: QWERTY
        x = 0.0
        addKey(kVK_Tab, "Tab", &x, 2, 1.5, mod: true)
        let row2 = [
            (kVK_ANSI_Q,"Q"),(kVK_ANSI_W,"W"),(kVK_ANSI_E,"E"),(kVK_ANSI_R,"R"),(kVK_ANSI_T,"T"),
            (kVK_ANSI_Y,"Y"),(kVK_ANSI_U,"U"),(kVK_ANSI_I,"I"),(kVK_ANSI_O,"O"),(kVK_ANSI_P,"P"),
            (kVK_ANSI_LeftBracket,"["),(kVK_ANSI_RightBracket,"]")
        ]
        for (c, l) in row2 { addKey(c, l, &x, 2, 1.0) }
        addKey(kVK_ANSI_Backslash, "\\", &x, 2, 1.5)

        // Row 3: ASDF
        x = 0.0
        addKey(kVK_CapsLock, "Caps", &x, 3, 1.75, mod: true)
        let row3 = [
            (kVK_ANSI_A,"A"),(kVK_ANSI_S,"S"),(kVK_ANSI_D,"D"),(kVK_ANSI_F,"F"),(kVK_ANSI_G,"G"),
            (kVK_ANSI_H,"H"),(kVK_ANSI_J,"J"),(kVK_ANSI_K,"K"),(kVK_ANSI_L,"L"),
            (kVK_ANSI_Semicolon,";"),(kVK_ANSI_Quote,"'")
        ]
        for (c, l) in row3 { addKey(c, l, &x, 3, 1.0) }
        addKey(kVK_Return, "↩", &x, 3, 2.25, mod: true)

        // Row 4: ZXCV
        x = 0.0
        addKey(kVK_Shift, "⇧", &x, 4, 2.25, mod: true)
        let row4 = [
            (kVK_ANSI_Z,"Z"),(kVK_ANSI_X,"X"),(kVK_ANSI_C,"C"),(kVK_ANSI_V,"V"),
            (kVK_ANSI_B,"B"),(kVK_ANSI_N,"N"),(kVK_ANSI_M,"M"),
            (kVK_ANSI_Comma,","),(kVK_ANSI_Period,"."),(kVK_ANSI_Slash,"/")
        ]
        for (c, l) in row4 { addKey(c, l, &x, 4, 1.0) }
        addKey(kVK_RightShift, "⇧", &x, 4, 1.75, mod: true)
        addKey(kVK_UpArrow, "↑", &x, 4, 1.0, mod: true)

        // Row 5: Bottom modifiers + Space + Arrows
        x = 0.0
        addKey(kVK_Control, "⌃", &x, 5, 1.25, mod: true)
        addKey(kVK_Option, "⌥", &x, 5, 1.25, mod: true)
        addKey(kVK_Command, "⌘", &x, 5, 1.50, mod: true)
        addKey(kVK_Space, "Space", &x, 5, 6.0)
        addKey(kVK_RightCommand, "⌘", &x, 5, 1.0, mod: true)
        addKey(kVK_RightOption, "⌥", &x, 5, 1.0, mod: true)
        addKey(kVK_LeftArrow, "←", &x, 5, 1.0, mod: true)
        addKey(kVK_DownArrow, "↓", &x, 5, 1.0, mod: true)
        addKey(kVK_RightArrow, "→", &x, 5, 1.0, mod: true)
    }

    func findKey(_ keyCode: Int) -> KeyCapSpec? {
        codeMap[keyCode]
    }

    @discardableResult
    func onKeyDown(_ keyCode: Int) -> (normX: Double, normY: Double)? {
        guard let spec = codeMap[keyCode] else { return nil }
        spec.isHeld = true
        spec.glow = 1.0
        let nx = (spec.x + spec.width * 0.5) / FullKeyboardModel.totalUnitsX
        let ny = (spec.y + 0.5) / FullKeyboardModel.rowCount
        return (nx, ny)
    }

    func onKeyUp(_ keyCode: Int) {
        if let spec = codeMap[keyCode] {
            spec.isHeld = false
        }
    }

    func update(dt: Double) {
        let decay = dt * 4.8
        for k in keys {
            if k.isHeld {
                k.glow = 1.0
            } else if k.glow > 0 {
                k.glow = max(0.0, k.glow - decay)
            }
        }
    }
}

enum MacKeyFormatter {
    private static let leftKeys: Set<Int> = [
        kVK_Escape, kVK_F1, kVK_F2, kVK_F3, kVK_F4, kVK_F5,
        kVK_ANSI_Grave, kVK_ANSI_1, kVK_ANSI_2, kVK_ANSI_3, kVK_ANSI_4, kVK_ANSI_5, kVK_ANSI_6,
        kVK_Tab, kVK_ANSI_Q, kVK_ANSI_W, kVK_ANSI_E, kVK_ANSI_R, kVK_ANSI_T,
        kVK_CapsLock, kVK_ANSI_A, kVK_ANSI_S, kVK_ANSI_D, kVK_ANSI_F, kVK_ANSI_G,
        kVK_Shift, kVK_ANSI_Z, kVK_ANSI_X, kVK_ANSI_C, kVK_ANSI_V, kVK_ANSI_B,
        kVK_Control, kVK_Option, kVK_Command
    ]

    static func pawSide(for keyCode: Int) -> PawSide {
        if keyCode == kVK_Space { return .either }
        return leftKeys.contains(keyCode) ? .left : .right
    }

    static func isModifierKeyCode(_ keyCode: Int) -> Bool {
        switch keyCode {
        case kVK_Shift, kVK_RightShift,
             kVK_Control, kVK_RightControl,
             kVK_Option, kVK_RightOption,
             kVK_Command, kVK_RightCommand,
             kVK_CapsLock, kVK_Function:
            return true
        default:
            return false
        }
    }

    static func isFunctionKeyCode(_ keyCode: Int) -> Bool {
        switch keyCode {
        case kVK_F1, kVK_F2, kVK_F3, kVK_F4, kVK_F5, kVK_F6,
             kVK_F7, kVK_F8, kVK_F9, kVK_F10, kVK_F11, kVK_F12:
            return true
        default:
            return false
        }
    }

    static func keyLabel(for keyCode: Int, model: FullKeyboardModel) -> String {
        if let spec = model.findKey(keyCode) {
            return spec.label
        }
        return "Key"
    }

    static func formatShortcut(keyCode: Int, flags: CGEventFlags, model: FullKeyboardModel) -> (text: String, isShortcut: Bool) {
        var parts: [String] = []
        if flags.contains(.maskControl) { parts.append("⌃") }
        if flags.contains(.maskAlternate) { parts.append("⌥") }
        if flags.contains(.maskShift) { parts.append("⇧") }
        if flags.contains(.maskCommand) { parts.append("⌘") }

        let base = keyLabel(for: keyCode, model: model)
        let hasShortcutMod = flags.contains(.maskCommand) || flags.contains(.maskControl) || flags.contains(.maskAlternate)
        if parts.isEmpty {
            return (base, false)
        }
        return (parts.joined() + " " + base, hasShortcutMod)
    }
}
