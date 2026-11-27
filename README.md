# 猫猫敲键盘 (CatKeyboard)

轻量级 **Windows / macOS** 透明桌面悬浮挂件：5 款精致纯矢量手绘猫猫坐镇桌面，搭配**紧凑型 79 键键盘**与无线鼠标。敲击按键时猫爪精准拍向对应键帽并点亮背光，头顶弹出漫画气泡，悬停桌沿即可快速切换状态。

## 主要功能

- **5 品种猫猫自由排班 & 挥爪交接班**：
  - 内置 **暹罗猫 / 英短蓝猫 / 橘猫 / 奶牛猫 / 三花猫** 5 款手绘矢量品种，每个品种均有专属毛色、脸部花纹、瞳色与托盘/菜单栏图标。
  - 支持昼夜自动换岗（日班与夜班可任意指派品种并自定义交接时间）或固定单猫当班。
- **桌面装扮与个性定制**：
  - **6 套键盘配色**：随猫自动 / 奶油暖白 / 暗夜琥珀 / 樱花粉键 / 抹茶奶绿 / 极客赛博。
  - **4 款矢量小配饰**：圆框眼镜 / 蝴蝶结 / 头戴耳机 / 迷你皇冠（随呼吸与摸头动画自然联动）。
- **5 档合成轴体音效**：
  - 内置零依赖低延迟合成器，支持 **麻将音 / 清脆青轴 / 段落茶轴 / 静音软垫 / 猫爪肉垫** 切换与实时试听，另有专属猫叫、呼噜与铃铛互动音效。
- **桌面减阻交互 & 智能场景**：
  - **悬停迷你快捷条**：鼠标移至桌沿自动淡出 5 键图标栏（换猫 / 静音 / 隐私 / 锁定 / 设置），不遮挡摸猫互动。
  - **屏幕贴边吸附**、一键锁定穿透（Windows `Ctrl+Alt+L` / macOS `⌃⌥L`），以及锁定时按住 `Alt` / `⌥ Option` 临时拖拽。
  - **同屏全屏感知**：检测到同显示器全屏游戏/视频/演示时自动隐藏并静音（可切仅静音或不干预）。
  - **气泡过滤与隐私保护**：支持「全部键鼠 / 仅组合快捷键」过滤；支持一键隐私模式（Windows `Ctrl+Alt+P` / macOS `⌃⌥P`），Windows 版还支持密码框自动识别脱敏。
- **今日统计与久坐陪伴**：
  - 仅在本地聚合记录今日与近 7 天敲击数、鼠标点击数、峰值 WPM 与摸猫次数（绝不记录具体键值）。
  - 桌角智能统计胶囊 + 可配置连续活跃久坐休息提醒（空闲 ≥5 分钟自动重置）。
- **自动记住全部设置 & GitHub 在线更新**：
  - 所有外观、音效、隐私状态、窗口位置与设置分组自动原子落盘，内置 `.bak` 损坏自动恢复；Windows 版同时支持在 `CatKeyboard.exe` 同级目录放置 `settings.json` 启用便携模式。
  - 内置 GitHub Releases 在线检查与一键下载更新重启（启动自动静默检查，也可在设置页「窗口与系统」或托盘菜单手动触发）。

## 运行与编译

### Windows 版（.NET Framework 4.x 单文件零依赖）
- **直接运行**：双击 `dist\CatKeyboard.exe`
- **重新编译**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\build.ps1
  ```
- **运行自动化验证**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\tools\test-settings.ps1
  ```

### macOS 版（原生 Swift + AppKit，支持 Apple Silicon & Intel）
- **下载运行**：前往 GitHub Releases 下载 `CatKeyboard-macOS.zip`，解压后将 `CatKeyboard.app` 拖入「应用程序」运行。首次使用请在「系统设置 → 隐私与安全性 → 辅助功能」中允许 `CatKeyboard` 以启用全局键鼠联动。
- **在 Mac 上本地编译打包**：
  ```bash
  chmod +x macos/build_macos.sh
  ./macos/build_macos.sh
  ```
  编译产物输出至 `dist/CatKeyboard.app` 与 `dist/CatKeyboard-macOS.zip`（Universal Binary）。
