import Foundation

enum StartupManager {
    private static let label = AppInfo.bundleIdentifier

    private static var plistURL: URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/LaunchAgents", isDirectory: true)
            .appendingPathComponent("\(label).plist")
    }

    static func isAutoStartEnabled() -> Bool {
        FileManager.default.fileExists(atPath: plistURL.path)
    }

    @discardableResult
    static func setAutoStart(_ enabled: Bool) -> Bool {
        let fm = FileManager.default
        if !enabled {
            if fm.fileExists(atPath: plistURL.path) {
                do {
                    try fm.removeItem(at: plistURL)
                } catch {
                    return false
                }
            }
            return true
        }

        let execPath = Bundle.main.executablePath ?? CommandLine.arguments.first ?? ""
        guard !execPath.isEmpty else { return false }

        let dir = plistURL.deletingLastPathComponent()
        try? fm.createDirectory(at: dir, withIntermediateDirectories: true)

        let plist: [String: Any] = [
            "Label": label,
            "ProgramArguments": [execPath],
            "RunAtLoad": true,
            "KeepAlive": false
        ]
        do {
            let data = try PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0)
            try data.write(to: plistURL, options: .atomic)
            return true
        } catch {
            return false
        }
    }
}
