<div align="center">

# 千问大小姐

**鼠标移过去看额度，再点一下，听大小姐聊两句。**

[![版本](https://img.shields.io/github/v/release/wenhe824/qwen-desktop-pet?color=6266ca&label=Release)](https://github.com/wenhe824/qwen-desktop-pet/releases/latest)
[![构建](https://github.com/wenhe824/qwen-desktop-pet/actions/workflows/build.yml/badge.svg)](https://github.com/wenhe824/qwen-desktop-pet/actions/workflows/build.yml)
[![下载](https://img.shields.io/github/downloads/wenhe824/qwen-desktop-pet/total?label=Downloads&color=7674cb)](https://github.com/wenhe824/qwen-desktop-pet/releases)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-417cc5)
[![Code MIT](https://img.shields.io/badge/Code-MIT-446e82)](LICENSE)

[**下载千问版**](https://github.com/wenhe824/qwen-desktop-pet/releases/download/v1.0.7/QwenLady-Qianwen-v1.0.7.exe)　·　[**下载 Qoder 版**](https://github.com/wenhe824/qwen-desktop-pet/releases/download/v1.0.7/QwenLady-Qoder-v1.0.7.exe)　·　[**双版本合集**](https://github.com/wenhe824/qwen-desktop-pet/releases/download/v1.0.7/QwenLady-All-v1.0.7.zip)

![千问大小姐的千问额度页、Qoder 额度页和千言问语台词页](docs/preview.png)

<sub>用项目的 WPF 界面与示例数据渲染。左起为千问、Qoder 和「千言问语」。</sub>

</div>

千问大小姐是一款 Windows 桌面挂件。她跟着千问或 Qoder 客户端移动，把常看的用量放在窗口一角。你可以拖动她、换个位置、点开气泡，也可以开启鼠标穿透，专心写代码。

两个版本各自独立，可以同时运行。每版只需一个 EXE，无需单独配置 API Key。项目为非官方同人作品。

## 选哪个版本？

| 客户端 | 气泡里能看到什么 | 数据从哪里来 |
| --- | --- | --- |
| **千问** | 积分余额、5 小时和 7 天限额、可用的周重置时间 | 优先读本机有效缓存，必要时识别「我的积分」面板 |
| **Qoder** | 套餐内 Credits 和资源包各自的剩余量、总量及已用比例 | 本机用量日志，手动同步时可回退到窗口文字 |

千问版的进度条取两项限额中**剩余较少的一项**。例如 5 小时已用 12%、7 天已用 32%，条上显示剩余 68%。积分余额单独列出。

## 第一次使用

**只需下载对应的一个 EXE。** 适用于 Windows 10 / 11 x64，使用系统的 .NET Framework 4.8 和 WPF。立绘、界面和许可文件已内嵌，无需源码、额外素材包或开发工具。

默认只在客户端窗口处于前台时显示。千问版识别默认安装路径 `%LOCALAPPDATA%\Programs\QianwenApp\qianwen.exe`。只想用桌宠时，可右键托盘图标进入设置，关闭「仅在千问窗口内显示」或「仅在 Qoder 窗口内显示」。自动读取额度仍需对应客户端和有效的本地数据。

1. 打开并登录对应客户端。从 [正式版本页](https://github.com/wenhe824/qwen-desktop-pet/releases/latest) 下载匹配的 EXE，或解压合集。请核对来源和校验值，发布文件未做代码签名。
2. 双击运行，切回客户端。把鼠标放到大小姐身上看额度，继续点击切换台词。默认移开约 6.5 秒后收起气泡。
3. 点击挂件旁的 **☰** 或右键托盘图标打开设置。可选四档大小、左下或右下停靠、独立桌面显示、动效和音效。
4. 想让她随客户端出现，打开 **绑定千问启动** 或 **绑定 Qoder 启动**。此选项会将程序复制到当前用户的本地目录，并在登录时启动守护程序。

**桌面快捷方式联动**　开启绑定时，程序会备份当前用户桌面上匹配的客户端快捷方式，再让该图标同时打开客户端和大小姐。原图标、参数和工作目录由原快捷方式提供。清空托盘后，从该图标打开客户端即可恢复挂件和守护。取消绑定会还原仍指向本挂件的快捷方式。备份位于下方安装目录的 `OriginalShortcuts` 文件夹，请在卸载前先取消绑定。

支持千问默认路径的「千问」「Qianwen」及「Qoder CN」「Qoder」「Qoder IDE」「QoderWork」标准桌面图标。没有匹配图标时仍可使用登录守护。开始菜单、任务栏和公共桌面不改动。桌面图标被客户端更新覆盖后，可关闭再开启绑定。OneDrive 同步桌面时，其他电脑也需要相同的安装路径。

**退出后怎么再打开？** 选择「退出千问大小姐」只关闭挂件。守护程序仍在时，重新打开客户端窗口，或切到其他应用再切回客户端，就会重新唤起挂件。也可双击守护托盘图标立即打开。选择「退出守护」会停止本次登录期间的监听，从已联动的桌面图标启动客户端，或重新运行已绑定的挂件即可恢复。

<details>
<summary><b>查看气泡互动演示</b></summary>

<p align="center"><img src="docs/interaction.gif" width="324" alt="角色待机、显示额度、切换台词与表情的分步演示"></p>

悬停或首次点击显示额度，再点切换到「千言问语」。演示使用示例数据，台词来自本地，不消耗模型额度。

</details>

<details>
<summary><b>查看两个版本的设置面板</b></summary>

<p align="center">
<img src="docs/qwen-settings.png" width="45%" alt="千问版设置界面预览">
<img src="docs/qoder-settings.png" width="45%" alt="Qoder 版设置界面预览">
</p>

</details>

## 检查更新

在千问版或 Qoder 版的 **设置 → 检查更新** 中手动查询 GitHub 最新正式版。发现新版本会打开[发布页](https://github.com/wenhe824/qwen-desktop-pet/releases/latest)，请选择对应版本的 EXE。没有新版本会提示当前版本号。检查失败时可以选择直接访问发布页。挂件不会自动下载、安装或替换文件。

## 额度没有更新？

- **千问**　打开千问 Go! 右上角「我的积分」，保持面板可见，再点「同步窗口」。文字识别需要 Windows 中文 OCR 支持。
- **Qoder**　先在客户端打开「我的用量」并刷新，再点挂件的「同步窗口」。紫色进度条显示套餐内余额，青绿色进度条显示资源包余额。两项独立计算。资源包只读取本机用量日志中的 addOnQuota，有总量且已用完时显示 0%，缺失或无效时隐藏。超过 24 小时的用量记录不会作为新读数。客户端格式发生变化时，识别可能失败。
- **手动记录**　点「记一笔」，输入剩余百分比 `68` 或剩余量与总量 `1200/2000`。已保存的历史读数带有时间，请以客户端实际显示为准。
- **找不到挂件**　切回对应客户端，检查是否暂停跟随。若开启了鼠标穿透，从托盘进入设置，点击「唤回千问大小姐」。

## 本地数据与卸载

仅在点击「检查更新」时请求 GitHub 公开发布信息，不附带本机额度、账号或日志。额度解析在本机完成。千问版读取 `%LOCALAPPDATA%\Qianwen\User Data\Default\Local Storage\leveldb` 中的 `points-account`，OCR 只处理积分面板上方区域。Qoder 版读取 `%APPDATA%\com.qodercn.app.stable\logs\<会话>\main.log` 的用量摘要。挂件不上传缓存、日志或截图。设置和最近的用量摘要会写入本机 `settings.json`。

| 版本 | 安装目录 | 当前用户 Run 启动项 |
| --- | --- | --- |
| 千问 | `%LOCALAPPDATA%\QwenGirlWidget` | `QwenGirlWatchdog` |
| Qoder | `%LOCALAPPDATA%\QoderGirlWidget` | `QoderGirlWatchdog` |

**升级**　先关闭旧版的启动绑定并退出挂件，再运行新版并按需重新绑定。原有设置目录不变。

**卸载**　关闭启动绑定，退出挂件及托盘守护程序。删除下载的 EXE 和对应安装目录即可。需要保留配置时请先备份 `settings.json`。

## 从源码构建

Windows 10 / 11 x64，使用 Windows PowerShell 5.1 和系统自带的 .NET Framework 4.8 编译器。保留两个项目与 `shared/`、`qwen-desktop-pet-assets/` 的相对位置。

```powershell
# 编译两个版本，执行自检，生成 EXE、合集与 SHA-256 清单
.\tools\package.ps1

# 或单独编译一个版本，产物在对应目录
.\qwen-desktop-pet\build.ps1
.\qoder-desktop-pet\build.ps1
```

合集位于 `dist\v1.0.7\`。用 `Get-FileHash .\QwenLady-All-v1.0.7.zip -Algorithm SHA256` 与发布页的 [SHA256SUMS.txt](https://github.com/wenhe824/qwen-desktop-pet/releases/download/v1.0.7/SHA256SUMS.txt) 对照。自行重新编译的文件可能因编译时间等因素产生不同哈希。

<details>
<summary><b>调试参数与反馈</b></summary>

建议用 `build.ps1 -Console` 构建控制台版本，方便查看输出。

| 参数 | 作用 |
| --- | --- |
| `--self-test` | 测试数据解析、版本比较、启动重试和设置读写，退出码 0 表示通过 |
| `--quota-cache-test` | 千问版检查缓存，仅输出额度摘要或无有效缓存提示 |
| `--quota-test` | 千问版测试积分面板，Qoder 版测试用量日志与窗口文字 |
| `--settings` | 启动时打开设置 |
| `--bind` / `--bind-only` | 配置绑定，后者不立即启动守护 |
| `--watch` / `--unbind` | 启动守护或取消绑定 |
| `--diagnostic` | 写入启动诊断日志 |

[反馈问题](https://github.com/wenhe824/qwen-desktop-pet/issues/new) 时请说明系统版本、客户端版本、所用挂件版本和复现步骤。请勿上传完整日志、账号缓存或未经遮挡的个人信息。

</details>

## 署名与许可

在两个版本的 **设置 → 关于与开源许可** 中，均可离线查阅项目说明、隐私说明、两份许可正文、素材记录和第三方致谢。单独下载 EXE 也包含这些内容。

| 内容 | 许可与来源 |
| --- | --- |
| 程序代码 | 雯何（wenhe824），[MIT 许可全文](LICENSE) |
| 原始角色形象 | [ZipZipPipe](https://space.bilibili.com/4168597)，原始权利归相应权利人 |
| 设定图补全部分 | [lmy414/ai-chan-sheets](https://github.com/lmy414/ai-chan-sheets) · [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/deed.zh-hans) · [协议全文](LICENSES/CC-BY-NC-SA-4.0.txt) |
| 本项目立绘与预览 | [美术素材来源、改动和使用范围](ASSETS.md) |
| 设计参考与运行环境 | [第三方声明及致谢](THIRD_PARTY_NOTICES.md) |

### 原作者公开声明

ZipZipPipe在 [B 站《“亿万”身家的她们》](https://www.bilibili.com/video/BV1bARXBYEZz/) 简介中写道：

> 总之我的图都是开源的……想拿去再创作什么的我也无所谓了。

在 [Pixiv《AI娘化》](https://www.pixiv.net/artworks/148186519) 的作品说明中，作者写道：

> 作为保存用，方便所有人取用，需要标注作者，不可商用。

本项目署名原作者，免费提供非商业同人挂件。上述表述支持取用与再创作，未专门说明将衍生立绘嵌入公开下载的 EXE 或单独分发素材包的许可范围。作者在[《大AI和小AI们》](https://www.bilibili.com/video/BV1tE9XBbErS/)中提及 Qwen，其中关于鲸鱼娘的 CC 声明仅针对 DeepSeek 形象。

**MIT 许可只覆盖代码。** 请勿据此推断可以商用或再分发角色立绘。原文链接也可在「设置 → 关于与开源许可 → 美术素材」中打开。

<details>
<summary>查看「关于与开源许可」窗口</summary>

<img src="docs/sources.png" width="620" alt="原作者声明和 B 站、Pixiv 出处按钮">
<img src="docs/about.png" width="620" alt="千问大小姐的项目、隐私和许可说明窗口">

</details>
