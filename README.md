# 千问娘 · 桌面挂件

贴在 **千问** / **Qoder** Windows 客户端窗口旁的桌面宠物挂件。  
原生 C# + WPF，单个 exe，使用系统自带的 .NET Framework 编译运行，无第三方依赖。

**千问版**与 **Qoder 版**是两个独立程序，可同时安装、同时运行。

> **非官方粉丝二创作品**：与千问 / 阿里云 / Qoder 官方无关。  
> 角色立绘版权归原作者所有，**不在 MIT 开源协议范围内**，详见文末「版权与声明」。

<p align="center">
  <img src="qwen-desktop-pet-assets/qwen-idle.png" width="150" alt="待机">
  <img src="qwen-desktop-pet-assets/qwen-proud.png" width="150" alt="得意">
  <img src="qwen-desktop-pet-assets/qwen-sad.png" width="150" alt="委屈">
</p>

## 功能

- **随窗挂靠**：自动贴靠在宿主客户端窗口内右下角，支持左下 / 右下 / 自动停靠；「仅在宿主窗口内显示」「始终置顶」「鼠标穿透」「暂停跟随」均可开关。
- **三套表情**：待机 / 得意 / 委屈；「得意 / 委屈表情彩蛋」可开关，设置面板自带表情预览。
- **气泡互动循环**：
  - 气泡收起时，**鼠标移到千问娘身上**或**第一次点击** → 显示额度页；
  - 气泡打开后**继续点击** → 切到「✦ 千言问语 ✧」台词页并换一句；
  - 鼠标移开后约 6.5 秒气泡自动消失并重置，下次悬停 / 点击又从额度页开始。
- **额度读取（仅本机读取，不上传数据）**：
  - 千问版：优先解析千问客户端本地缓存（`points-account`），过期或缺失时回落到 Windows OCR 识别窗口里的积分面板；
  - Qoder 版：解析 Qoder 日志中最新一条「用量响应摘要」，读不到时在手动「同步窗口」时回落到读取窗口文本。
- **设置面板**：显示与跟随 / 气泡与互动 / 外观与启动；改动即时生效并自动保存。角色大小 4 档（小巧 104 / 标准 128 / 大只 152 / 超大 220），立绘按 alpha 裁掉留白后右下贴边。
- **开机自启看门狗**：在设置里打开「绑定千问启动 / 绑定 Qoder 启动」后，程序会复制到 `%LOCALAPPDATA%` 并注册到 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`，宿主客户端启动时自动拉起挂件，退出时挂件随之退出。

## 仓库结构

```text
qwen-desktop-pet/          千问版（宿主：千问客户端）
  build.ps1                一键编译（系统自带 csc.exe）
  千问娘.exe                已编译好的可执行文件
  启动千问娘.cmd            启动已绑定安装的千问版
  HostWindow.cs            宿主窗口识别与停靠定位
  QuotaReader.cs           额度读取（本地缓存 / OCR / 手动记录）
  PetWindow.cs             挂件窗口、气泡交互、看门狗与自检
  PetAssets.cs             设置模型与「千言问语」台词
  PetView.xaml            挂件界面样式
  SettingsWindow.cs        设置窗口逻辑
  SettingsView.xaml        设置界面样式
  QwenGirl.manifest        Win32 清单（DPI 感知等）

qoder-desktop-pet/         Qoder 版（宿主：Qoder CN 等）
  ...（结构同上，清单为 QoderGirl.manifest）

qwen-desktop-pet-assets/   两版共用立绘素材
  qwen-idle.png
  qwen-proud.png
  qwen-sad.png
```

## 快速开始

### 直接使用（已编译）

1. 先打开并登录 **千问** 或 **Qoder** 客户端。
2. 直接双击对应目录下的 `千问娘.exe`（`qwen-desktop-pet\千问娘.exe` 或 `qoder-desktop-pet\千问娘.exe`）。
3. 千问娘会贴在宿主窗口右下角。鼠标移到她身上或点击她，即可查看额度 / 台词。
4. 悬停后点右上角 **☰**，或右键系统托盘里的千问娘图标 →「设置…」，可调整外观与互动。
5. 想随宿主开机自启，打开设置中的 **「绑定千问启动」**（或 **「绑定 Qoder 启动」**）。程序会安装到 `%LOCALAPPDATA%\QwenGirlWidget\`（或 `QoderGirlWidget\`），之后也可以用 `启动千问娘.cmd` 启动。

> 首次运行未签名的 exe 时，Windows SmartScreen 可能提示「Windows 已保护你的电脑」，点「更多信息 → 仍要运行」即可。

### 从源码编译

要求：Windows 10 / 11 x64，系统自带的 .NET Framework 4.x（`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`），无需 Visual Studio 或其他依赖。

在仓库根目录执行（Windows PowerShell 5.1）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\qwen-desktop-pet\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\qoder-desktop-pet\build.ps1
```

- 产物会覆盖各自目录下的 `千问娘.exe`。
- 脚本通过相对路径 `..\qwen-desktop-pet-assets` 读取立绘，请保持仓库的目录结构。
- `build.ps1 -Console` 可编译为控制台子系统便于查看输出；`-OutputPath <路径>` 可指定输出文件。

### 自检与调试参数

两版共用以下命令行参数（由程序自身解析）：

| 参数 | 作用 |
| --- | --- |
| `--self-test` | 运行内置自检，退出码 0 表示通过 |
| `--watch` | 以看门狗模式运行（宿主启动时拉起挂件） |
| `--bind` / `--bind-only` | 写入绑定与开机自启并（或仅）启动看门狗 |
| `--unbind` | 取消绑定并移除开机自启项 |
| `--settings` | 启动时直接打开设置窗口 |
| `--quota-test` | 输出当前额度读取结果（千问版另支持 `--quota-cache-test`） |
| `--diagnostic` | 在同目录写入 `startup-check.tmp.log` 启动诊断日志 |

## 两版差异

| 项目 | 千问版 `qwen-desktop-pet` | Qoder 版 `qoder-desktop-pet` |
| --- | --- | --- |
| 宿主客户端 | 千问客户端（`%LOCALAPPDATA%\Programs\QianwenApp\qianwen.exe`，窗口标题含「千问」） | Qoder CN / Qoder / Qoder IDE / QoderWork（进程名或窗口标题含 Qoder） |
| 额度来源 | 本地缓存 `%LOCALAPPDATA%\Qianwen\User Data\Default\Local Storage\leveldb` 中的 `points-account`；过期 / 缺失时用 Windows OCR 识别窗口内积分面板 | `%APPDATA%\com.qodercn.app.stable\logs\<会话>\main.log` 最新一条「用量响应摘要」中的 `userQuota`；读不到时在「同步窗口」用 UI Automation 读取窗口文本 |
| 气泡标题 | ✦ 千问 额度 ✧ / ✦ 千言问语 ✧ | ✦ Qoder 额度 ✧ / ✦ 千言问语 ✧ |
| 「官方 ↗」按钮 | 启动本机千问客户端 | 用默认浏览器打开 `https://www.qoder.cn` |
| 安装目录 | `%LOCALAPPDATA%\QwenGirlWidget\`（`千问娘.exe`、`QwenWatcher.exe`、`settings.json`） | `%LOCALAPPDATA%\QoderGirlWidget\`（`千问娘.exe`、`QoderWatcher.exe`、`settings.json`） |
| 开机自启项（HKCU Run） | `QwenGirlWatchdog` | `QoderGirlWatchdog` |
| 单实例互斥量 | `Local\QwenGirlWindowCompanion` / `Local\QwenGirlWatchdog` | `Local\QoderGirlWindowCompanion` / `Local\QoderGirlWatchdog` |

两版使用独立的安装目录、互斥量与自启项，可以同时安装、同时运行；每版只在自己对应的宿主客户端位于前台时显示。

## 互动说明

- **额度页**：显示剩余比例与当前额度摘要；「同步窗口」立即重新读取额度；「记一笔」展开手动输入框，可填剩余百分比（如 `68`）或「剩余 / 总量」（如 `1200/2000`），点「记下」生效。
- **台词页**：点「换一句」或继续点击千问娘切换「千言问语」台词；下方 `‹ 1 / 2 ›` 可在两页间切换。台词为「千问大小姐」人设的二创同人（千问版 44 条 / Qoder 版 46 条）。
- **表情彩蛋**：开启后在不同互动下会切到得意 / 委屈表情；设置面板里可预览三套表情。
- **自动收起**：默认开启；关闭后气泡不会因为鼠标移开而消失，可点气泡右上角 `×` 关闭。

## 常见问题

- **千问娘没有出现或没有跟着窗口？** 确认宿主客户端已经打开；右键托盘图标 →「显示 / 唤回千问娘」。如果从某些低权限环境（如受限计划任务）启动，Windows 会拦截置顶与跟随，此时请直接双击 exe 或 `启动千问娘.cmd`。
- **千问版读不到额度？** 需要千问客户端已登录并产生本地缓存；也可以在额度页点「千问 ↗」打开客户端，点右上角「我的积分」保持面板可见再回来点「同步窗口」；或直接「记一笔」手动记录。
- **Qoder 版读不到额度？** 确认 Qoder 已产生用量日志；点「同步窗口」再试；「Qoder ↗」可打开 Qoder 官网（qoder.cn）手动核对。
- **两个版本会冲突吗？** 不会。它们使用不同的安装目录、互斥量和开机自启项，可同时运行。

## 版权与声明

- **代码**：以 [MIT License](LICENSE) 开源，可自由使用、修改、分发，请保留版权与许可声明。
- **角色立绘**：`qwen-desktop-pet-assets/` 下的三张 PNG 来自原素材，版权归原作者所有，**不在 MIT 授权范围内**，此处仅作学习与二创交流展示使用；如权利人认为不合适，请联系删除。
- **名称与商标**：「千问」「Qwen」「Qoder」等名称、标识与客户端归其权利人所有；本项目为非官方粉丝作品，与官方没有任何关联或背书关系。
- **同人设定与台词**：角色「千问大小姐」及相关台词为网络二创梗的同人创作，仅供娱乐。
