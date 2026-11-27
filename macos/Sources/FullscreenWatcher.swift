import AppKit
import CoreGraphics

enum FullscreenWatcher {
    static func isFullscreenAppOnScreen(of window: NSWindow?) -> Bool {
        guard let screen = window?.screen ?? NSScreen.main,
              let number = screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber else { return false }
        let screenFrame = CGDisplayBounds(number.uint32Value)
        guard !screenFrame.isEmpty else { return false }
        let myPid = ProcessInfo.processInfo.processIdentifier

        let options: CGWindowListOption = [.optionOnScreenOnly, .excludeDesktopElements]
        guard let list = CGWindowListCopyWindowInfo(options, kCGNullWindowID) as? [[String: Any]] else {
            return false
        }

        for info in list {
            guard let layer = info[kCGWindowLayer as String] as? Int, layer == 0 else { continue }
            guard let pid = info[kCGWindowOwnerPID as String] as? pid_t, pid != myPid else { continue }
            if let owner = info[kCGWindowOwnerName as String] as? String {
                if owner == "Window Server" || owner == "Dock" || owner == "Finder" || owner == "SystemUIServer" {
                    continue
                }
            }
            guard let boundsDict = info[kCGWindowBounds as String] as? [String: CGFloat],
                  let w = boundsDict["Width"], let h = boundsDict["Height"],
                  let x = boundsDict["X"], let y = boundsDict["Y"] else {
                continue
            }
            let bounds = CGRect(x: x, y: y, width: w, height: h)
            if coversDisplay(windowBounds: bounds, displayBounds: screenFrame) { return true }
        }
        return false
    }

    static func coversDisplay(windowBounds: CGRect, displayBounds: CGRect) -> Bool {
        windowBounds.contains(displayBounds.insetBy(dx: 3, dy: 3))
    }
}
