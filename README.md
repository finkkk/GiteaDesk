# GiteaDesk

轻量级 Windows 单文件 Gitea 桌面服务控制台，支持一键下载安装、前后台切换、性能监控、托盘驻留与开机自启。

无需安装额外运行库，编译后仅约 **96 KB**（基于系统自带 .NET Framework 4.8），双击即可管理本地 Gitea 服务。

---

## 功能亮点

- **轻量发现 & 任意路径关联（无需同目录）**
  - 按顺序进行零全盘扫描的快速检测：记住的上次路径 → `GiteaDesk.exe` 同目录 → 正在运行的 `gitea*.exe`、名为 `gitea` 的 Windows 服务及 `PATH`。
  - **未检测到时**自动隐藏所有 Gitea 服务控制与自启设置，并提供两个清晰入口：
    1. **已有 Gitea**：手动输入/粘贴文件夹或 `.exe` 路径（或点击「浏览」选择），检测通过即自动记住并进入控制台；未找到则给出提示。
    2. **尚未安装**：先选择/填写安装目录，再点击「一键下载安装到该目录」，自动从官方源 `dl.gitea.com`（GitHub Releases API 备用）下载对应架构（`amd64` / `arm64`）最新版，校验 SHA256、保存路径、后台启动并打开浏览器初始化向导。
  - 已关联后可随时点击顶部路径旁的「更改」切换目录。
- **运行状态监控**
  - 实时显示访问地址（点击直达）、进程 PID、运行时长、运行模式（可识别从外部终端或脚本启动的进程）以及 `app.ini` 中 `ROOT_URL` 与 `HTTP_PORT` 端口不一致提醒。
  - 当尚未生成 `custom\conf\app.ini` 时提示先完成初次初始化配置。
- **轻量性能监视**
  - 实时展示 CPU 占用率、工作集内存（MB）、迷你趋势曲线、私有内存、线程数与句柄数。
- **前后台一键切换**
  - **后台运行**：完全无黑框静默运行（不绑死控制台管道，即使退出 GiteaDesk 也不影响 Gitea 运行）。
  - **前台运行**：弹出控制台窗口方便查看实时日志。
  - 支持运行中一键**切换前/后台**、**重启**、**停止运行**，并提供「打开首页」与「打开目录」快捷按钮。
- **系统托盘联动 & 单实例**
  - Gitea 运行时，系统托盘自动显示绿色茶杯图标；左键点击唤出窗口。
  - 右键托盘菜单支持：打开 GiteaDesk / 打开 Gitea 首页 / 切换前后台 / 停止 Gitea 服务 / **退出（停止 Gitea 服务）**。
  - Gitea 运行时点击主窗口右上角 `×` 会自动收进托盘继续守护；未运行时点击 `×` 直接退出不留图标。
  - 内置单实例互斥，已驻留托盘时再次双击会自动唤出原窗口。
- **启动设置**
  - **开机自启 Gitea 服务**：写入当前用户启动项 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`（参数 `--autostart`，无需管理员权限），登录 Windows 后静默后台启动并驻留托盘。
  - **开启软件时自启 Gitea 服务**：双击打开 GiteaDesk 时，若 Gitea 未运行则自动在后台启动（保存在同目录的 `GiteaDesk.config`）。

---

## 使用方法

### 1. 已有 Gitea 的情况
1. 将 `GiteaDesk.exe` 放在任意位置即可（桌面、工具目录或与 Gitea 同级都可以）。
2. 双击运行 `GiteaDesk.exe`：
   - 若与 Gitea 同目录、Gitea 正在运行、已注册为 `gitea` 系统服务或已加入 `PATH`，会自动识别并进入控制台。
   - 若未自动检测到，在「已有 Gitea？指定路径」中粘贴目录或 `.exe` 路径（或点击「浏览」），点「检测」即可自动记住并进入控制台。

### 2. 全新环境（未安装 Gitea）
1. 双击运行 `GiteaDesk.exe`（可放在任意位置）。
2. 在「尚未安装？一键下载安装」中选择你希望的安装目录（如 `D:\softwares\gitea\`）。
3. 点击 **「一键下载安装到该目录」**，等待下载校验完成后会自动记住该目录、后台启动并打开浏览器初始化向导。
4. 完成网页向导后即进入完整控制面板。

### 3. 命令行参数
| 参数 | 说明 |
| --- | --- |
| `--autostart` | 开机自启模式：若已安装 Gitea，则不弹出主窗口，静默后台启动 Gitea 并驻留托盘；若未安装则正常弹出引导窗口。 |
| `--gen-icon <路径>` | 构建辅助参数：导出多尺寸 `app.ico`（16~256px）。 |

---

## 从源码编译

环境要求：Windows 10 / 11（自带 .NET Framework 4.x 与 `csc.exe`，**无需安装 Visual Studio 或 .NET SDK**）。

在项目目录打开 PowerShell 运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会自动：
1. 编译临时程序并生成多尺寸 `app.ico`（16、24、32、48、64、256px）。
2. 使用 `/codepage:65001`、嵌入式图标和 Per-Monitor V2 DPI 清单（`app.manifest`）编译生成单文件 `GiteaDesk.exe`。

---

## 项目文件说明

| 文件 | 说明 |
| --- | --- |
| `Program.cs` | 程序入口、单实例互斥与唤起、`--autostart` 及图标导出参数处理 |
| `MainWindow.cs` | WPF 桌面界面、性能趋势图、安装引导视图与系统托盘菜单 |
| `GiteaManager.cs` | `gitea*.exe` 进程识别、前后台启停、外部模式判断与性能采样 |
| `GiteaInstaller.cs` | 官方最新版本查询、流式下载（支持进度与取消）、SHA256 校验与端口就绪等待 |
| `GiteaConfig.cs` | Gitea 可执行文件查找、`custom\conf\app.ini` 读取与端口一致性检查 |
| `Settings.cs` | 本地配置读写（`GiteaDesk.config`）与当前用户开机启动注册表管理 |
| `IconHelper.cs` | GDI+ 动态绘制运行/启动/停止状态图标及多尺寸 `.ico` 打包 |
| `app.manifest` | Windows 10/11 兼容性与 Per-Monitor V2 高分屏声明 |
| `build.ps1` | 一键编译脚本（基于系统自带 `csc.exe`） |
| `app.ico` | 生成的应用多尺寸图标 |

---

## 注意事项

- 本工具仅管理**当前已关联目录 / 可执行文件**对应的 Gitea 进程，不会影响其他目录的程序。
- 停止或重启前建议避免正在执行 `git push` 等写入操作。
- 使用「开机自启 Gitea 服务」后，可在 Windows **任务管理器 → 启动应用** 中查看或管理 `GiteaDesk` 项。
- 本工具不会自动修改你的 `app.ini` 配置文件。
