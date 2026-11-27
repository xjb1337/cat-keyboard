import Foundation
import AppKit

struct UpdateReleaseInfo {
    var tagName: String = ""
    var version: String = ""
    var title: String = ""
    var releaseNotes: String = ""
    var htmlURL: URL = AppInfo.releasesPageURL
    var downloadURL: URL? = nil
    var assetSize: Int64 = 0
    var hasUpdate: Bool = false
    var errorMessage: String? = nil
}

enum UpdateService {
    private struct GitHubReleaseDTO: Decodable {
        let tag_name: String
        let name: String?
        let body: String?
        let html_url: String?
        let assets: [GitHubAssetDTO]?
    }

    private struct GitHubAssetDTO: Decodable {
        let name: String
        let browser_download_url: String
        let size: Int64
    }

    static func normalizeVersion(_ raw: String) -> String {
        var s = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if s.lowercased().hasPrefix("v") {
            s.removeFirst()
        }
        if let idx = s.firstIndex(of: "-") { s = String(s[..<idx]) }
        if let idx = s.firstIndex(of: "+") { s = String(s[..<idx]) }
        return s.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    static func compareVersions(_ left: String, _ right: String) -> Int {
        let a = normalizeVersion(left).split(separator: ".").map { Int($0) ?? 0 }
        let b = normalizeVersion(right).split(separator: ".").map { Int($0) ?? 0 }
        let n = max(3, max(a.count, b.count))
        for i in 0..<n {
            let va = i < a.count ? a[i] : 0
            let vb = i < b.count ? b[i] : 0
            if va != vb { return va < vb ? -1 : 1 }
        }
        return 0
    }

    static func checkForUpdates(completion: @escaping (UpdateReleaseInfo) -> Void) {
        var req = URLRequest(url: AppInfo.releasesApiURL, timeoutInterval: 12)
        req.setValue("CatKeyboard-macOS/\(AppInfo.version)", forHTTPHeaderField: "User-Agent")
        req.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")

        URLSession.shared.dataTask(with: req) { data, response, error in
            if let error = error {
                var info = UpdateReleaseInfo()
                info.errorMessage = "连接 GitHub 失败：\(error.localizedDescription)"
                DispatchQueue.main.async { completion(info) }
                return
            }
            if let http = response as? HTTPURLResponse, http.statusCode >= 400 {
                var info = UpdateReleaseInfo()
                if http.statusCode == 403 {
                    info.errorMessage = "GitHub API 频率受限，请稍后再试"
                } else {
                    info.errorMessage = "GitHub 返回状态码 \(http.statusCode)"
                }
                DispatchQueue.main.async { completion(info) }
                return
            }
            guard let data = data,
                  let dto = try? JSONDecoder().decode(GitHubReleaseDTO.self, from: data) else {
                var info = UpdateReleaseInfo()
                info.errorMessage = "无法解析 GitHub Release 数据"
                DispatchQueue.main.async { completion(info) }
                return
            }

            let latestVer = normalizeVersion(dto.tag_name)
            let assets = dto.assets ?? []
            let matched = assets.first(where: { $0.name.lowercased() == AppInfo.macAssetName.lowercased() })
                ?? assets.first(where: { $0.name.lowercased().contains("mac") && $0.name.lowercased().hasSuffix(".zip") })

            let info = UpdateReleaseInfo(
                tagName: dto.tag_name,
                version: latestVer,
                title: (dto.name?.isEmpty == false ? dto.name! : dto.tag_name),
                releaseNotes: dto.body ?? "",
                htmlURL: dto.html_url.flatMap(URL.init(string:)) ?? AppInfo.releasesPageURL,
                downloadURL: matched.flatMap { URL(string: $0.browser_download_url) },
                assetSize: matched?.size ?? 0,
                hasUpdate: compareVersions(latestVer, AppInfo.version) > 0,
                errorMessage: nil
            )
            DispatchQueue.main.async { completion(info) }
        }.resume()
    }

    static func downloadAndInstall(
        release: UpdateReleaseInfo,
        onStatus: @escaping (String) -> Void,
        onFinished: @escaping (Bool, String?) -> Void
    ) {
        guard let url = release.downloadURL else {
            onFinished(false, "当前版本未附带 macOS 安装包")
            return
        }

        DispatchQueue.main.async { onStatus("正在从 GitHub 下载 v\(release.version)...") }
        var req = URLRequest(url: url, timeoutInterval: 60)
        req.setValue("CatKeyboard-macOS/\(AppInfo.version)", forHTTPHeaderField: "User-Agent")

        URLSession.shared.downloadTask(with: req) { tempURL, _, error in
            if let error = error {
                DispatchQueue.main.async { onFinished(false, "下载失败：\(error.localizedDescription)") }
                return
            }
            guard let tempURL = tempURL else {
                DispatchQueue.main.async { onFinished(false, "下载文件为空") }
                return
            }

            let fm = FileManager.default
            let stageDir = fm.temporaryDirectory.appendingPathComponent("CatKeyboardUpdate_\(UUID().uuidString)", isDirectory: true)
            do {
                try fm.createDirectory(at: stageDir, withIntermediateDirectories: true)
                let zipURL = stageDir.appendingPathComponent(AppInfo.macAssetName)
                try fm.moveItem(at: tempURL, to: zipURL)

                DispatchQueue.main.async { onStatus("正在解压安装包...") }
                let extractDir = stageDir.appendingPathComponent("extracted", isDirectory: true)
                try fm.createDirectory(at: extractDir, withIntermediateDirectories: true)

                let ditto = Process()
                ditto.executableURL = URL(fileURLWithPath: "/usr/bin/ditto")
                ditto.arguments = ["-x", "-k", zipURL.path, extractDir.path]
                try ditto.run()
                ditto.waitUntilExit()
                guard ditto.terminationStatus == 0 else {
                    DispatchQueue.main.async { onFinished(false, "解压安装包失败") }
                    return
                }

                let contents = try fm.contentsOfDirectory(at: extractDir, includingPropertiesForKeys: nil)
                guard let newApp = contents.first(where: { $0.pathExtension == "app" }) else {
                    DispatchQueue.main.async { onFinished(false, "压缩包内未找到 CatKeyboard.app") }
                    return
                }

                let currentAppURL = Bundle.main.bundleURL
                guard currentAppURL.pathExtension == "app" else {
                    DispatchQueue.main.async {
                        NSWorkspace.shared.activateFileViewerSelecting([newApp])
                        onFinished(true, "已下载新版并在 Finder 中打开")
                    }
                    return
                }

                let parentDir = currentAppURL.deletingLastPathComponent()
                guard fm.isWritableFile(atPath: parentDir.path) else {
                    DispatchQueue.main.async {
                        NSWorkspace.shared.activateFileViewerSelecting([newApp])
                        onFinished(false, "当前应用目录只读，已在 Finder 打开新版，请手动拖入「应用程序」替换")
                    }
                    return
                }

                guard let helper = Bundle.main.url(forResource: "apply-update", withExtension: "sh"),
                      let candidate = Bundle(url: newApp),
                      candidate.bundleIdentifier == AppInfo.bundleIdentifier,
                      let executable = candidate.executableURL, fm.isExecutableFile(atPath: executable.path) else {
                    DispatchQueue.main.async { onFinished(false, "更新组件或应用包不完整") }
                    return
                }

                // Prepare the replacement on the installation volume before asking the app to quit.
                let work = try fm.url(for: .itemReplacementDirectory, in: .userDomainMask,
                                      appropriateFor: currentAppURL, create: true)
                let runner = Process()
                runner.executableURL = URL(fileURLWithPath: "/bin/sh")
                runner.arguments = [helper.path, String(ProcessInfo.processInfo.processIdentifier),
                                    currentAppURL.path, work.path]
                do {
                    try fm.copyItem(at: newApp, to: work.appendingPathComponent("new.app"))
                    try runner.run()
                } catch {
                    try? fm.removeItem(at: work)
                    throw error
                }
                try? fm.removeItem(at: stageDir)

                DispatchQueue.main.async {
                    onStatus("正在重启完成更新...")
                    onFinished(true, nil)
                }
            } catch {
                DispatchQueue.main.async { onFinished(false, "安装更新失败：\(error.localizedDescription)") }
            }
        }.resume()
    }
}
