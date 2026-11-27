import Foundation

enum AppInfo {
    static let version = "2.1.0"
    static let bundleIdentifier = "com.catkeyboard.app"
    static let githubOwner = "xjb1337"
    static let githubRepo = "cat-keyboard"
    static let macAssetName = "CatKeyboard-macOS.zip"

    static var releasesApiURL: URL {
        URL(string: "https://api.github.com/repos/\(githubOwner)/\(githubRepo)/releases/latest")!
    }

    static var releasesPageURL: URL {
        URL(string: "https://github.com/\(githubOwner)/\(githubRepo)/releases")!
    }
}
