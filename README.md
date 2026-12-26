# GiteaDesk

轻量级 Windows 单文件 Gitea 桌面服务控制台，支持一键下载安装、前后台模式选择、启停控制、实时性能监控、系统托盘驻留与开机自启。

无需安装额外运行库，编译后仅约 **110 KB**（基于系统自带 .NET Framework 4.8），无边框扁平设计，可放在任意目录管理本地 Gitea。

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4?style=flat-square)
![Runtime](https://img.shields.io/badge/Runtime-.NET%20Framework%204.8-512BD4?style=flat-square)
![Size](https://img.shields.io/badge/Single%20EXE-~110%20KB-569725?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-71717A?style=flat-square)

---

## 界面预览

| 运行中（实时监控） | 未检测到 Gitea / 一键安装引导 |
| :---: | :---: |
| <img src="docs/screenshots/running.png" width="380" alt="运行中状态" /> | <img src="docs/screenshots/setup.png" width="380" alt="未检测与一键安装引导" /> |

| 未运行（后台模式） | 未运行（前台模式） |
| :---: | :---: |
| <img src="docs/screenshots/stopped-bg.png" width="380" alt="后台模式选中" /> | <img src="docs/screenshots/stopped-fg.png" width="380" alt="前台模式选中" /> |

---

## 核心功能

- **轻量发现 & 任意路径关联（无需与 Gitea 同目录）**
  - 按顺序执行毫秒级、零全盘扫描的检测：记住的上次路径 → `GiteaDesk.exe` 同目录 → 正在运行的 `gitea*.exe`、名为 `gitea` 的 Windows 服务注册表路径、`PATH` 环境变量。
  - **未检测到时**自动隐藏所有 Gitea 服务控制、性能监控与自启设置，仅显示简洁的双入口引导页（手动关联已有路径 / 选择目录一键安装）。
  - 关联成功后可随时点击顶部路径旁的 **`· 更改`** 切换或重选 Gitea 路径。
- **一键下载安装官方最新版**
  - 从官方源 `dl.gitea.com`（GitHub Releases API 备用）获取匹配系统架构（`amd64` / `arm64`）的最新版本。
  - 实时显示百分比、已下载/总大小、速度（MB/s），支持随时取消并清理 `.downloading` 临时文件。
  - 自动校验官方 `.sha256` 完整性，落盘后记住安装目录、后台无黑框启动并自动打开浏览器初始化向导。
  - 若选择的安装目录里已存在 `gitea*.exe`，会直接帮你关联，避免重复下载。
- **模式选择与启停分离**
  - 左侧分段开关仅用于选择并记住启动模式（**后台模式** / **前台模式**），点击本身**不会**立即启动或重启服务。
  - 右侧独立的 **`▷ 启动`** / **`□ 停止`** 主按钮按当前所选模式启动或停止 Gitea。
  - 运行中若改选了另一模式，点击 **`重启`** 即可按新模式重新拉起。
- **状态与性能监控**
  - 实时显示状态、监听地址（点击直达）、PID、运行时长与运行模式；自动识别从外部终端启动的 Gitea。
  - 实时采样 CPU 占用率、工作集内存（MB）、迷你趋势曲线、私有内存、线程数与句柄数。
  - 若 `custom\conf\app.ini` 不存在或 `ROOT_URL` 与 `HTTP_PORT` 端口不一致，会显示温和提示。
- **系统托盘联动 & 单实例**
  - Gitea 运行时系统托盘自动显示绿色茶杯图标，左键点击唤出窗口。
  - 右键菜单支持：打开 GiteaDesk / 打开 Gitea 首页 / 切换前后台 / 停止 Gitea 服务 / **退出（停止 Gitea 服务）**。
  - Gitea 运行时点右上角 `×` 会自动收进托盘继续守护；未运行时点 `×` 直接退出不留图标。
  - 支持单实例互斥，已驻留托盘时再次双击会唤出原窗口。
- **开机自启 & 软件自启**
  - **开机自启 Gitea**：写入当前用户启动项 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`（参数 `--autostart`，无需管理员权限），登录 Windows 后静默后台启动并驻留托盘。
  - **打开软件时自启 Gitea**：双击打开 GiteaDesk 时若 Gitea 未运行，自动在后台拉起。
- **扁平无边框高分屏 UI**
  - 去除默认 Windows 白框与标题栏，顶部区域支持鼠标拖拽移动，内嵌多尺寸图标并启用 Per-Monitor V2 DPI 适配。

---

## 使用方法

### 场景一：本地已有 Gitea
1. 将 `GiteaDesk.exe` 放到任意目录（桌面、工具文件夹或与 Gitea 同级均可）。
2. 双击运行 `GiteaDesk.exe`：
   - 若同目录存在 `gitea*.exe`、Gitea 正在运行、已注册为 `gitea` Windows 服务或已加入 `PATH`，会自动识别并进入控制面板。
   - 若未自动检测到，在引导页的 **「已有 Gitea？指定路径」** 中粘贴目录或 `.exe` 路径（支持带引号路径），或点击 **「浏览」** 选择文件，再点 **「检测」** 即可关联并记住。

### 场景二：全新安装 Gitea
1. 双击运行 `GiteaDesk.exe`。
2. 在引导页的 **「尚未安装？一键下载安装」** 中填写或点击 **「选择目录」** 指定目标安装目录（如 `D:\softwares\gitea\`）。
3. 点击 **「一键下载安装到该目录」**，等待下载与 SHA256 校验完成。
4. 安装完成后会自动记住目录、后台启动 Gitea 并打开浏览器进入初次安装向导；在网页完成初始化即可正常使用。

### 日常操作
- **选择运行模式**：点击左侧 **「后台模式」**（无黑框静默运行）或 **「前台模式」**（弹出控制台窗口查看日志），选择会自动保存到当前用户注册表 `HKCU\Software\GiteaDesk`。
- **启动 / 停止**：点击右侧 **`▷ 启动`** 或 **`□ 停止`**。
- **切换运行中模式**：先点击另一模式，再点下方 **「重启」**；也可以直接从系统托盘右键菜单切换。
- **更换关联路径**：点击顶部路径旁的 **`· 更改`**，可随时切换到其他目录的 Gitea 或重新安装。
- **拖动窗口**：按住顶部标题栏空白处即可拖动。

### 命令行参数
| 参数 | 说明 |
| --- | --- |
| `--autostart` | 开机自启模式：若已关联/安装 Gitea，则不弹出主窗口，静默后台启动并驻留托盘；若未检测到 Gitea，则正常弹出引导窗口。 |
| `--gen-icon <路径>` | 构建辅助参数：生成多尺寸 `app.ico`（16、24、32、48、64、256px）。 |

---

## 本地设置存储

运行过程中**不会产生任何额外配置文件**，设置保存在当前用户注册表 **`HKCU\Software\GiteaDesk`** 下（无需管理员权限，若同目录存在旧版 `GiteaDesk.config` 会在首次启动时自动迁移并清理）：

| 值名 | 类型 | 说明 |
| --- | --- | --- |
| `AutoStartGiteaOnAppLaunch` | `DWORD` (`0`/`1`) | 打开 GiteaDesk 时是否自动后台启动 Gitea |
| `PreferredMode` | `String` | `background` / `foreground`，点击「启动」或「重启」时使用的模式 |
| `GiteaDir` | `String` | 已关联的 Gitea 所在目录 |
| `GiteaExePath` | `String` | 已关联的 Gitea 可执行文件完整路径（支持自定义文件名） |

---

## 从源码编译

环境要求：Windows 10 / 11（自带 .NET Framework 4.x 与 `csc.exe`，**无需安装 Visual Studio 或 .NET SDK**）。

在项目目录打开 PowerShell 运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会自动：
1. 编译临时程序并导出多尺寸 `app.ico`。
2. 使用 `/codepage:65001`、嵌入式图标和 Per-Monitor V2 DPI 清单（`app.manifest`）编译生成单文件 `GiteaDesk.exe`。

---

## 项目结构

| 文件 | 说明 |
| --- | --- |
| `Program.cs` | 程序入口、单实例互斥与唤起、`--autostart` 及图标导出参数 |
| `MainWindow.cs` | 无边框扁平 WPF 界面、引导页、性能曲线与系统托盘菜单 |
| `GiteaManager.cs` | 进程识别（含自定义文件名）、前后台启停、外部模式判断与性能采样 |
| `GiteaInstaller.cs` | 官方版本查询、流式下载（含进度与取消）、SHA256 校验与端口就绪等待 |
| `GiteaConfig.cs` | 轻检测、手动路径校验、`app.ini` 读取与端口一致性检查 |
| `Settings.cs` | 注册表设置读写（`HKCU\Software\GiteaDesk`、旧配置迁移与开机启动项管理） |
| `IconHelper.cs` | GDI+ 动态绘制运行/启动/停止状态图标及多尺寸 `.ico` 打包 |
| `app.manifest` | Windows 10/11 兼容性与 Per-Monitor V2 高分屏声明 |
| `build.ps1` | 一键编译脚本（基于系统自带 `csc.exe`） |
| `app.ico` | 应用多尺寸图标 |
| `docs/screenshots/` | README 使用的各界面状态截图 |

---

## 注意事项

1. **进程作用范围**：本工具仅管理**当前已关联目录 / 可执行文件**对应的 Gitea 进程，不会误杀其他目录的程序。
2. **后台退出独立性**：后台模式启动时不会重定向 stdout/stderr 管道，因此即便单独关闭 `GiteaDesk`，Gitea 服务也不会因管道断开而崩溃。
3. **停止前注意写入**：点击「停止」或托盘「退出（停止 Gitea 服务）」会强制结束进程树，建议避开正在执行 `git push` 等写入操作的时刻。
4. **开机自启管理**：开启「开机自启 Gitea」后，可在 Windows **任务管理器 → 启动应用** 中随时查看或禁用 `GiteaDesk` 项；移动 `GiteaDesk.exe` 位置后建议重新开关一次该选项以更新启动路径。
5. **配置只读不改写**：本工具不会自动修改你的 Gitea `app.ini` 文件。如果提示 `ROOT_URL` 与 `HTTP_PORT` 端口不一致，请按需手动编辑 `custom\conf\app.ini` 后重启服务。
6. **端口建议**：若本地 `3000` 端口常用于其他开发项目，可把 `app.ini` 的 `HTTP_PORT` 和 `ROOT_URL` 改为冷门端口（例如 `23000`），避开常见开发端口、Hyper-V/WSL 保留段和 Windows 动态端口段（`49152–65535`）。
7. **零附带文件与隐私**：运行时不在程序目录生成任何配置文件或日志，不做全盘扫描、不请求管理员权限，除点击「一键下载安装」访问官方源外不联网。移动 `GiteaDesk.exe` 后依然记得先前关联的 Gitea 路径。
8. **仓库不含二进制**：`.gitignore` 默认忽略 `*.exe` 与历史配置文件；如需直接分发 `GiteaDesk.exe`，可上传到 GitHub Releases。
