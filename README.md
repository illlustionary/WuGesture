<div align="center">

# WuGesture

**Windows 鼠标手势与边缘操作工具** —— 按住右键或中键划一笔，就能执行快捷键、控制窗口、调节音量亮度或启动程序；屏幕四角、四边、边缘滚动和边缘点击也能分别绑定动作。

支持 8 方向与多笔画组合、鼠标键 / 滚轮修饰、全局 / 分类 / 程序三级规则、可被手势和边缘操作复用的动作库，以及触发角、摩擦边、边缘滚动、边缘点击四类边缘操作；并可通过扩展插件提供额外动作（首个官方插件为任务栏控制）。界面遵循 Material Design 3，提供浅色 / 深色与自定义配色。

[![release](https://img.shields.io/github/v/release/illlustionary/WuGesture?color=4c8eda&label=release)](https://github.com/illlustionary/WuGesture/releases)
[![CI](https://img.shields.io/github/actions/workflow/status/illlustionary/WuGesture/ci.yml?branch=main&label=CI)](https://github.com/illlustionary/WuGesture/actions)
![platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)

</div>

<p align="center"><img src="docs/images/yanshi.gif" width="720" alt="使用中的手势提示与轨迹线"></p>

手势轨迹实时跟随鼠标，匹配到规则后会在鼠标所在屏幕底部显示命中的动作名；轨迹和提示绘制在透明覆盖层上，鼠标穿透、不抢焦点，底层应用照常操作。

<p align="center"><img src="docs/images/global-rules.webp" width="720" alt="全局手势规则列表：名称、手势组合与执行命令"></p>

全局规则页一行一条规则，直接展示名称、完整手势组合（鼠标键、修饰键与滚轮）和所引用动作的命令摘要；双击行、点手势列或点命令列即可编辑，列表标题右侧的内联搜索还能按名称、手势或命令过滤。

## 目录

- [功能特性](#功能特性)
- [界面导览](#界面导览)
- [下载与安装](#下载与安装)
- [快速上手](#快速上手)
- [数据与配置文件](#数据与配置文件)
- [常见问题](#常见问题)
- [从源码构建](#从源码构建)
- [项目结构](#项目结构)
- [开发文档](#开发文档)
- [持续集成与发行](#持续集成与发行)
- [许可](#许可)
- [致谢](#致谢)

## 功能特性

### 手势与规则

- **右键 / 中键手势**：8 方向识别，支持多笔画组合，单次手势最多 12 段；先按下的右键或中键就是这一笔的触发键。
- **鼠标键修饰**：绘制过程中点一下左键或另一个鼠标键，会一直作为这一笔的修饰；触发键和修饰键都由录制自动识别，左键只能做修饰、不能起手。同一个方向配合不同修饰可以绑定不同动作。
- **方向 + 滚轮修饰**：按住右键或中键先绘制方向手势，再继续按住滚动滚轮，即可把滚轮上/下作为修饰符匹配另一套规则；方向留空时也能按住直接滚动。每条滚轮规则可选择「每格连续执行」或「松开时执行一次」，适合连续调节音量、亮度或只触发一次的动作。滚轮使用后会吞掉点击重放；按住手势键期间左/右/中键点击和滚轮都不会传给目标应用（未配置滚轮规则时滚动被忽略），暂停或录制期间仍保持正常滚动。滚动期间轨迹和窗口提示保持显示，滚轮方向变化时提示会实时切换到对应规则。
- **三级作用域**：全局规则、分类规则、程序规则各自独立；同一手势冲突时按「程序 → 分类（按应用的分类顺序）→ 全局」优先。
- **不会误吞单击**：位移不足、未构成手势时，会把原本的右键/中键单击重放给目标窗口，右键菜单正常工作；修饰键点击不补发。
- **目标窗口可选**：动作作用于「手势起始窗口」或「当前窗口」，适配切换焦点式的用法。
- **灵敏度可调**：0–200% 连续滑块，越高越容易识别出方向与转角，中等值适合大多数鼠标。

<p align="center"><img src="docs/images/rule-editor.webp" width="720" alt="手势编辑弹窗：名称、手势录制、滚轮修饰与执行命令"></p>

在规则列表里点手势按钮就能打开上面的弹窗，重新录制方向手势、改名称，或者选择「执行动作」引用；仍可选择滚轮修饰与触发方式。手势区域是与快捷键一致的文本式录制控件（显示「点击录制手势 / 录制中… / 右键 ↑ ←」），没有单独的开始录制按钮。命令本身不在手势弹窗里编辑，而是到动作库页，或在引用时通过内嵌的「新建动作」弹窗创建。触发键和修饰键由录制自动识别，不需要手动选择。弹窗打开期间手势和边缘操作会暂停，关闭后自动恢复。

### 动作类型

| 类型 | 可用动作 |
| --- | --- |
| 快捷键 | 任意组合键（Ctrl / Alt / Shift / Win），支持功能键与字母数字键 |
| 窗口控制 | 置顶 / 取消置顶、最大化 / 还原、最小化、关闭窗口 |
| 音量控制 | 音量 +、音量 −、静音 |
| 亮度控制 | 亮度 +、亮度 − |
| 程序 | 启动程序，或打开文档、快捷方式、批处理、脚本等任意文件，参数按顺序传入 |
| 扩展 | 由已安装的扩展插件提供动作，如任务栏控制插件的隐藏 / 显示 / 切换任务栏 |

窗口控制只会作用于真正的应用窗口，桌面、任务栏、任务视图、Alt+Tab、开始菜单、搜索等 Shell 界面会被跳过，避免把桌面或 Shell 最小化。

### 动作库与复用

动作不再只附属于某一条规则，而是集中放在「动作库」里，由手势规则和边缘操作共同引用：

- **共享动作**：同一个快捷键、窗口控制、音量亮度或程序命令只需维护一份；在动作库里修改后，所有引用它的手势和边缘操作同步更新。
- **引用位置**：动作列表显示每条动作被引用的次数，点击即可查看具体是哪些手势规则和边缘操作，并直接跳转到对应页面打开编辑弹窗。
- **随手新建**：手势和边缘弹窗的「执行动作」是命令面板式选择器，支持搜索和最近使用，首项固定为「＋ 新建动作」；在内嵌弹窗保存后自动写回当前规则，名称和命令都相同的动作会直接复用，不会产生重复条目。
- **删除保护**：仍被引用的动作不能直接删除；删除手势后如果它是某个动作的最后一个引用，会再询问是否把这个动作从动作库一并清理。

### 边缘操作

手势之外，屏幕边缘也可以直接触发动作，每个位置都能单独绑定动作与参数：

- **触发角**：屏幕四角，鼠标移入角落后触发一次，离开再进入可再次触发。
- **摩擦边**：屏幕四条边，贴着边缘来回摩擦指定次数（默认 4 次）后触发，离开边缘后复位。
- **边缘滚动**：光标停在屏幕边缘滚动滚轮时触发（例如切歌、切标签页），命中动作时同样显示名称提示。
- **边缘点击**：在屏幕边缘贴边按下左键 / 中键 / 右键后原地松开（位移不超过 6px）触发；感应宽度可在 1–16 物理像素间调整（默认 5），距离屏幕边缘越近越容易命中。

边缘点击和边缘滚动页顶各有一个全局提示开关，并且可以对每条动作单独选择「跟随全局 / 始终显示 / 不显示」。边缘点击的提示在按下时立即显示动作名称，原地松开触发后按提示设置淡出。

边缘操作与手势规则互相独立，也可以在排除项里对单个程序关闭边缘操作。

<p align="center"><img src="docs/images/edge-actions.webp" width="720" alt="触发角：屏幕四角分别绑定动作"></p>

四个角、四条边、每条边的左 / 中 / 右键和每个滚动方向都能单独绑定动作，上图即为四角各自绑定快捷键的配置。

### 扩展

- **扩展动作插件**：安装扩展后可以在动作库中创建「扩展动作」，和内置动作一样绑定到手势规则或边缘操作；也可以在「设置 > 扩展」页启用、禁用、手动执行或卸载扩展。
- **插件商店与浏览**：扩展页分为「已安装」与「可浏览」两个页签；「可浏览」从官方插件仓库的 `catalog.json` 索引列出可用插件（名称、版本、关键词标签），点「详情」查看作者、许可与完整描述，点「安装」由宿主下载并校验后安装，安装完成会自动重载扩展列表，无需手动重载。也可点击「刷新索引」重新获取列表；已安装的扩展在详情页可执行动作、打开扩展目录或卸载（卸载需在详情页内二次确认，确认后删除该扩展目录）。
- **独立目录与失败隔离**：扩展放在 `%AppData%\WuGesture\extensions\<id>\`（便携模式为 `<程序目录>\extensions\<id>\`），每个扩展在独立可回收的加载上下文中运行；清单错误、契约版本不符或加载失败只影响该扩展自身，不会影响宿主或其他扩展。
- **官方插件**：首个官方插件为任务栏控制（完全隐藏 / 显示 / 切换任务栏），插件源码与扩展开发指南维护在独立仓库，通过 [`WuGesture.Extensibility`](src/WuGesture.Extensibility) 契约 SDK 对接（与宿主同为 AGPL-3.0-only）。
- **安全提示**：扩展以完全信任方式在宿主进程内运行，没有沙箱隔离，仅安装可信来源的扩展；商店安装只接受索引声明且下载地址为 `github.com` HTTPS 的插件包，并在解压前校验 SHA256、校验包内清单的 id 与版本同索引一致。

### 可视化反馈

- **轨迹线**：可分别设置「未匹配」与「已匹配」两套颜色、粗细和不透明度。
- **手势提示**：命中规则后显示动作名，可配置字体、字号、文字/背景色、透明度、宽度、高度、圆角、底部偏移，以及停留与淡出时长；宽度可自适应文字。
- **音量 / 亮度提示**：调节时显示带图标和轨道的 OSD，支持居中、顶部居中、底部居中、四角共 7 种位置预设，尺寸、圆角、配色、偏移和淡出都可调。
- 三者复用同一个全虚拟桌面透明分层窗口，各自独立生命周期与透明度，互不干扰。

### 应用行为

| 选项 | 说明 |
| --- | --- |
| 开机自启动 | 默认关闭；开启后随系统后台启动，不弹出配置窗口 |
| 启动时显示配置窗口 | 关闭后以后台方式驻留托盘，可从托盘打开 |
| 启动模式 | 普通启动（默认）、管理员启动、跳过 UAC 管理员启动；保存后下次启动生效。管理员启动在 UAC 中拒绝会直接退出；跳过 UAC 首次启用时会创建一个最高权限计划任务 |
| 全屏时禁用手势 / 边缘操作 | 两个开关独立，适合全屏游戏与播放器 |
| 在桌面禁用鼠标手势 | 在桌面空白处和图标上不响应手势，其他窗口不受影响 |
| 关闭按钮 | 最小化到托盘（默认）、最小化到任务栏、直接关闭 |
| 目标窗口 | 起始窗口（默认）或当前窗口 |

托盘菜单提供「打开配置」「暂停 / 恢复手势」「退出」；双击托盘图标只做置顶激活，不会重建配置窗口。

### 配置与同步

- **本地备份**：在「设置 > 备份&恢复」里导出/导入 JSON，导入前会再次确认覆盖；恢复默认会重置轨迹线、提示窗、手势灵敏度、应用行为、排除项、WebDAV 和更新设置，不动手势规则、分类、程序和边缘操作。
- **WebDAV 同步**：测试连接成功后，可把当前配置保存到远端或从远端恢复。
- **自动更新**：默认以 Gitee 为首选源，同时比较 GitHub 的发行版并取版本较高者；下载完成后校验发行说明里的 SHA256，退出后由脚本替换文件并重启；配置窗口在后台时通过系统通知提醒新版本。
- **单实例**：重复启动只会唤醒已运行实例的配置窗口；`WuGesture.exe --exit` 可在不新建窗口的情况下请求退出。

## 界面导览

左侧是规则与设置的导航，右侧是编辑区：

| 分组 | 页面 | 用途 |
| --- | --- | --- |
| 规则 | 全局 | 所有应用通用的默认手势 |
| 规则 | 分类 / 程序 | 按分类或具体进程覆盖规则、维护归属关系 |
| — | 动作库 | 手势与边缘操作共享的动作，查看引用位置、内联改名 |
| 边缘 | 触发角 / 摩擦边 / 边缘滚动 / 边缘点击 | 屏幕边缘的快捷操作 |
| — | 排除项 | 不响应手势的程序，可单独关闭其边缘操作 |
| 设置 | 外观&提示 | 主题&外观（浅色 / 深色 / 跟随系统，配色来源与调色板，MD3 经典 / Expressive 胶囊 / Fluent 轻量三套界面风格，线性与填充图标随风格切换）、侧栏、轨迹线、手势提示、音量&亮度提示 |
| 设置 | 应用行为 | 手势灵敏度、应用行为（启动方式、全屏行为） |
| 设置 | 扩展 | 「已安装 / 可浏览」两个页签、插件索引刷新与安装、扩展详情（完整描述、关键词、启用开关、动作执行、打开扩展目录、二次确认卸载）、重载、安全提示 |
| 设置 | 备份&恢复 | 导出、导入、WebDAV 备份与恢复、恢复默认 |
| — | 关于&更新 | 版本、更新设置（更新源、自动检查与系统通知）、发行说明、检查更新 |

全局、分类、程序和动作库页都支持列表内联搜索（默认只显示一个搜索图标，悬浮、聚焦或输入后展开）；规则搜索匹配名称、手势和命令摘要，动作库搜索匹配名称和命令摘要。规则页还支持录制手势、应用选择器与窗口拾取、程序列表拖拽排序，以及通过侧栏底部对话框调整规则生效顺序；侧栏底部还提供主题切换和全局快速搜索。

<p align="center"><img src="docs/images/settings-trail.webp" width="720" alt="轨迹线设置：顶部实时预览与颜色、粗细、透明度"></p>

轨迹线、手势提示、音量/亮度提示三个页面都是「顶部实时预览 + 下方参数」，拖动滑块时能直接看到改动效果。

## 下载与安装

### 系统要求

| 项目 | 要求 |
| --- | --- |
| 系统 | Windows 10 / 11 x64 |
| 运行时 | [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0/runtime)（必需，发行包为 framework-dependent） |
| 浏览器组件 | [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)（Win11 通常已自带；缺失时应用会给出下载引导） |

### 安装

1. 从 [GitHub Releases](https://github.com/illlustionary/WuGesture/releases) 或 [Gitee 镜像](https://gitee.com/neko_nya/WuGesture/releases) 下载 `WuGesture-v<版本>-windows-x64.zip`；
2. **完整解压**到任意目录（不要直接在压缩包里运行）；
3. 运行根目录的 `WuGesture.exe`。

想先看界面可以打开 [在线预览站点](https://illlustionary.github.io/WuGesture/)：介绍页展示功能与截图，[在线体验](https://illlustionary.github.io/WuGesture/demo/) 可直接在浏览器里打开配置界面（示例数据，刷新即重置；手势录制、自动更新、WebDAV 等桌面功能不可用）。

覆盖升级时退出应用后直接替换整个目录即可；也可以让应用内更新自动完成。卸载时删除程序目录，再按需清理下面列出的用户数据目录。

## 快速上手

1. 首次启动会打开配置窗口，默认已配好常用手势（右键 ← 返回、→ 前进、↑ 复制、↓ 粘贴、↓→ 关闭窗口、↙ 最小化、↓← Enter、↗ 最大化/还原）和边缘动作（左上/右上角 Win+Tab、左下角 Win、右侧摩擦边任务管理器、右侧滚轮音量、顶部滚轮亮度），可直接按住右键划动试用；这些都可以在「全局」和「边缘」页修改或关闭。
2. 在「全局」页点击新增规则，直接录制手势（触发键和修饰键会自动识别），或把「滚轮修饰」设为向上 / 向下；然后在「执行动作」里引用动作库中的命令，没有合适的就点「＋ 新建动作」当场创建。
3. 想让某些手势只在特定程序里生效，就在「程序」页添加该程序并新建规则；也可以先建分类，再把多个程序归入分类。
4. 多个手势或边缘操作要执行同一条命令时，到「动作库」统一维护，动作列表里能看到每条动作被引用的位置。
5. 手势轨迹不显示或误触发时，到「设置 > 应用行为 > 手势灵敏度」调整，或在「设置 > 外观&提示 > 轨迹线 / 手势提示」里改视觉反馈。
6. 把配置导出或同步到 WebDAV，换机器时导入即可。

## 数据与配置文件

| 路径 | 内容 |
| --- | --- |
| `%AppData%\WuGesture\wugesture.settings.json` | 主设置：手势规则、动作库、分类、程序、边缘操作、界面与行为设置、WebDAV 与更新设置，以及配置窗口的位置与大小（`windowState`，不参与导出/导入） |
| `%AppData%\WuGesture\wugesture.settings.backup-<时间戳>.json` | 原子替换失败时保留的上一份设置文件 |
| `%AppData%\WuGesture\extensions\<id>\` | 已安装的扩展插件（便携模式下为 `<程序目录>\extensions\<id>\`），可在扩展页卸载或删除对应目录 |
| `%TEMP%\WuGesture\extension-install\`、`%TEMP%\WuGesture\removed-extensions\` | 商店安装的临时解压目录（安装结束即清理）与卸载回收目录（扩展目录被占用无法立即删除时的临时兜底位置） |
| `%LocalAppData%\WuGesture\WebView2` | WebView2 浏览器配置目录 |
| `%LocalAppData%\WuGesture\logs` | 应用日志（排查启动、更新、覆盖层问题） |
| `%LocalAppData%\WuGesture\updates` | 自动更新下载的安装包与临时文件 |
| `%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json` | 便携模式更新期间暂存的配置文件（更新完成后清理，异常中断时下次启动自动恢复） |

主设置写入采用「临时文件 + 原子替换」，断电或崩溃不会留下被截断的 `wugesture.settings.json`。

在「设置 > 备份&恢复」启用便携模式后，`wugesture.settings.json` 直接放在程序根目录（与 `WuGesture.exe` 同级，不再使用 `data` 子目录）；便携模式支持应用内更新，更新替换安装目录期间会先把配置文件暂存到 `%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json`，启动新版本前复制回安装根目录并校验，失败回滚同样恢复，异常中断时下次启动最早期自动兜底恢复；日志、WebView2 缓存等仍留在 `%LocalAppData%\WuGesture`。

## 常见问题

<details>
<summary>全屏游戏里看不到轨迹和提示，但手势仍然生效</summary>

手势识别走的是系统全局低级鼠标钩子，和绘制层完全独立，所以「功能正常、画面不可见」是预期现象。看不到绘制通常有两种原因：

- **独占全屏 / 独立翻转**：游戏直接接管显示输出，DWM 合成被旁路，任何分层窗口都无法叠加。这类情况属于系统限制，只能让游戏改用无边框全屏。
- **TopMost 层级顺序**：覆盖层只在创建时置顶，且从不激活，因此在置顶层里不会自行上浮。现在会在每笔手势开始时重新把它插到最顶层，晚于覆盖层启动的置顶窗口不会再长期压住它。

</details>

<details>
<summary>某个程序里手势没反应</summary>

先检查它是否在「排除项」里，以及是否开启了「全屏时禁用手势」。以管理员身份运行的程序如果 WuGesture 是普通权限，系统会限制跨权限级别的输入注入，可在「应用行为」里把启动模式改为「管理员启动」或「跳过 UAC 管理员启动」后重启。

</details>

<details>
<summary>更新完某个程序后立刻打开，它压住了手势轨迹</summary>

这就是上面第二种情况，已经修复；升级到最新版本后无需再重启 WuGesture。

</details>

<details>
<summary>怎么备份 / 换电脑迁移</summary>

「设置 > 备份&恢复」导出 JSON，新机器上导入即可。导出不含窗口位置和大小。也可以配置 WebDAV 后在两台机器间同步。

</details>

<details>
<summary>提示缺少 .NET 或 WebView2</summary>

按提示安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0/runtime) 或 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) 后重新启动。发行包不内置 .NET 运行时。

</details>

<details>
<summary>怎么彻底退出</summary>

托盘菜单「退出」，或在命令行执行 `WuGesture.exe --exit`。关闭按钮的默认行为是最小化到托盘，可在「设置 > 应用行为」改为直接关闭。

</details>

<details>
<summary>扩展目录在哪里，怎么安装扩展</summary>

在「设置 > 扩展」的「可浏览」页签可以从官方插件索引浏览并点击「安装」，宿主会自动下载、校验并安装，完成后自动重载扩展列表；没有待发布索引时会提示暂时无法获取。也可以手动安装：把扩展文件夹（包含 `extension.json` 与插件程序集）放入 `%AppData%\WuGesture\extensions\<扩展 id>\`，开启便携模式时放入 `<程序目录>\extensions\<扩展 id>\`，然后在扩展页点击「重载」即可识别；点击「打开扩展目录」可直接定位该目录。卸载时在已安装扩展的详情页点击「卸载」并在展开的确认区点击「确认卸载」（宿主会删除对应扩展目录），也可以手动删除该目录后重载；已引用该扩展的动作和规则会保留，但会标记为不可用。

</details>

<details>
<summary>安装扩展安全吗</summary>

扩展以**完全信任**方式在 WuGesture 进程内运行，没有沙箱或权限隔离，可以执行与宿主相同的操作，因此仅应安装可信来源的扩展。从插件商店安装时，下载与校验只由宿主执行：索引来自官方插件仓库 GitHub Releases 中最新已发布且包含 `catalog.json` 资产的版本，插件包下载地址必须是 `https://github.com/...`，下载后校验 SHA256、拒绝不安全的解压路径，并在安装前校验包内 `extension.json` 的扩展标识与版本均与索引一致；手动放入扩展目录的文件不经过这些校验。单个扩展加载或执行失败不会影响宿主和其他扩展；禁用、重载、卸载扩展或退出宿主时，宿主会调用扩展的 `Dispose` 让其恢复自己改动过的系统状态。

</details>

## 从源码构建

### 环境

- Windows 10/11 x64
- .NET 10 SDK
- Node.js 22 + pnpm（`corepack enable` 即可）
- 桌面端：C# / WinForms / WebView2；前端：Vue 3 + Vite

首次准备前端依赖：

```powershell
cd src\WuGesture.App\Web
pnpm install
```

### 运行

```powershell
dotnet run --project src\WuGesture.App\WuGesture.App.csproj
```

前端源码改动后，桌面工程会在构建时自动执行 `vite build`，无需单独启动 dev server；只调界面时也可以在 `src\WuGesture.App\Web` 下运行 `pnpm dev`，浏览器里以预览模式打开。

### 构建

```powershell
dotnet build WuGesture.slnx
```

如果只安装了 .NET 运行时、SDK 装在用户目录（例如用 `dotnet-install.ps1` 装到 `%USERPROFILE%\.dotnet`），系统 `dotnet` 命令不会自动发现它，直接指定该 SDK 的可执行文件：

```powershell
%USERPROFILE%\.dotnet\dotnet.exe build WuGesture.slnx
```

### 测试与格式

```powershell
dotnet test WuGesture.slnx
dotnet format WuGesture.slnx --verify-no-changes

cd src\WuGesture.App\Web
pnpm test
pnpm format:check
```

### 打包

```powershell
.\scripts\package-debug.ps1                                  # 调试包，不需要版本号
.\scripts\publish-app.ps1                                    # 通用发布到 artifacts\publish
.\scripts\draft-release-notes.ps1 -NextVersion vX.Y.Z        # 由提交生成附注标签说明草稿
.\scripts\tag-release.ps1 -Version vX.Y.Z                    # 用草稿创建附注标签并推送发行
.\scripts\package-release.ps1 -Version vX.Y.Z                # 发行包 + RELEASE_NOTES.md
```

打包脚本会关闭正在运行的 WuGesture、按版本发布（发布输出会清除残留的 `wugesture.settings.json`），并调用 `scripts\verify-package.ps1` 校验必需文件、哈希资源、文件版本且禁止包内出现 `WuGesture/wugesture.settings.json`。`package-release.ps1` 在本地打包和校验全部成功后还会自动调用 `scripts\sync-gitee.ps1`，把 `main` 和所有 `v*` 标签同步到 Gitee（GitHub Actions 中自动跳过，可用 `-SkipGiteeSync` 关闭）。

## 项目结构

```text
WuGesture/
├─ src/WuGesture.App/            桌面宿主（WinForms + WebView2）
│  ├─ Application/               生命周期、托盘、提权重启、WebView 消息、配置协调
│  ├─ GestureEngine/             全局鼠标钩子、手势识别、规则匹配、动作执行、边缘操作
│  ├─ Overlay/                   透明分层覆盖层与轨迹线、提示、OSD 渲染
│  ├─ Configuration/             配置模型、默认值、原子存储与迁移
│  ├─ Extensions/                扩展加载、清单校验、状态管理、动作派发与插件商店索引/安装
│  ├─ Updater/                   自动更新检查、下载与安装
│  ├─ Resources/                 图标等嵌入资源
│  └─ Web/                       Vue 3 + Vite 配置界面
├─ src/WuGesture.Extensibility/  扩展契约 SDK（AGPL-3.0-only）
├─ tests/WuGesture.App.Tests/    .NET 单元测试
├─ tests/WuGesture.TestExtensions/ 扩展测试假插件
├─ scripts/                      发布、打包、覆盖率校验与站点组装脚本
├─ site/                         GitHub Pages 预览站点：产品单页与 demo 包装页
├─ docs/                         架构与发行文档、截图
└─ .github/workflows/            CI、站点部署、共享测试与发行流水线
```

## 开发文档

- [架构说明](docs/architecture.md)：启动流程、手势流水线、性能约束、更新与 WebView2 集成。
- [发行维护](docs/releasing.md)：打包脚本、发行门禁、标签与回滚流程。
- [桌面端项目结构](PROJECT_STRUCTURE.md)：宿主文件与模块位置索引。
- [前端项目结构](src/WuGesture.App/Web/PROJECT_STRUCTURE.md)：前端目录、页面、路由与组件位置索引。

## 持续集成与发行

| 工作流 | 触发 | 内容 |
| --- | --- | --- |
| `ci.yml` | 推送到 `main` / PR | Prettier 检查、前端类型检查、前端 Vitest、`dotnet build -warnaserror`、`dotnet format --verify-no-changes`、带覆盖率的测试与覆盖率下限校验 |
| `test.yml` | 被其他工作流复用 | 同一套测试门禁 |
| `pages.yml` | 推送到 `main` 且改动 `site/`、`docs/images/`、前端、构建脚本或本工作流，或手动触发 | 构建前端与预览站点并部署到 GitHub Pages（`/` 产品单页与 `/demo/` 在线界面预览） |
| `release.yml` | 推送 `v*` 标签 | 先跑测试，再打包、创建 GitHub Release，并把代码与标签镜像到 Gitee、创建 Gitee Release |

发行步骤：确认 `main` 通过 CI 后，生成并改写发行说明草稿，把最终正文交给用户审查确认，确认后创建附注标签并推送。

```powershell
.\scripts\draft-release-notes.ps1 -NextVersion vX.Y.Z
# 审核并改写 release-notes\vX.Y.Z.md，删除顶部 HTML 注释与末尾「参考」区
# 把最终正文完整展示给用户，确认无误后再执行下一步
.\scripts\tag-release.ps1 -Version vX.Y.Z
# 需要时同步 main
git push origin main
```

更新说明取自附注标签正文，不进入提交历史；草稿保留在本地 `release-notes/`（已被 `.gitignore` 忽略），不会进入远程。`tag-release.ps1` 会从草稿文件正文读取说明创建附注标签并推送（`-SkipPush` 只打本地标签）。`package-release.ps1` 要求标签为附注标签且正文非空，否则在构建前中止；ZIP 的 SHA256 会自动追加到说明末尾；测试不通过时不会产生任何发行版。依赖更新由 `.github/dependabot.yml` 每周分组提交。

## 贡献

欢迎提交 Issue 和 PR。提交前请确保：

- `dotnet build WuGesture.slnx` 无警告；
- `dotnet test WuGesture.slnx` 与 `pnpm test` 全部通过；
- `dotnet format WuGesture.slnx --verify-no-changes` 和 `pnpm format:check` 无差异；
- 涉及结构、启动流程、配置、构建发布、WebView 消息或核心模块职责的改动，同步更新对应的 `PROJECT_STRUCTURE.md`。

## 致谢

- 界面图标基于 [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons)（MIT License，包含线性 Regular 与填充 Filled 两套，来源与图标对照见 `src/WuGesture.App/Web/src/assets/fluent/NOTICE.md`）。
- 部分代码与实现思路参考了 [yingDev/WGestures](https://github.com/yingDev/WGestures)。
- 配置界面使用 [Vue 3](https://vuejs.org/)、[Vite](https://vite.dev/) 与 [UnoCSS](https://unocss.dev/)。
- 桌面宿主基于 WinForms 与 [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/)。

## 许可

Copyright (C) 2026 illlustionary。WuGesture 宿主项目以 [GNU Affero General Public License v3.0（AGPL-3.0-only）](./LICENSE.txt) 发布。你可以自由使用、修改和分发，但修改后的作品在通过网络向用户提供服务时，也需要按相同许可公开对应源码。

扩展契约 SDK [`src/WuGesture.Extensibility`](src/WuGesture.Extensibility) 与宿主同为 AGPL-3.0-only（见 [`LICENSE.txt`](./LICENSE.txt)），随宿主发行包提供 `WuGesture/WuGesture.Extensibility.dll`；插件仓库编译时引用宿主仓库的 `src/WuGesture.Extensibility` 工程，或从发行 ZIP 取该 dll。官方插件仓库同样采用 AGPL-3.0-only。第三方资源（如 Fluent UI System Icons）仍适用各自的许可，见「致谢」。
