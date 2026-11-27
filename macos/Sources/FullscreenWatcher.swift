import AppKit
import CoreGraphics

enum FullscreenWatcher {
    static func isFullscreenAppOnScreen(of window: NSWindow?) -> Bool {
        guard let screen = window?.screen ?? NSScreen.main else { return false }
        let screenFrame = screen.frame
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
            if w >= screenFrame.width - 6 && h >= screenFrame.height - 6 {
                // Verify window center lies on same display bounds (CG coordinates have top-left origin on primary screen)
                let centerX = x + w * 0.5
                if centerX >= screenFrame.minX - 10 && centerX <= screenFrame.maxX + 10 {
                    return true
                }
            }
        }
        return false
    }
}
