# GiteaDesk

极简的 Windows 单文件 Gitea 桌面服务控制台。  
无需安装额外运行库，编译后约 **108 KB**（基于系统自带 .NET Framework 4.8），无边框扁平设计，运行时目录零附带文件，可放在任意位置管理本地 Gitea。

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4?style=flat-square)
![Runtime](https://img.shields.io/badge/Runtime-.NET%20Framework%204.8-512BD4?style=flat-square)
![Size](https://img.shields.io/badge/Single%20EXE-~108%20KB-569725?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-71717A?style=flat-square)

---

## 界面预览

| 运行中（实时监控） | 未检测到 Gitea / 安装引导 |
| :---: | :---: |
| <img src="docs/screenshots/running.png" width="380" alt="运行中状态" /> | <img src="docs/screenshots/setup.png" width="380" alt="未检测与一键安装引导" /> |

| 未运行（后台模式） | 未运行（前台模式） |
| :---: | :---: |
| <img src="docs/screenshots/stopped-bg.png" width="380" alt="后台模式选中" /> | <img src="docs/screenshots/stopped-fg.png" width="380" alt="前台模式选中" /> |

---

## 特性

- **绿色单文件，零附带文件**：仅一个 `GiteaDesk.exe`，所有偏好与路径存储在当前用户注册表 `HKCU\Software\GiteaDesk`（无需管理员权限），程序目录干净无残留。
- **任意路径关联 & 轻量发现**：按「已保存路径 → 程序同目录 → 运行中进程 / `gitea` 系统服务 / `PATH`」顺序毫秒级检测，不做全盘扫描；未关联时自动隐藏全部服务控制与自启设置。
- **一键下载安装**：从官方源 `dl.gitea.com`（GitHub Releases API 备用）下载对应架构（`amd64` / `arm64`）最新版，支持进度展示、取消下载与 SHA256 校验，完成后自动后台启动并打开浏览器初始化向导。
- **模式选择与启停分离**：左侧「后台模式 / 前台模式」仅选择并记住启动方式；右侧「启动 / 停止」负责实际控制。运行中切换模式后点「重启」即可生效。
- **状态与性能监控**：实时显示运行状态、地址、PID、时长、运行模式、CPU 与内存占用趋势曲线、私有内存、线程数与句柄数，并提示 `app.ini` 缺失或端口不一致。
- **系统托盘 & 单实例**：Gitea 运行时托盘自动显示绿色茶杯图标；右键可打开首页、切换前后台、停止服务或退出并停服。再次双击自动唤出已驻留窗口。
- **开机自启 & 启动时自启**：支持登录 Windows 后静默后台启动（`HKCU\...\Run`，参数 `--autostart`）以及打开本软件时自动后台启动。
- **高分屏无边框扁平 UI**：去除默认 Windows 白框与虚线焦点框，独立设置 `ICON_BIG` / `ICON_SMALL` 确保任务栏图标清晰饱满。

---

## 使用方法

### 1. 本地已有 Gitea
1. 将 `GiteaDesk.exe` 放在任意目录双击运行。
2. 若未自动识别，在 **「手动定位」** 中粘贴文件夹或 `.exe` 路径（自动去除两边引号），或点击 **「浏览」** 选择文件，再点 **「关联」**。

### 2. 全新安装 Gitea
1. 双击运行 `GiteaDesk.exe`。
2. 在 **「一键安装」** 中填写或 **「选择」** 安装目录（若目录内已有 `gitea*.exe` 会直接关联，不重复下载）。
3. 点击 **「下载并安装最新版」**，下载校验完成后自动记住路径、后台启动并打开浏览器完成网页初始化。

### 日常操作
- **模式与启停**：左侧切换「后台模式 / 前台模式」（仅保存偏好），右侧点击「启动」或「停止」。
- **切换运行中模式**：选好新模式后点「重启」，或直接通过系统托盘右键菜单切换。
- **更换路径**：点击顶部路径旁的 **`· 更改`**。
- **移动窗口**：按住顶部栏空白区域拖动。

### 命令行参数
| 参数 | 说明 |
| --- | --- |
| `--autostart` | 开机自启模式：已关联 Gitea 时静默后台启动并驻留托盘；未关联时弹出引导页。 |
| `--gen-icon <路径>` | 构建辅助参数：导出 8 档尺寸 `app.ico`（16、20、24、32、40、48、64、256px）。 |

---

## 注册表设置（`HKCU\Software\GiteaDesk`）

| 值名 | 类型 | 说明 |
| --- | --- | --- |
| `AutoStartGiteaOnAppLaunch` | `DWORD` (`0`/`1`) | 打开 GiteaDesk 时是否自动后台启动 Gitea |
| `PreferredMode` | `String` | `background` / `foreground`，点击「启动」或「重启」时使用的模式 |
| `GiteaDir` | `String` | 已关联的 Gitea 所在目录 |
| `GiteaExePath` | `String` | 已关联的 Gitea 可执行文件完整路径（支持自定义文件名） |

> 若同目录存在旧版 `GiteaDesk.config`，首次启动时会自动迁移进注册表并删除旧文件。

---

## 从源码编译

Windows 10 / 11 自带 .NET Framework 4.x 与 `csc.exe`，**无需安装 Visual Studio 或 .NET SDK**：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会先导出多尺寸 `app.ico`，再嵌入图标与 Per-Monitor V2 DPI 清单编译生成单文件 `GiteaDesk.exe`。

---

## 项目结构

采用零依赖扁平源码结构（无 `.sln` / `.csproj`），克隆后一条命令即可编译：

| 文件 | 职责 |
| --- | --- |
| `Program.cs` | 程序入口、单实例互斥唤起与命令行参数处理 |
| `MainWindow.cs` | 无边框主窗口布局、安装引导、状态刷新与服务启停编排 |
| `UiTheme.cs` | 扁平配色常量与可复用 WPF 控件工厂 |
| `TrayController.cs` | 系统托盘图标、右键菜单与气泡提示控制 |
| `GiteaManager.cs` | 进程识别（含自定义文件名）、前后台启停、外部模式判断与性能采样 |
| `GiteaInstaller.cs` | 官方版本查询、流式下载（含取消）、SHA256 校验与端口就绪等待 |
| `GiteaConfig.cs` | 轻检测、手动路径校验、`app.ini` 解析与端口一致性检查 |
| `Settings.cs` | 注册表设置读写、旧版配置迁移与开机启动项管理 |
| `IconHelper.cs` | GDI+ 动态绘制状态图标与多尺寸 `.ico` 打包 |
| `app.manifest` | Windows 10/11 兼容性与 Per-Monitor V2 高分屏声明 |
| `build.ps1` | 一键编译脚本（基于系统自带 `csc.exe`） |
| `docs/screenshots/` | README 界面预览截图 |

---

## 注意事项

- 仅管理**当前已关联目录 / 可执行文件**对应的 Gitea 进程，不会影响其他目录的程序。
- 后台模式不重定向 stdout/stderr 管道，单独退出 `GiteaDesk` 不会导致 Gitea 异常断开。
- 停止或托盘「退出（停止 Gitea 服务）」会强制结束进程树，建议避开正在 `git push` 的时刻。
- 开启「开机自启」后可在 Windows **任务管理器 → 启动应用** 中管理 `GiteaDesk` 项；移动 `GiteaDesk.exe` 后重新开关一次即可更新路径。
- 本工具不会修改你的 `custom\conf\app.ini`；若提示 `ROOT_URL` 与 `HTTP_PORT` 端口不一致，请按需手动调整后重启服务。
- 若本地 `3000` 端口常被其他开发项目占用，建议将 Gitea 改到冷门端口（例如 `23000`），避开常用开发端口、Hyper-V 保留段与 Windows 动态端口段（`49152–65535`）。
- 仓库默认忽略 `*.exe`；如需直接分发成品，可上传至 GitHub Releases。
