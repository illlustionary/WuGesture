# 项目结构

这是 `WuGesture` 的项目地图。每次修改前先阅读；只要改动影响项目布局、启动流程、配置、构建/发布行为，或核心模块职责，就要同步更新这里。

## 产品方向

`WuGesture` 是一个 Windows 鼠标手势应用；桌面宿主工程目录仍沿用 `WuGesture.App` 命名。

当前目标：

- 原生后端负责全局鼠标钩子、手势识别、规则匹配和动作执行。
- WebView2 前端负责配置界面，当前是独立的 Vue3 + Vite 工程，构建产物由桌面宿主加载。
- 手势使用 8 个方向。
- 手势类型包含方向手势、鼠标键修饰和滚轮修饰：按住右键/中键先绘制方向手势，绘制中点一下左键或另一个鼠标键会粘滞为本次手势的修饰，再继续按住滚动滚轮可把滚轮上/下作为修饰匹配另一套规则；方向为空时也可直接按住滚动。触发键由先按下的右键/中键决定，左键只能做修饰；规则身份由作用域 + 触发键 + 修饰键集合 + 方向路径 + 滚轮修饰共同决定。滚轮规则可选择每格连续执行或松开按键时执行一次；使用过滚轮的会话不会再重放右键/中键点击；按住手势键期间左/右/中键和滚轮一律由手势吞掉，不会传给目标应用，只有配置了对应滚轮修饰规则时才进一步参与规则匹配。
- 动作当前支持快捷键、窗口控制、音量控制、亮度控制和运行程序；快捷键通过 `SendInput` 执行，窗口控制通过 Win32 窗口 API 执行，音量通过 Core Audio API 执行并带按键回退，静音状态下执行音量增减会先取消静音，亮度按手势所在显示器定位目标屏：优先通过 DDC/CI（读写自检与回读校验）调节，DDC 不可写时仅对匹配 WMI 亮度实例的内置屏走 WMI，两者都不可用或写入失败时用手势提示样式提示当前显示器不支持系统亮度调节，不降级到 Gamma 等软件调光。程序动作在后台队列启动或打开所选文件：`.exe`/`.com` 直接启动，其他类型（文档、快捷方式、批处理、脚本）交给 Shell 用默认关联程序打开，参数按配置顺序传入。动作统一存放在全局动作库，规则和边缘操作通过 `actionId` 引用，可在多处复用同一动作；动作库页可查看引用位置，删除规则后若动作已无引用会询问是否一并清理。
- 规则当前支持 `global`、`category` 和 `app` 作用域；程序可按关联顺序归属多个分类，分类同手势时越靠前的关联优先级越高，`app` 规则仍高于分类和全局规则。
- 边缘操作是独立的全局配置，支持触发角、摩擦边、边缘滚动和边缘点击；配置页用一张屏幕示意图把四角和四边的设置入口放到对应位置，右侧动作列表保留同样的入口。边缘点击可在按下时显示与手势相同的动作名称提示，边缘滚动在命中滚动动作时也显示同名提示；两者都支持全局开关和每条动作的“跟随全局 / 始终显示 / 不显示”三态。
- UI 设置里的轨迹线、手势提示和音量/亮度 OSD 都支持单独关闭，运行时会按对应 `uiSettings` 节点的 `enabled` 决定是否显示；绘制方向手势时若当前路径尚未匹配到任何规则，手势提示弹窗只显示已绘制路径的方向箭头（↑↗→↘↓↙←↖，随方向变化更新），匹配到规则后恢复显示规则名与手势路径，未匹配松手后提示弹窗与轨迹线都在同一帧立即消失（不等待显示/淡出时长，无配置开关），命中规则的提示仍按原逻辑停留/淡出，边缘操作、录制态、滚动提示和音量/亮度 OSD 不受影响；配置界面外观支持跟随系统、浅色和深色主题，以及 8 套预设、自定义取色和跟随 Windows 强调色三种配色来源，并提供「MD3 经典 / Expressive 胶囊 / Fluent 轻量」三套界面风格（「设置 > 主题&外观」切换，默认仍为 `default`），用户选择会随主配置同步；界面图标使用 Fluent UI System Icons（MIT）的线性 Regular 与填充 Filled 两套资源，默认（`appearance.iconVariant: 'default'`）未选中/普通图标为空心线性、侧栏导航与列表等当前选中/激活项自动变为实心填充（`AppIcon` 的 `selected` prop）；也可在「主题&外观 > 图标风格」选择「默认 / 跟随界面风格（`auto`，MD3 经典线性、Expressive / Fluent 填充）/ 线性 / 填充」并随配置持久化（手动选择线性/填充后不随界面风格切换改变），`AppIcon.variant` 可显式覆盖；外部浮层（音量提示、亮度提示、手势提示）三者完全独立配置：`uiSettings.levelOsd` 为 `{ enabled, volume, brightness }`（音量与亮度各持完整卡片配置，含独立强调色/偏移/外观/内容/缩放），`gestureHint` 独立；默认跟随界面风格，可手动覆盖为经典 / Expressive / Fluent / 极简胶囊（仅 `follow` 取用界面主题色板，显式 Fluent 与其它造型使用自定义颜色）；音量&亮度提示与手势提示设置页各有「自定义外观…」入口，打开同一个 App 根部全屏模态外观编辑器（不新增路由、不是桌面真实覆盖层），设置页保留启用开关、双预览、定位偏移与入口（不提供外层「外观主题」选择与测试按钮），颜色/尺寸/圆角/透明度/字体字号/路径显隐/时长/classic 行间距/OSD 文字与图标大小/手势提示左右内边距等参数收进编辑器，三对象各自预览与独立「重置」（取代自动尺寸开关），编辑后经 250ms 防抖实时保存（重置确认后立即应用并保存，关闭/Esc/切页/卸载时 flush），底部只保留测试音量/亮度/手势提示按钮；手势提示宽度一律按内容自适应并新增左右内边距 `gestureHint.horizontalPadding`（0–64 DIP，默认 20），`heightPercent` 范围 2–25（默认 5，高度按屏幕高度百分比计算，宿主规则提示最小高度下限 24 DIP），音量/亮度 OSD 尺寸改为独立 `autoWidth`（默认 true，用造型预设宽 classic 260 / expressive 240 / fluent 300 / minimal 300；false 用 `width` 120–480 默认 210）+ `heightPercent`（50–200，默认 100 = 造型预设高度 classic 120 / expressive 220 / fluent 56 / minimal 64 × 百分比），已删除 `height`/`autoSize`（旧 `autoSize` 推断 `autoWidth` 兼容），编辑器宽度/高度行右侧分别提供「自适应宽度」「自适应高度」按钮，圆角拆为 `cornerRadiusFollowPreset` 开关 + 自定义数值（手势提示默认 16、OSD 卡片默认 20，关闭跟随允许 0 直角，旧配置缺布尔字段按旧 0 哨兵/默认值推断）；各设置页滑杆最左端为真实最小值，默认值以滑轨刻度标出（鼠标轨迹 `activeOpacity` 默认 100 仍在最右端）。
- 快捷键键名会按当前键盘布局转换成可读文本（`Oem6` → `]`、`D1` → `1`），所有出现快捷键的位置都支持悬停查看完整组合；配置里仍保存原始虚拟键名，运行时提示、边缘提示和失败通知复用同一份格式化结果。

## 根目录

```text
D:\Desktop\一些项目\WuGesture
├─ AGENTS.md
├─ .editorconfig
├─ .prettierrc.json
├─ Directory.Build.props
├─ Directory.Build.targets
├─ coverlet.runsettings
├─ global.json
├─ .github
│  ├─ actions
│  │  └─ setup-build
│  │     └─ action.yml
│  ├─ dependabot.yml
│  └─ workflows
│     ├─ ci.yml
│     ├─ release.yml
│     └─ test.yml
├─ docs
│  ├─ architecture.md
│  ├─ design
│  │  ├─ assets
│  │  │  └─ stage7
│  │  ├─ gesture-button-modifier-plan.md
│  │  ├─ md3-redesign-plan.md
│  │  ├─ 待办项.md
│  ├─ images
│  ├─ refactor-plan.md
│  ├─ review-findings.md
│  └─ releasing.md
├─ PROJECT_STRUCTURE.md
├─ WuGesture.slnx
├─ README.md
├─ scripts
├─ src
│  └─ WuGesture.App
│     ├─ Application
│     ├─ Configuration
│     ├─ GestureEngine
│     ├─ Overlay
│     ├─ Updater
│     └─ Web
└─ tests
   └─ WuGesture.App.Tests
      ├─ Application
      ├─ Configuration
      ├─ Contracts
      ├─ GestureEngine
      ├─ Overlay
      └─ Updater
```

根目录重要文件：

- `WuGesture.slnx`：.NET 解决方案。
- `README.md`：面向用户的功能介绍、安装与快速上手、配置路径、常见问题，以及从源码构建、项目结构和发行流程概览。
- `docs\architecture.md`：面向开发者的架构说明和 WebView2 集成概览。
- `docs\releasing.md`：面向维护者的本地发布和自动发行流程。
- `docs\review-findings.md`：2026-11-17 全项目审查的历史归档表，记录分级、状态、决策与修复顺序；大部分问题已修复，保留作为历史记录和决策依据。
- `docs\refactor-plan.md`：2026-12-14 代码质量整改计划（分批清单、已完成范围、未排期项、验证命令）；第 1 批已随提交 `a122e3f` 完成，第 2–4 批待办。
- `docs\design\md3-redesign-plan.md`：配置界面 Material Design 3 重构与多主题/动态配色的实施计划书（目标、令牌、组件规范、配置扩展、阶段与验收）；阶段 0–7 已实施，保留作为设计决策、中文密度偏差与 TypeScript 迁移策略（附录 D）的依据。
- `docs\design\gesture-button-modifier-plan.md`：鼠标键修饰与全键拦截的实施计划书（触发键/修饰键模型、吞键矩阵、配置契约、改动清单、UI 文案与验收）；已实施，保留作为吞键矩阵和 D1–D7 决策记录。
- `docs\design\待办项.md`：待办项总表（原 `ui-followup-plan.md`，2026-12-17 改名）：记录 UI 后续优化与缺陷待办的优先级总览、方案决策、实施与验证记录：#1–#16 已完成（弹窗/浮层主题化、OSD 与手势提示样式、菜单结构调整、Fluent 图标与风格、亮度 Bug、便携模式单文件 `wugesture.settings.json`、未匹配方向箭头、启动闪烁、classic 行间距、全屏外观编辑器、启动图标居中、图标默认选项、手势提示超长彩蛋与内置语音，2026-12-17 调整：彩蛋保持默认开启、音效独立开关默认关闭、设置页去掉彩蛋说明并新增「彩蛋音效」）；#17 边缘操作插件化仍在思考；#18 手势预览命中但松键不执行已完成（2026-12-17，短轨迹双门槛不一致与松键规则预览回退）；#19 外观编辑器手势提示预览/宽度内边距/实时保存改造已完成（2026-12-17）；#20 排除项拆分手势与边缘操作双开关已完成（2026-12-17，每行两个独立开关、`disableGestures` 默认 true、旧配置兼容与双开关归属已实现）；#21 隐藏标题栏 + 标题栏与侧边栏同色去边框 + 最大化状态同步已完成（2026-12-17，`appearance.hideTitleBar` 默认关闭、纯隐藏方案不新增拖动区/窗口按钮、标题栏底色取 `surface-container-low`、去除标题栏分隔线与 Win11 DWM 窗口边框、左侧边栏始终贴边直角不内缩而仅右侧主内容容器四角 8px 圆角 + 应用最右侧 3px 留白（标题栏显示/隐藏均生效）、最大化时取消留白与圆角、`window-state` 与 `status.windowMaximized` 同步最大化状态）；已排期计划内待办清零，仅剩 #17 思考中与 #8 /「其它低优先遗留」搁置。
- `docs\design\assets\stage7\`：阶段 7 的静态走查产物——`icon-compare.html`（19 个图标新旧对比 × 14/16/18/20/24px × 浅/深）、`palette-gallery.html`（8 套配色 × 浅/深组件取样）和复现说明。
- `docs\images\`：README 使用的演示 GIF 与界面截图（统一浅色主题、含标题栏的整窗截图）。
- `PROJECT_STRUCTURE.md`：本项目地图。
- `AGENTS.md`：后续会话的代理指令。
- `.gitignore`：忽略构建输出、WebView2 运行时缓存、IDE 状态和发布产物。
- `.editorconfig`：C# / Web / 脚本的仓库级缩进与代码风格约定；正确性/一致性规则 `CA1725`、`CA1806` 保持构建警告，`CA1822`、`CA1838`、`CA1859`、`CA1861` 作为设计/性能建议降级为 `suggestion` 并逐条注明原因，测试目录另行放开 `CA1707` 以下划线命名测试方法。
- `Directory.Build.props`：所有 .NET 工程共用的构建属性，启用 .NET 推荐分析器规则、确定性输出，并在 CI 中开启 `ContinuousIntegrationBuild`。
- `global.json`：固定本仓库使用的 .NET SDK（10.0.403，`rollForward: latestFeature`），避免不同机器和 CI 使用不一致的 SDK 特性。
- `.prettierrc.json`：Web 前端的仓库级 Prettier 格式规则；VS Code 与命令行格式化共用此文件。
- `.github\workflows\ci.yml`：每次推送到 `main`、提交 PR 或手动触发时调用 `test.yml`。
- `.github\workflows\test.yml`：`workflow_call` 测试流程，是构建、格式检查和单元测试的唯一实现；日常 CI 与发行门禁都调用它。环境准备（.NET / Node.js / pnpm 版本、NuGet 与 pnpm 缓存、前端依赖安装）委托给 `setup-build` composite action。
- `.github\actions\setup-build\action.yml`：composite action，集中声明 .NET SDK、Node.js 和 pnpm 版本（输入默认值），配置 NuGet 全局包与 pnpm store 缓存并执行 `pnpm install --frozen-lockfile`，供 `test.yml` 和 `release.yml` 复用。
- `.github\workflows\release.yml`：`v*` 标签触发的打包与发行流程；先跑 `test.yml`，通过后才打包并发布。

## 桌面应用

路径：

```text
src\WuGesture.App
```

技术栈：

- C# / .NET `net10.0-windows`
- WinForms
- WebView2

启动流程：

- `Program.cs` 会在 .NET Host 成功启动后检查 WebView2 Runtime，缺少时显示官方下载引导；随后通过命名互斥体保证单实例运行。启动顺序在 `AppLogger.Initialize()`、单实例互斥体、便携判定/迁移标记和配置读取之前先调用 `PortableUpdateStash.RecoverAtStartup()`（`--task-create` / `--task-delete` / `--task-handover` 辅助模式跳过；若 `%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json` 存在且 exe 根目录配置缺失则复制并校验到 `<exeDir>\wugesture.settings.json`，已存在则保留现有文件，最后清理 stash，失败仅记录日志并保留 stash、不阻塞启动），随后调用 `PortableMode.InitializeAtStartup()`（`--task-create` / `--task-delete` / `--task-handover` 辅助模式跳过）：若存在固定切换标记 `%LocalAppData%\WuGesture\portable-mode.pending`，在初始化任何路径和读取配置前先完成便携模式迁移或回滚并清除标记，失败时记录日志并弹出明确回滚提示；`--restart-relaunch <pid>` 是便携模式切换后的重启参数，新进程先等待旧进程退出（最多 15 秒）再迁移，并在旧实例释放互斥体后接管单实例、强制显示配置窗口（不触发更新完成提示）。配置不可读取、配置目录不可写或配置版本高于当前支持版本时，会在创建主窗口前弹出说明并退出，其他启动异常也会记录日志并提示。再次启动时不会创建第二个实例，而是先将前台切换权限授予已运行实例，再通知它在 UI 线程弹出并激活配置窗口，且等待该 UI 操作通过命名自动重置事件确认或超时后才退出。已有且可见的配置窗口收到单实例唤醒时，会临时关联当前前台线程的输入队列后激活，并在完成后立即解除关联；没有配置窗口时则保持普通启动与恢复流程，避免使用短暂置顶造成焦点回退。开机自启动会带 `--startup` 内部参数，始终只启动后台服务并驻留托盘，不打开配置窗口；普通启动是否显示配置窗口由应用行为设置控制，默认显示。更新替换成功后的重启会带 `--updated` 内部参数，此时无论开机自启动还是“启动时显示配置窗口”如何设置，都会显示配置窗口，并在 Web 界面就绪后通知前端切到“关于&更新”页，让用户确认新版本已经装好。带 `--exit` 内部参数启动时不会创建任何界面，而是通过命名事件请求已运行实例走正常退出流程（收起托盘、释放 WebView2）；这条路径在读取配置和提权重启之前就返回，所以普通权限进程也能关闭以管理员身份运行的实例，请求方会等待目标实例确认或超时后退出。`--task-create` / `--task-delete` 两个提权辅助模式在创建任何界面、读取配置或获取单实例互斥体之前执行：它们根据自身路径创建或删除计划任务后立即退出，供普通权限实例通过一次 UAC 完成任务注册。`--task-handover <pid>` 是计划任务重启的交接进程：先等待旧实例退出（最多 15 秒），再触发计划任务，避免任务实例与单实例互斥体竞争。由任务启动的实例带 `--scheduled-launch`，因为任务动作不能携带其他参数，旧实例会先把“是否后台启动”“是否为更新重启”写入 `%LocalAppData%\WuGesture\pending-startup`，新实例读取后删除。
- `MainForm.cs` 会在首次显示前加载配置并决定是否后台启动，以避免后台启动时短暂绘制主窗口；普通启动（含更新重启）通过 `StartupWindowPolicy` 判定后拦截 `Application.Run` 的首次显示、只创建隐藏句柄并启动初始化，窗口保持隐藏直到 WebView2 完成首次导航且页面回发 `ui-ready`（8 秒超时兜底），再经与托盘恢复相同的 `RevealConfigurationWindow` 路径显示窗口，不先绘制空白主题色窗口；后台启动保持原有隐藏到托盘流程。窗口仍在屏幕上（普通显示或最小化到任务栏）且 WebView2 仍然存活时，托盘恢复和单实例唤醒只做置顶激活：不切换透明度、不改任务栏按钮、不重建 WebView2，因此双击托盘不会出现“关闭再打开”的闪烁；隐藏到托盘期间 WebView2 若按应用行为策略挂起，恢复时先恢复控制器可见并唤醒浏览器，DOM、路由和 Vue 状态原样保留，不会重新加载；窗口已隐藏到托盘且 WebView2 已被释放时，窗口保持隐藏，先在屏幕中央显示无边框、逐像素透明且置顶的启动动画（`BootSplashForm.cs`，按 `Resources/wu.svg` 的几何绘制圆环描边、Wu 字母写入和金色三角错峰弹出），在隐藏窗口中挂载 WebView2，让页面在后台完成加载和绘制；页面在配置与初始路由就绪后回发 `ui-ready`（隐藏窗口的动画帧可能被节流，所以前端另有短超时兜底），宿主这时才把窗口显示到动画下方、留 220 ms 让页面画出第一帧，再等入场动画播完（1.2 秒）并淡出 0.52 秒后关闭，因此重建过程中不会出现空白的主题色窗口；挂起恢复或已经就绪的窗口不会显示动画；恢复路径不再改 `Opacity`（否则窗口带 `WS_EX_LAYERED`，而 WebView2 不支持在分层窗口中托管），也不再把 `ShowInTaskbar` 先关后开（该属性会重建窗口句柄，必须在 WebView2 宿主存活之前完成）。窗口真正还原（托盘恢复回调或 `Resize` 退出最小化）时会补发启动期间缓存的更新提示，因此后台启动、排期检查先于打开配置窗口的更新弹窗不会丢失。后台启动则继续隐藏。更新重启（`--updated`）会忽略隐藏启动和“启动时显示配置窗口”设置，先显示配置窗口，并在首次 `get-status` 之后发送一次 `update-completed` 消息，前端据此打开“关于&更新”页并提示已更新到的版本。关闭到托盘会在收到关闭信号时直接同步隐藏窗体，不再先最小化：Alt+Tab/任务视图打开时，最小化会让窗体留在切换器的窗口快照里，释放切换键后 Shell 可能在 WebView2 已释放的情况下把它还原成一个空白的配置窗口。隐藏后按 `uiSettings.appBehavior.webViewRelease` 处理配置宿主：`immediate` 立即释放 WebView2，`5m`/`10m`/`30m`/`custom`（`1`–`1440` 分钟）先挂起宿主并在计时结束后释放，`never` 保持挂起直到退出；挂起期间浏览器进程被冻结，工作集实测可从约 346 MB 降到约 15 MB，释放逻辑仍在计时器里调用 `DisposeWebView` 并回收浏览器进程，因此“省内存”和“秒开”冲突时由用户自己选择。窗口进入托盘隐藏状态后，任何来自 Shell 的外部显示请求（`WM_SHOWWINDOW`）都会被拒绝并在消息队列中再次隐藏，避免留下空白窗口；只有托盘恢复/单实例唤醒路径会先清除隐藏标记，再唤醒或重建 WebView2 并显示窗口。最小化到任务栏则保留现有配置窗口。主窗口使用宿主自绘的标题栏（`TitleBarController`，窗体侧接线见 `MainForm.Chrome.cs`）：`WM_NCCALCSIZE` 只把客户区向上扩展到盖住系统标题栏，保留原生左右/下缩放边框和窗口阴影，标题条直接绘制在窗体客户区而不是子控件里，因此拖动、双击最大化、Aero Snap、系统菜单和 Windows 11 最大化按钮的贴靠布局仍由系统处理。标题条显示应用图标和 `WuGesture`，右侧自绘最小化/最大化/关闭按钮，活动/非活动状态和悬停都有对应配色；这三个按钮只负责绘制和 `WM_NCHITTEST` 命中（返回 `HTMINBUTTON`/`HTMAXBUTTON`/`HTCLOSE`），按下时只记录按下的按钮并捕获鼠标，真正的动作在 `WM_NCLBUTTONUP`/`WM_LBUTTONUP` 时执行，且必须与按下的按钮一致：因此鼠标按下不触发，按住后移出按钮再释放也不触发，只有在该按钮上释放才执行；颜色与文字色取自 `uiSettings.appearance` 的 `lightTitleBarColor`/`darkTitleBarColor` 等字段（前端按当前色板的 `surface-container-low` / `onSurface` 回写，标题栏与侧边栏默认表面同色），所以 Windows 10 与 Windows 11 表现一致（旧的 `DWMWA_CAPTION_COLOR` 方案只在 Windows 11 生效，Windows 10 会退回系统白条）。标题栏底部不再绘制 1px 分隔线，`DWMWA_BORDER_COLOR` 设为 `DWMWA_COLOR_NONE (0xFFFFFFFE)` 去除 Windows 11 的 1px 窗口边框。`uiSettings.appearance.hideTitleBar` 开启时 `WindowAppearance` 调用 `MainForm.ApplyTitleBarHidden(true)` → `TitleBarController.ApplyHidden(true)`：整条自绘标题栏消失、内容宿主顶部内边距归零，隐藏期间不拦截命中测试/标题栏鼠标消息（由基础窗体处理客户区与原生缩放边框）；不新增拖动区或窗口按钮，窗口保留普通样式，因此 Alt+F4、Win+方向键、Alt+Space 系统菜单与托盘操作仍可用。`Resize` 中经 `PostWindowStateIfChanged` 在最大化状态变化时向 WebView 出站 `window-state`（最小化期间不推送，去重只在状态变化时发送），`PostStatus` 同时更新 `lastPostedWindowMaximized` 并在 `status` 载荷附带 `windowMaximized`，供前端在标题栏显示/隐藏两种模式下按最大化状态切换最右侧 3px 留白 + 右侧主内容容器 8px 圆角（非最大化）与贴满屏幕（最大化）。窗口句柄创建和托盘恢复前都会从 `wugesture.settings.json` 的 `uiSettings.appearance` 解析当前应用主题，同时设置窗体底色、标题条配色，并在 WebView2 导航前设置相同的默认底色与浅深主题标记。该文件负责生命周期、配置/服务装配、应用行为和 WebView 业务消息（其中 `diagnose-brightness` 用 `Interlocked` 防重复并在 `Task.Run` 后台调用 `BrightnessController.DiagnoseAll()`，再经 `BeginInvokeSafe` 切回 UI 线程回发 `brightness-diagnostic`），托盘图标、提权重启、消息路由、配置保存/重载/导入导出/WebDAV 同步以及应用选择/窗口拾取/打开程序目录分别委托给 `TrayMenuController`、`ElevationLauncher`、`WebMessageRouter`、`ConfigurationCoordinator` 和 `ApplicationPickerCoordinator`；便携模式的 `open-data-folder` 直接用 `explorer.exe` 打开 `AppPaths.ConfigDataDirectory`（便携为 exe 根目录，普通为 `%AppData%\WuGesture`），`set-portable-mode` 经 `PortableMode.TryRequestSwitch` 写标记后由 `ApplicationRestart` 启动新实例并调用 `RequestClose` 正常退出，也会把配置里的 `uiSettings` 应用到轨迹窗、提示窗和应用行为，并在任一覆盖层启用时预热透明轨迹窗；显示设置变化、系统恢复或透明层原生呈现失败时，会在 UI 线程重建覆盖层资源。主窗口和托盘显示名为 `WuGesture`。启动模式支持“普通启动”“管理员启动”“跳过 UAC 管理员启动”三种：普通启动不请求提权；管理员启动每次都用 `runas` 重启自身；跳过 UAC 管理员启动则在首次启用时创建一个 `HighestAvailable` + `InteractiveToken` 的计划任务（任务动作固定为当前 `WuGesture.exe` 加固定参数 `--scheduled-launch`），之后启动只触发该任务，不再弹出 UAC。启用时若当前不是管理员会弹出一次 UAC 来创建任务，切回其他模式时应用本身已由该任务提权，删除任务通常不再提示；任务创建或删除失败会保留原启动模式并通过 Snackbar 提示原因。选择“管理员启动”时，`MainForm` 会在服务启动前用 `runas` 重启自身并以新实例接管；用户在 UAC 提示中取消或提权启动失败时不会降级为普通权限运行，而是提示原因后直接退出，开机自启动的后台实例则只记录日志并退出，不弹出阻塞登录的对话框。
- `MainForm.Windowing.cs`：`MainForm` 的窗口状态持久化、系统原生最小化/还原、单实例唤醒时的前置激活和托盘隐藏保护；缩放边框、贴靠和窗口阴影仍由 Windows 提供。外观解析已移到 `WindowAppearance`，这里只在句柄创建、系统主题变化和恢复窗口时触发应用。
- `MainForm.Chrome.cs`：自绘标题栏的窗体侧接线：把绘制、命中测试和窗口消息转给 `TitleBarController`，只保留必须由 `Form` 自身处理的 `WM_NCCALCSIZE` 基类调用和托盘隐藏时的 `WM_SHOWWINDOW` 拒绝逻辑；另提供 `ApplyTitleBarHidden(bool)` 把外观的隐藏开关转发给 `TitleBarController.ApplyHidden`。窗体开启 `OptimizedDoubleBuffer` + `AllPaintingInWmPaint`，整条标题条一次离屏合成后再提交，避免“先擦背景、再画图标/标题/按钮”之间被系统合成出空白标题条（WebView2 占用消息循环时表现为整条标题栏闪烁）。
- `TitleBarController.cs`：自绘标题栏本身，持有颜色、字体、悬停/按下状态和鼠标捕获，负责图标/标题/最小化/最大化/关闭按钮绘制、按钮命中（返回 `HTMINBUTTON`/`HTMAXBUTTON`/`HTCLOSE`）、顶部缩放热区、活动/非活动配色、`WM_NCCALCSIZE` 客户区扩展和 Windows 11 窗口边框配色（`DWMWA_BORDER_COLOR = DWMWA_COLOR_NONE (0xFFFFFFFE)` 去边框，caption/text 颜色仍设置）；标题栏底色取外观的 caption 色，底部不再绘制 1px 分隔线。新增隐藏状态：`IsHidden`、`EffectiveHeight`（隐藏时为 0，否则为 `TitleBarHeight`）、`ApplyHidden(bool)`（相同值直接返回；切换时清空悬停/按下状态并 `ReleaseCapture`，调用 `ApplyMetrics()` 让 `owner.Padding.Top` 取 `EffectiveHeight`，最后 `owner.PerformLayout()`）；隐藏时 `Invalidate()`/`Paint()` 直接返回，`TryHandleMessage()` 在开头返回 false 不拦截任何标题栏消息（窗口保留普通样式与原生缩放边框，Alt+F4 / Win+方向键 / Alt+Space 仍由系统处理）。按钮按下只记录并按需捕获鼠标，真正的动作在 `WM_NCLBUTTONUP`/`WM_LBUTTONUP` 且仍位于同一按钮上时执行；悬停变化只失效涉及的两个按钮矩形，并在 `WM_NCMOUSEMOVE` 里请求 `WM_NCMOUSELEAVE`，让鼠标离开窗口后高亮可靠复位。
- `WindowAppearance.cs`：把 `uiSettings.appearance` 解析成标题栏/边框配色和深浅色标记，依次同步托盘菜单、窗体底色、WebView2 首帧底色与自绘标题栏（每个颜色独立回退），并在应用标题栏主题后调用 `owner.ApplyTitleBarHidden(appearance.HideTitleBar)`；外观签名包含 `appearance.HideTitleBar ? "hidden" : "visible"`，并保留“外观签名（含隐藏状态与系统明暗偏好）未变就跳过”的短路，避免自动保存的每次编辑都重设 DWM 属性并重绘标题栏，同时保证切换隐藏开关时立即应用。
- `TitleBarLayout.cs`：标题栏的纯几何计算（按钮从右到左排列、点击命中、图标与标题可用区域、按 DPI 缩放），不依赖窗口句柄，便于单元测试。
- `BootSplashForm.cs`：WebView2 重建期间显示的启动动画窗口。无边框、逐像素透明（`WS_EX_LAYERED` + `UpdateLayeredWindow`，圆角边缘不会像 `TransparencyKey` 那样出现锯齿），并带 `WS_EX_NOACTIVATE`/`WS_EX_TOOLWINDOW`/`WS_EX_TRANSPARENT`，不抢焦点、不吃鼠标、不进任务栏和 Alt+Tab；动画期间主窗口是隐藏的，所以它不设 `Owner` 而是自己保持置顶，否则会跟着隐藏的父窗口一起看不见。窗口固定在目标屏（优先 `Screen.FromControl(ownerForm)`，主窗口不可用/取屏失败时回退 `Screen.PrimaryScreen`）物理 `Bounds` 的正中心，按目标屏 DPI（`GetDpiForWindow`，回退 `GetDpiForMonitor` + `MonitorFromPoint` / 96）换算窗口与画布尺寸，不跟随主窗口位置/尺寸也不被 `WorkingArea` 夹紧；构造与逐帧渲染都会复核目标屏与 DPI，显示器或 DPI 变化时重建画布并重新居中。主窗口在页面就绪后显示到它下方，`System.Windows.Forms.Timer` 驱动逐帧重绘，入场动画播完（`BootSplashAnimation.IntroDurationMs`，1.2 秒）并收到收尾信号后再淡出（0.52 秒）关闭，窗口被收进托盘或程序退出时立即关闭。
- `BootSplashPlacement.cs`：启动动画窗口的纯几何计算（不依赖窗口句柄）——按目标屏 DPI 把 Logo 与留白 DIP 换算成正方形边长（半点远离零，非正 DPI 回退 96），并计算使窗口位于目标屏物理 `Bounds` 正中心的左上角（向下取整、支持负坐标副屏、不夹紧工作区）；`LogoSizeDip` / `PaddingDip` 常量也在这里。
- `BootSplashAnimation.cs`：启动动画的时间轴、缓动和淡出进度计算，都是纯函数，便于单测。
- `BootSplashLogo.cs`：从 `Resources/wu.svg` 抄下来的图标折线几何（512×512 视口，只有 M/L/Z），解析后按 `FillMode.Winding` 还原 SVG 的默认填充规则；启动动画直接在 GDI+ 里重绘这些形状，图标本身改动时需要同步这里。
- `CloseRequestPolicy.cs`：判断 `FormClosing` 的原因是否属于外部关闭请求。WinForms 只把标题栏按钮和 Alt+F4 报为 `UserClosing`，其他 `WM_CLOSE`（鼠标手势“关闭窗口”、自动化工具、任务管理器）都报为 `TaskManagerClosing`；两者都按关闭按钮行为处理，系统关机和 `Application.Exit` 仍然真正退出。
- `TrayVisibilityPolicy.cs`：判断关闭到托盘时的隐藏时机，以及窗口隐藏到托盘后是否应拒绝 Alt+Tab、任务视图等 Shell 发来的外部显示请求；两个判定都做成纯函数，避免“关闭后又弹出一个没有 WebView2 的空窗口”。
- `StartupWindowPolicy.cs`：启动阶段窗口显示时机的纯判定——是否需要跳过启动配置窗口显示（后台启动/关闭“启动时显示配置窗口”/更新重启例外）、需要显示配置窗口时是否等待 Web UI 就绪再显示、`SetVisibleCore` 是否应拦截就绪前的显示请求；供 `MainForm` 的隐藏启动与“就绪后复用托盘恢复路径显示”逻辑复用。
- `AppLogger.cs`：应用级结构化 JSONL 日志。`Program.cs` 会在入口初始化它，以记录启动/退出、单实例 IPC（包括第二个实例的转发失败）、WebView2 Runtime 版本和未处理异常；配置操作、WebView 宿主及动作失败也会记录。日志异步批量写入 `%LocalAppData%\WuGesture\logs\application-YYYYMMDD.log`，单文件达到 2MB 时保留一份 `.previous` 轮转日志，保留最近 7 天；队列满时会生成丢弃标记，写入失败时回退到 `%TEMP%\WuGesture-application-log-error.log`。日志不记录配置 JSON、WebDAV 凭据或 WebView 消息正文。
- `AppPaths.cs`：集中 `%LocalAppData%\WuGesture`、`%AppData%\WuGesture` 与程序目录（`Environment.ProcessPath` 所在目录，回退 `AppContext.BaseDirectory`），统一解析 `PortableSettingsFilePath`（`<exeDir>\wugesture.settings.json`）、切换标记 `%LocalAppData%\WuGesture\portable-mode.pending`、当前配置数据目录（便携取 exe 根目录，否则 `%AppData%\WuGesture`）与 `GetSettingsFilePath()`（配置和窗口状态共用）、更新暂存路径 `PortableUpdateStashDirectory` / `PortableUpdateStashFilePath`（`%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json`），以及基于规范化配置目录路径 SHA-256 前 8 字节的 `GetDataDirectoryKey()`；`IsPortable` 先看切换标记（`portable` / `standard`）再回退 exe 根目录 `wugesture.settings.json` 文件存在性，避免半迁移状态误判。日志、诊断、WebView2 profile、启动交接标记和更新缓存仍始终走 `%LocalAppData%\WuGesture`；提供 `ConfigureForTests` / `ResetForTests` 便于隔离测试。
- `PortableMode.cs`：便携模式判定与启动迁移核心。`ResolveIsPortable` 先读固定切换标记再回退 `<exeDir>\wugesture.settings.json` 存在性；`InitializeAtStartup` 完成待处理切换并清除标记；启用时把 `%AppData%\WuGesture` 的单个 `wugesture.settings.json`（含配置与窗口状态）复制到 exe 根目录并逐字节校验后删除源文件（源目录变空则删除；源缺失时写入默认配置以确保根目录文件存在），关闭时反向复制回 `%AppData%\WuGesture`（不再有 `data` 子目录概念）；失败时用内存快照回滚已触碰的文件与新建的目标目录、保留原数据并返回明确错误提示。`CanWriteProgramDirectory` 以创建并删除临时探针检测程序目录可写（Program Files、只读介质拒绝），`TryRequestSwitch` 只写切换标记（运行中不迁移），`CancelPendingSwitch` 清理标记。
- `PortableUpdateStash.cs`：更新期间便携配置的启动兜底恢复。`RecoverAtStartup()` 在 `AppLogger.Initialize()`、便携判定与迁移标记处理之前读取 `%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json`：目标 `<exeDir>\wugesture.settings.json` 不存在则经临时文件复制、逐字节校验后落位；已存在则保留现有文件；成功后清理 stash 文件及空目录，失败保留 stash 并返回结果供 `Program` 记录日志（不阻塞启动）。
- `ApplicationRestart.cs`：便携模式切换后的仅重启辅助：用当前 exe 和 `--restart-relaunch <旧进程 pid>` 启动新实例，不触发应用内更新脚本、不替换程序目录；新实例等待旧进程退出后由 `PortableMode.InitializeAtStartup` 完成迁移，随后经正常单实例流程接管。
- `NativeMethods.cs`：多模块共用的 Win32 声明（前台窗口、窗口线程/进程号、光标位置、`GetAncestor`、窗口类名和常用窗口状态/显示/置顶查询），并统一 `GetWindowThreadProcessId` 的 `uint` 进程号；只有单个模块使用的 hook、GDI、分层窗口和 SendInput 声明仍留在各自文件。
- `NativeErrors.cs`：集中 Win32 错误码（当前为 `ERROR_CANCELLED = 1223`），提权 UAC 取消和更新脚本取消共用同一常量。
- `CommandLineQuoting.cs`：按 Windows 命令行规则（`CommandLineToArgvW`）给参数加引号，更新重启参数和更新脚本命令行共用这一份实现，含尾随反斜杠和无空格参数的保真处理。
- `WebViewHost.cs`：负责 WebView2 控件的创建、销毁、虚拟主机映射、导航和消息事件订阅；导航前使用宿主提供的默认底色和浅深主题标记，并通过文档创建脚本注入 `data-theme` 与 `data-ui-style`（风格 id 先经宽松校验，避免配置内容进入脚本），避免配置窗口重建时客户端区域按白色首帧绘制；入站消息仍同步交由 `MainForm` 的业务处理器执行，宿主不存在时出站消息直接丢弃。只有 `https://appassets.wugesture.invalid` 下的页面可以投递消息：入站消息会校验 `Source`（虚拟主机名固定落在 RFC 6761 保留的 `.invalid` 下，第三方永远无法注册同名站点；映射若意外缺失，导航只会失败而不会落到外部站点），离开该主机的导航一律取消并交给默认浏览器，新窗口请求也只做外部打开；控件同时关闭外部拖放，避免把文件或链接拖进窗口后导航到其他来源。WebView2 使用显式创建的 `CoreWebView2Environment`，profile 放在 `%LocalAppData%\WuGesture\WebView2`（便携模式派生为 `WebView2-<数据目录 key>`，不再放在 exe 旁边，安装目录可能只读、发布脚本也会清空输出目录）；`ready`/`disposed` 日志会记录浏览器进程号，释放后 3 秒内仍未退出的浏览器进程会被回收，保证关闭到托盘后不残留 Chromium 进程；挂起/恢复通过 `TrySuspendAsync` / `Resume` 实现，`suspended`/`resumed`/`suspend-unsupported`/`suspend-skipped` 会记录到日志。WebView2 要求控制器 `IsVisible == false` 才能挂起，而隐藏父窗体不会同步这个标志，因此挂起前会通过 WinForms 控件的私有控制器字段显式隐藏 Web 内容，拿不到控制器时只记录 `suspend-unsupported` 并让宿主保持存活；挂起期间产生的出站消息（例如托盘暂停状态、规则刷新）最多缓存 16 条，恢复后按顺序补发，避免恢复后显示过期状态。Release 构建关闭 DevTools、默认右键菜单、浏览器快捷键和缩放，避免配置界面被误刷新或缩放。2026-12-16 评估过把创建/销毁、挂起/恢复和消息订阅整体抽为 `WebViewLifetime`：当前调用方只有 `MainForm`，生命周期直接依赖 WinForms `WebView2` 与窗口线程，仅搬移代码不提升可测性且缺少生命周期自动化测试，决定暂缓整体抽取；后续如需拆分，优先抽浏览器进程回收和挂起消息缓冲队列两个低风险小块。
- `WebViewMessageDtos.cs`：集中 WebView 入站消息 DTO，并提供所有处理器共用的 `WebMessageJson.Options`（大小写不敏感），避免宿主和协调器各自维护一份序列化设置。
- `WebViewOutboundPayloadFactory.cs`：集中构造所有非 `rules` 出站消息——状态（`isPortable`、`dataDirectory`、`windowMaximized`，`Status(status, isPortable, dataDirectory, windowMaximized = false)`）、窗口最大化状态变化（`window-state`，`WindowState(bool maximized)`，字段 `maximized`）、录制结果、配置/WebDAV 结果、应用选择结果、边缘/手势失败通知、亮度调节检测结果（`brightness-diagnostic`，成功含 `displays[]`、失败含 `error`）以及更新可用/无更新/进度/失败/重启/完成通知；调用方只传业务字段，字段名与前端 `WEBVIEW_MESSAGE_TYPES` 契约保持一致。
- `WebViewMessageTypes.cs`：桌面宿主侧 WebView 入站/出站消息类型常量（含全屏浮层定位的 `start-overlay-positioning` / `stop-overlay-positioning` 与进度回传 `overlay-positioning`；亮度调节检测的入站 `diagnose-brightness` 与出站 `brightness-diagnostic`；便携模式的 `open-data-folder` 与 `set-portable-mode`；窗口最大化状态出站 `window-state`），前端对应常量见 Web 子项目的 `gestureEditorOptions.js`。
- `WebViewRulesPayloadFactory.cs`：把已加载的手势配置转换为 WebView `rules` 消息 payload；其中 `appVersion` 提供当前版本给配置界面（Release 为程序集版本，Debug 初始为 `v0.0.0`，查到远端发行版后切换为该版本），`keyDisplayNames` 下发当前键盘布局的“配置键名 → 可读文本”映射（供快捷键悬停预览，不写入配置），`actions` 下发动作库（`id`、`name`、命令字段和程序图标/缺失状态），规则和边缘操作的下发项都带 `actionId` 并保留解析后的扁平命令字段，`uiSettings.appearance` 将明暗模式、配色来源、种子色、调色板变体、界面风格 id（`uiStyle`）、图标风格偏好（`iconVariant`）、标题栏隐藏开关（`hideTitleBar`）和运行态 `systemAccent`（宿主读取的 Windows 强调色）传给前端，`uiSettings.onboarding` 下发首次引导完成标记，应用程序和排除项的运行态消息项会补充应用图标 PNG data URL；排除项下发 `name`、`displayName`、`path`、`disableGestures`、`disableEdgeActions` 与运行态 `icon`，两个开关独立表达「禁用手势」「禁用边缘操作」。
- `ApplicationIconDataUrl.cs`：从可执行文件提取图标并转换为 WebView 可用的 PNG data URL；按可执行文件路径 + 文件长度 + 最后写入时间缓存结果（最多 128 项，溢出整体清空），避免每次 `rules` payload 都重新解码所有已配置程序和排除项的图标。
- `WebMessageRouter.cs`：解析 WebView 入站消息并按 `type` 分发到 `MainForm` 提供的处理器字典；字符串消息交给状态查询回调，未知类型只记一条警告，JSON 解析失败或处理器抛异常时统一记录 `message-failed` 日志并回调失败处理，避免坏消息穿透到 WinForms 消息循环。
- `TrayMenuController.cs`：持有通知区图标、右键菜单和暂停图标（用 `DestroyIcon` 释放临时 HICON），对外只暴露“打开配置 / 暂停 / 退出”三个动作、`SetPaused` 和 `ApplyAppearance`，`MainForm` 不再直接操作托盘资源。暂停图标由 `CreatePausedIcon` 在内存中生成：用 `ColorMatrix` 按亮度权重灰度化后整体压暗到 `PausedIconBrightness`（0.75），连白色圆环一起变灰，保证 16 px 托盘尺寸下也能明显看出已暂停；正常帧仍取 `Icon.ExtractAssociatedIcon` 的应用图标。右键菜单使用 `TrayMenuRenderer` 自绘、按主配置 `uiSettings.appearance`（含 `system` 解析）切换浅/深配色，并用 `seedColor` 作为强调色，在 `Opened`/`SizeChanged` 时用圆角 `Region` 裁剪窗外形；菜单字号、内边距和分隔线高度都按主屏 DPI 缩放，暂停项用强调色圆点代替默认勾选框。
- `TrayMenuRenderer.cs`：托盘右键菜单的 `ToolStripRenderer` 实现，集中维护与 Web 配置界面一致的浅色/深色 `TrayMenuPalette`；绘制圆角边框、悬停/按下圆角行、扁平分隔线和暂停项的强调色圆点，并隐藏默认勾选框。菜单文字不依赖 ToolStrip 的默认文本矩形（它会忽略项内边距），而是按行高垂直居中、按左侧内边距重新绘制；分隔线使用项内局部坐标绘制，圆角路径同时供 `TrayMenuController` 裁剪菜单区域。
- `ElevationLauncher.cs`：根据 `uiSettings.appBehavior.startMode` 决定如何在服务启动前获得管理员权限：`admin` 用 `runas` 重启并处理 UAC 取消/失败提示，`skip-uac` 确保计划任务存在后由交接进程触发任务，`normal` 不提权；同时负责“提权后本进程必须退出”的判定，并在以管理员身份运行且已不使用 `skip-uac` 时清理遗留计划任务。由计划任务启动但实际未拿到管理员令牌时（账户不在管理员组或被组策略限制）不会再次触发任务，避免无限重启，而是记录日志、提示一次并按当前权限继续运行。
- `ScheduledTaskLauncher.cs`：注册、删除、查询和触发“以最高权限启动”的计划任务。任务 XML 使用 `InteractiveToken` + `HighestAvailable`、空触发器、`MultipleInstancesPolicy=Parallel`（与单实例互斥体配合）和 `ExecutionTimeLimit=PT0S`（托盘应用可能连续运行数周），动作固定为 `WuGesture.exe --scheduled-launch`，工作目录取程序所在目录；创建/删除需要管理员权限，由 `--task-create` / `--task-delete` 提权辅助实例完成，普通权限实例只负责等待并复查结果。查询使用 `schtasks /Query /XML` 解析注册的命令路径，路径变化（例如换了安装目录）时自动重建任务。
- `ElevationState.cs`：判断当前进程是否已带管理员令牌，并读取当前用户 SID，供提权启动和计划任务创建共用。
- `StartupHandoff.cs`：在计划任务重启前后传递“后台启动”“更新后重启”标记（`%LocalAppData%\WuGesture\pending-startup`）；只影响首次窗口状态和更新提示。
- `ConfigurationCoordinator.cs`：所有“替换本地配置”的入口——保存、重载、恢复默认、本地导入/导出、WebDAV 测试/备份/恢复，以及宿主侧交互（浮层拖拽定位松手）直接修改 `uiSettings` 后调用的 `SaveCurrent` 落盘；由 `MainForm` 提供当前配置、应用回调、WebView 回执、UI 线程调度和对话框 owner，避免主窗体重复拼装 `GestureConfig` 并各自处理异常。编辑器自动保存只做“内存校验 + 应用 + 入队”，实际的原子写盘（含 `flushToDisk`）交给 `ConfigWriteScheduler` 在后台线程完成，因此拖动滑块或连续点开关时 UI 线程不再被 fsync 打断；保存成功后只回 `configResult`，不再把全量 `rules`（含所有应用图标 data URL）回灌给编辑器，编辑器本身就是数据源。重载、恢复默认、导入、导出和 WebDAV 备份/恢复在读取或替换文件前先等待挂起的后台写盘完成，避免读到旧文件。本地导入在用户选好 JSON 文件后弹出覆盖确认（默认选中“否”），取消或拒绝都不会改动配置。导出时写出口令为空的 `uiSettings.webDav.password`，本地配置和 WebDAV 备份仍保留凭据。窗体关闭时 `Dispose` 会等待最后一次写盘落地。
- `ApplicationPickerCoordinator.cs`：处理“选择应用程序”“拾取窗口”“打开程序目录”三条 WebView 消息；文件对话框和窗口拾取都使用宿主提供的 owner，窗口拾取的光标颜色按配置主题（未显式指定时读系统偏好）解析，失败统一通过回执回调上报。
- `ApplicationTargetPickerForm.cs`：窗口拾取阶段的全屏透明取景窗体，通过临时低级鼠标 hook 跟踪光标下的窗口，按主题色绘制准星，并在完成或取消时返回 `PickedApplication` 或错误信息。
- `UpdateCoordinator.cs`：进程启动时（仅一次）按 `uiSettings.update` 的开关和更新源检查最新发行版，并把结果、下载进度和失败原因转发给关于&更新页/更新弹窗；便携模式与普通模式走同一套更新流程（不再禁用检查/开始更新），替换安装目录时由 `apply-update.ps1` 通过 `%LocalAppData%\WuGesture\portable-update-stash\` 暂存并恢复根目录 `wugesture.settings.json`；检查按版本号比较两个源的发行版并取较高者，开始下载前再次确认更新包版本高于当前版本，避免回退安装。下载、解压和启动更新脚本都在后台线程完成，只有需要退出换文件时才回到 UI 线程关闭主窗体。重启时沿用原启动参数并去掉 `--elevated-relaunch` 和上一次的 `--updated`；真正替换成功后由更新脚本追加 `--updated`，回滚重启则不带该参数。配置界面完成首次 `get-status` 前、窗口隐藏/最小化或 WebView2 已释放时先缓存提示（记录 `update-prompt-deferred` 原因），等前端监听器就绪、WebView2 重建并真正还原窗口后再补发（记录 `update-prompt-posted`）。因此后台启动的自动检查结果不会因为“启动时没打开配置窗口”而丢失。
- `Updater\UpdateService.cs`：查询 Gitee/GitHub Release API、按版本号挑选 `WuGesture-v<版本>-windows-x64.zip`、下载到 `%LocalAppData%\WuGesture\updates`、从发行说明读取 `SHA256 (<ZIP 文件名>): <哈希>` 校验 ZIP、解压并检查 `WuGesture.exe` 与 `Web\index.html`；缺少哈希、哈希不匹配或校验异常都会删除下载包并中止更新。更新脚本的命令行参数统一经 `CommandLineQuoting` 加引号。Debug 构建查到远端最新版后把它设为当前版本并始终返回“无更新”，查询失败则保持版本 `0.0.0`；Release 仍按程序集版本比较。
- `Updater\UpdateModels.cs`：更新检查、下载进度、失败原因和发行说明的数据模型。
- `Updater\UpdateSources.cs`：Gitee / GitHub 两个更新源的 ID、显示名、API 基址和发行页地址，并负责来源归一化。
- `Updater\apply-update.ps1`：内置的独立替换脚本（兼容 Windows 5.1 解析器）；等待旧进程退出后，若 `<InstallDir>\wugesture.settings.json` 存在则先复制并校验到固定 stash `%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json`（处理残留 stash；普通模式无此文件时不创建 stash 并清理残留），再把安装目录移入同级备份目录、移入新版本并校验 `WuGesture.exe`；启动新版本前移除更新包意外携带的根目录配置文件，若存在 stash 则复制回 `<InstallDir>\wugesture.settings.json` 并通过存在性/长度/SHA-256 校验，再启动新版本；成功后删除 stash 与备份目录。启动失败进入 `Restore-PreviousVersion` 时先把备份目录移回，再同样从 stash 恢复并校验配置，成功后删除 stash、失败保留 stash 供恢复，然后重启旧版本；全程写 `update-*.log`；安装目录不可写时通过 UAC 启动。
- `SystemTheme.cs`：读取 Windows 的“应用模式”偏好，供系统标题栏配色、窗口拾取光标和托盘菜单主题共用，避免同一判断分散在多处。
- `WindowsAccentColor.cs`：读取系统强调色（DWM `ColorizationColor`）供前端“跟随 Windows 强调色”使用；结果缓存 2 秒，读取被策略阻止时回退到 `#529EF1`。
- `WindowStateStore.cs`：负责配置窗口位置、尺寸和最大化状态的读写、校验与屏幕边界规范化；与 `GestureConfigStore` 共用 `AppPaths.GetSettingsFilePath()` 指向的单个 `wugesture.settings.json`，窗口状态保存在顶层 `windowState` 对象（`bounds: { x, y, width, height }` + `maximized`），通过 `SettingsFileStore.WriteWindowState` 只更新该字段并保留配置/未知字段；文件不存在、`windowState` 缺失/损坏或尺寸无效时 `TryLoad` 返回 false 走默认值。默认/最小尺寸按 DIP 定义（1280×720），通过 `Scale(logical, dpi)` 按 `dpi/96` 换算成物理像素，再用目标显示器工作区夹取；`TryLoad` 按保存坐标所在显示器取工作区，副屏保存的位置不会被拉回主屏。`GetMinimumSize` 返回的尺寸不会超过工作区，避免小屏 + 高缩放下最小尺寸比屏幕还大。
- `AppIdentity.cs` 集中应用显示名、AppData 子目录、自启动注册表值、单实例 IPC（唤醒/退出）的请求与确认事件名和内部启动参数（`--startup`、`--elevated-relaunch`、`--updated`、`--exit`、`--scheduled-launch`、`--task-create`、`--task-delete`、`--task-handover`、`--restart-relaunch`）；单实例互斥体与四个命名事件改为属性：普通模式保持 `Local\WuGesture.*` 原名，便携模式追加 `.<数据目录 key>`，同一数据目录仍严格单实例、不同数据目录（普通 + 便携或两个便携副本）可并行。开机自启动、管理员重启和计划任务都直接调用当前 `WuGesture.exe`。它也是当前版本的唯一来源：Release 读程序集版本，Debug 初始为 `0.0.0`，`UpdateService.CheckAsync` 取到远端最新版后通过 `SetRuntimeVersion` 覆盖，使本地调试版永远显示/认为自己是远端最新版，不会弹出自我更新。
- `WebViewHostContract.cs` 集中 WebView2 虚拟主机、入口 URL、宿主输出目录中的 Web 前端路径片段和 WebView2 profile 目录名，并负责解析 profile 目录：普通模式为 `%LocalAppData%\WuGesture\WebView2`，便携模式为 `%LocalAppData%\WuGesture\WebView2-<数据目录 key>`（提供 `UserDataFolderPath` / `ResolveUserDataFolder()`），避免便携实例与普通实例（或不同数据目录）共用同一 WebView2 profile。
- 配置窗口默认/最小尺寸为 1280×720 **DIP**，构造时用 `GetDpiForSystem()`（已创建句柄时用 `DeviceDpi`）换算出物理像素，并在 `OnDpiChanged` 里按新 DPI 和当前显示器工作区刷新 `MinimumSize`；进程通过 csproj 的 `ApplicationHighDpiMode=PerMonitorV2` 声明 Per-Monitor V2，运行时修改显示缩放会产生真正的 `WM_DPICHANGED`，而不是让 DWM 位图拉伸整个窗口（SystemAware 下配置窗口与全屏覆盖层都会错位、残影）。首次启动以该尺寸（必要时夹到工作区）居中显示，关闭窗口时会保存窗口位置、大小和最大化状态，恢复时把小于当前最小尺寸（含 0×0）的历史尺寸提升到最小尺寸而不是拒绝。窗口按设置选择隐藏到托盘、最小化到任务栏或直接退出；标题栏关闭按钮、Alt+F4 和外部 `WM_CLOSE`（鼠标手势“关闭窗口”、自动化工具、任务管理器）走同一套判定，只有设置为“退出应用”或系统关机/`Application.Exit` 才结束进程。隐藏到托盘会在收到关闭信号时直接同步隐藏配置界面、回收浏览器进程（或按“托盘隐藏后的配置界面”设置先挂起、超时再释放），不经过系统最小化，避免 Alt+Tab/任务视图在切换键释放时还原出 WebView2 已释放的空白窗口；托盘恢复时挂起的宿主只做唤醒，已释放的宿主才重建（若窗口还在屏幕上、WebView2 未释放且未挂起，则只置顶激活，不再重建）。释放与回收结果会写入 `hidden-to-tray`、`disposed` 和 `browser-process-exited` / `browser-process-reclaimed` 日志；隐藏后被 Shell 再次请求显示时会记录 `hidden-window-rehidden` 并拒绝该请求，因此不会留下空白的配置窗口。通过托盘菜单“退出”始终会真正释放后台手势服务并结束进程。
- 托盘菜单提供“打开配置”、“暂停 WuGesture”和“退出”；菜单为自绘圆角样式并跟随配置界面主题（浅色/深色/跟随系统），不再使用系统默认灰色下拉框。暂停项会暂停手势识别和边缘操作，但保留后台进程和配置界面。暂停时仅系统托盘图标切换为灰度 + 54% 不透明度（与配置页侧栏暂停态的品牌图标一致），并在托盘提示文字中标记“已暂停”，任务栏窗口图标不变。

职责目录：

- `Application`：程序入口、主窗体生命周期、自绘标题栏、窗口状态、单实例唤醒、配置工作流、应用选择、WebView2 宿主、主题偏好和宿主消息契约。
- `Configuration`：手势配置模型、默认值、归一化、存储、WebDAV 同步和配置契约。
- `GestureEngine`：全局输入、手势识别、规则匹配、边缘操作和动作执行核心。
- `Overlay`：透明覆盖层、轨迹/提示/OSD 渲染及其 UI 线程反馈协调。
- `Updater`：发行版查询、更新包下载/校验/解压和退出后替换安装目录的 PowerShell 辅助脚本；不直接改动正在运行的安装目录。替换成功后才以 `--updated` 参数重启新版本，使配置窗口自动打开“关于&更新”页。

资源：

- `Resources\wu.svg`：应用品牌图标的矢量母版，同时供 Web 侧栏品牌标识直接加载。
- `Resources\wu.ico`：由 `wu.svg` 生成的多尺寸 Windows 应用图标（16–256px），用于可执行文件、任务栏、窗口左上角和托盘；修改母版后运行 `scripts\generate-app-icon.ps1` 重新生成。
- `Resources\Osd\*.svg`：音量 OSD 的静音、低、中、高四态图标，作为 `EmbeddedResource` 编译进程序集，运行时由 `OsdIconLibrary` 解析成 `GraphicsPath` 并按 24×24 网格缩放；不再依赖外部 PNG 文件。亮度 OSD 图标暂时仍由 `LevelOsdRenderer` 用 GDI+ 手绘，后续可沿用同一目录扩展。
- `Resources\Sounds\*.mp3`：未匹配超长彩蛋语音（`nsgyzcsbs.mp3` 对应「你是故意找碴是不是？」，`ngmhhy.mp3` 对应「你干嘛~哈哈~哎哟~」），作为 `EmbeddedResource` 编译进程序集；运行时由 `DirectShowUnmatchedHintAudioPlayer` 按需释放到 `%LocalAppData%\WuGesture\sounds\<文件名>` 后交给 Windows 自带 DirectShow（`quartz.dll`）以相对系统音量 50% 播放，不依赖外部音频文件或第三方包。
- `src\WuGesture.App\Web\src\assets\fluent\`：配置界面图标（Fluent UI System Icons，Microsoft，MIT License），`regular\` / `filled\` 两套按图标键名命名的 24px SVG 共 47×2 个，附 `LICENSE.md` 与 `NOTICE.md`（来源、本地改动与图标对照）；由 Web 前端 `icons\appIcons.js` 注册、`AppIcon` 按外观设置的图标风格偏好切换（默认 `default` 未选中空心/选中态实心；`auto` 随界面风格联动；`line` / `filled` 全局覆盖），与宿主内嵌的 OSD 图标相互独立。

## 手势引擎

路径：

```text
src\WuGesture.App\GestureEngine
```

该目录只保留输入、识别、匹配、边缘操作和动作执行的运行时核心；宿主、配置和透明覆盖层分别位于同级的 `Application`、`Configuration` 和 `Overlay` 目录。

关键文件：

- `MouseHook.cs`：低级全局鼠标钩子，处理左/右/中键的按下与抬起、鼠标移动、垂直滚轮和横向滚轮；在独立的高优先级后台消息线程中安装和接收回调，服务层再按需要把 UI 工作投递回 WinForms 线程，避免前台窗口/WebView 消息阻塞全局输入 hook 链；回调耗时超过 10ms 时按每秒最多一条记录 `slow-hook-callback` 警告，用于发现重新引入的阻塞调用。
- `KeyboardShortcutRecorder.cs`：低级键盘 hook，用于配置界面录制快捷键并吞掉录制期间的原生键盘事件；录制完成、取消或释放时立即卸载 hook，下次开始录制才重新安装，避免录制过一次后全系统按键都要经过 UI 线程。
- `HotkeyDisplayFormatter.cs`：把配置里保存的 Windows 虚拟键名（`Oem6`、`D1`、`NumPad3` 等）转换成界面和提示使用的可读键名；固定表覆盖修饰键、数字、小键盘、特殊键和方向键，OEM 键优先按当前键盘布局用 `GetKeyNameText` 解析、美式布局静态表兜底；运行时手势/边缘提示、动作失败通知和 WebView `keyDisplayNames` 映射共用这一份逻辑。
- `GestureService.cs`：手势服务的门面与生命周期——安装/卸载左/右/中键、移动和滚轮低级 hook，先按下的右键/中键作为触发键，把钩子事件按顺序投递到解析线程，并转发配置变更（匹配器、灵敏度、排除应用、全屏/桌面禁用、目标窗口模式、暂停、录制、边缘点击设置）；同时把边缘点击事件和跟踪控制器的会话、录制、预览、进度与失败事件转发给 UI，并持有只供覆盖层判断新旧会话的 `HasNewerSession`。会话状态机与规则执行见 `GestureTrackingController.cs`，钩子线程抓取门控见 `GestureCapturePolicy.cs`。
- `GestureTrackingController.cs`：跟踪中会话的状态机与事件编排——开始跟踪与起始诊断、移动采样、粘滞修饰、滚轮累计与整格处理、预览/进度发布、取消、松键后的录制回传、小位移边缘点击回退、规则匹配与动作派发（滚轮与松键规则共用 `ActionDispatcher`）；普通方向手势绘制中当前方向路径未匹配任何规则时发布未匹配方向预览（`IsUnmatchedDirectionPreview`，按方向序列去重，粘滞鼠标键修饰同样生效，录制态不发布），命中规则或滚轮预览仍走原逻辑（命中规则时把当前方向序列随规则预览写入会话）；松键时先对追加释放点后的完整轨迹识别并匹配，若最终不匹配但当前可见的是本会话规则预览，则用最后已匹配规则预览的方向序列按松键时的按钮/修饰/作用域重新匹配并执行，只要最终或回退得到规则就不受 `PathLength < minimumGestureDistance` 小位移分支拦截，只有无任何匹配规则且无有效规则预览时才保留原小位移边缘点击/回放点击分支；未匹配方向预览、已清除/取消的预览不会触发回退；所有可变状态只在解析线程读写，轨迹进度只保留最新一帧、松键和最终识别事件按原顺序投递，录制结果携带触发键和修饰键回传前端；滚轮连续规则立即执行、单次规则松键执行，滚动期间轨迹与提示保持显示。滚轮累计、整格切分、方向切换余量复位和方向路径冻结仍由 `WheelGestureController` 负责。
- `GestureCapturePolicy.cs`：钩子/采集门线程侧的手势门控策略与 volatile 配置快照——解析光标下的目标窗口（`start-window` 按 `WindowFromPoint` 取根窗口，`current-window` 取前台窗口），按排除应用（只检查 `IsGestureExcluded`，即排除项的「禁用手势」开关，不看 `DisableEdgeActions`）、桌面禁用和全屏禁用判断是否禁止手势，持有并启停 `GestureCaptureGate`；与解析线程的 `GestureSessionPolicy` 各自保留一份配置副本，维持拆分前“钩子即时生效、解析队列顺序生效”的双份语义。
- `GestureSessionPolicy.cs`：解析线程侧的目标与禁用策略，以及 `GestureExecutionContext` 模型——按目标窗口模式解析起始窗口、作用域上下文和排除项（手势排除只看排除项的「禁用手势」开关，按起始窗口或当前前台窗口匹配），判断全屏/桌面是否禁用手势；配置由 UI 线程经解析队列顺序写入。
- `GestureSessionFeedback.cs`：会话反馈事件的发布通道——预览命中、预览清除和进度变化的 UI 线程投递与释放校验，以及跟踪进度只保留尚未处理的最新一帧的合并节流；进度去重和预览状态仍由 `GestureSession` 持有。
- `EdgeActionExecutor.cs`：边缘点击动作的共享执行核心，把边缘动作配置转换成运行时规则后交给 `ActionExecutor`（目标窗口缺失时使用当前窗口）；手势服务和边缘操作服务各自保留日志键与失败事件。
- `EdgeClickHintPublisher.cs`：边缘点击提示的“显示 / 完成 / 清除”状态机，锁内推进版本号后把事件投递到 UI 线程；只有状态真的变化时才推进版本号，迟到事件不会覆盖新状态。
- `ActionDispatcher.cs`：滚轮规则和松键规则共用的派发器——解析目标窗口、拒绝桌面/Shell 窗口控制目标、把快捷键/窗口控制/运行程序投递到后台串行队列，或在 start-window 模式下先激活再执行；执行动作时传入手势路径末端坐标（亮度动作用它定位目标屏）；快捷键注入前确认目标在前台（约 150ms），失败时回退为直接投递单键并记录诊断；执行结果用 `ActionDispatchResult` 带回目标检查/前台激活时间戳和诊断字符串。
- `EdgeClickController.cs`：边缘点击的完整状态机——点击绑定归一化与热区匹配、左键按下即吞并显示提示、右/中键抬手判定、6px 位移容差、提示显示/完成/清除、执行与失败事件；门控组合了暂停、录制、休眠恢复抑制、边缘动作排除开关（只检查 `IsEdgeActionExcluded`，即排除项的「禁用边缘操作」开关，不受「禁用手势」影响）和全屏禁用。
- `WheelGestureController.cs`：滚轮手势的可变状态——按 120 刻度累计并切出整格（单次最多 5 格）、方向切换时清空余量、第一次命中滚轮规则时冻结方向路径、记录单次规则待松键执行的动作；识别、规则匹配、预览和执行仍由 `GestureTrackingController` 负责。
- `ThrottledLogGate.cs`：限频日志开关（先 `Volatile.Read` 快检、再 CAS 抢占），供鼠标钩子、手势捕获门控和边缘轮询复用同一套“每个间隔最多一条”模板。
- `UiThreadDispatcher.cs`：把工作投递到抓取到的 UI 同步上下文，没有上下文（测试宿主或服务未启动）时同步执行，手势服务和边缘操作服务共用。
- `GestureStartDiagnostics.cs`：异步记录诊断启动标记、每次手势起始分段耗时、首条有效移动到轨迹首帧提交的分段耗时，以及命中规则后从松键到 UI 反馈和动作完成的分段耗时；日志位于 `%LocalAppData%\WuGesture\diagnostics\gesture-start-latency.log`，单文件达到 1MB 时保留上一份轮转日志，主日志写入失败时会把错误写入 `%TEMP%\WuGesture-gesture-diagnostics-error.log`。
- `GestureSession.cs`：保存单次手势的 `Tracking -> Completing -> Idle` 生命周期、会话编号、轨迹和预览/进度缓存。松键后会先固化旧会话的 UI/动作快照并立即回到 `Idle`，因此下一笔不等待最终覆盖层收尾；旧会话的视觉回调会在已有更新会话时被丢弃。跟踪中按下触发键之外的鼠标键会作为粘滞修饰加入当前会话，不会取消旧会话；只有触发键抬起后重新按下才会开始下一笔，被替换旧按键迟到的抬起事件仍会被吞掉。只要会话消费过滚轮就把 `HasWheelActivity` 置位，松键时据此跳过一次“小位移重放点击”的回退。`PreviewActionName`/`PreviewSessionId` 记录当前可见的规则预览，`TryBeginPreview` 只在规则名变化时返回 true，清空提示后同一规则可以重新显示，避免重复滚轮格或移动刷新时重复渲染相同提示；`PreviewRulePattern` 保存最后一次已匹配规则预览的方向序列快照（同名规则重复预览也会更新为最新序列），供松键最终不匹配时所见即所得回退重匹配，`IsRulePreviewActive(sessionId)` 判断本会话是否有带方向序列的规则预览；`PreviewDirectionPattern` 记录未匹配方向预览的方向序列，`TryBeginDirectionPreview` 只在方向序列变化或从规则预览切换过来时返回 true（同一方向不重复重绘），`HasPreview` 统一判断是否存在任一预览，`ClearPreview`/`Cancel`/`Start` 同时清除两类预览及规则预览方向序列。
- `GestureFeedbackCoordinator.cs`：订阅手势 UI 事件，在 UI 线程按会话编号过滤陈旧更新，负责轨迹/提示覆盖层及手势相关 WebView 消息；`MainForm` 仅提供配置和宿主资源回调。滚轮修饰期间记录当前提示规则名，并在进度更新时把提示锚点跟随最新轨迹末端，避免滚动中提示停留在旧位置。预览命中为未匹配方向预览时只显示方向箭头/彩蛋短语提示（`ShowUnmatchedGestureHint`）并取消轨迹高亮（保持非激活色），不写入滚轮规则名；命中规则的预览仍显示规则名与手势路径并高亮轨迹。未匹配提示由 `UnmatchedHintFeedback` 编排：同一笔手势内固定首次抽中的彩蛋短语，首次出现播放一次对应内置语音，松手（`OnProgressChanged` 非跟踪 / `EndPath`）、取消（`OnPreviewCleared`）、切到匹配规则提示、录制完成、边缘点击/滚动提示覆盖与释放时立即停止语音并重置短语会话；`uiSettings.gestureHint.easterEggEnabled`（默认 `true`）关闭时 >20 方向仍按普通方向箭头显示且不播放语音；`uiSettings.gestureHint.easterEggSoundEnabled`（默认 `false`）独立控制彩蛋音效：仅 `easterEggEnabled && easterEggSoundEnabled` 才播放，音效关闭时仍按单会话固定逻辑显示彩蛋短语（照常抽取、不改变短语选择）但不播放；`MainForm.ApplyUiSettings` 每次配置应用都会调用协调器的 `ApplyUiSettings(uiSettings)`，配置热更新关闭彩蛋或手势提示时立即停音频并把当前未匹配预览从短语切回方向箭头（重新开启彩蛋时切回彩蛋短语并重新播放），仅关闭音效时立即停音频但保留当前彩蛋短语、重新开启音效不立刻重播当前手势（下一笔手势生效）。未匹配松手触发的 `EndPath` 会立即清除方向箭头/彩蛋提示与轨迹线（不等待显示/淡出时长），命中规则的提示仍按原逻辑停留/淡出。边缘点击提示的显示、完成和清除也在这里转成覆盖层调用，与手势预览共用同一提示泡泡。边缘滚动提示由 `EdgeActionService` 的 `EdgeScrollHintRequested` 事件驱动：同一名称、同一锚点连续触发时只重置自动隐藏计时器，不重绘气泡；名称或锚点变化时才重新显示；`edgeScrollHintEnabled`、局部 `hintEnabled` 与音量/亮度 OSD 开关共同决定是否显示。构造函数可注入 `IUnmatchedHintAudioPlayer`（默认 `DirectShowUnmatchedHintAudioPlayer`）便于测试。
- `EdgeActionService.cs`：在独立后台线程按约 16ms 轮询真实光标位置，并监听滚轮，负责暂停/排除/全屏门控（排除只检查 `IsEdgeActionExcluded`，即排除项的「禁用边缘操作」开关；无任何启用的边缘排除规则时匹配器提前返回 false 不做窗口/进程查询）、触发顺序和动作筛选；轮询线程会刷新滚轮专用的门控状态快照，因此低级滚轮 hook 回调只做快照读取、边缘规则命中和同步吞键，命中的动作由独立串行工作队列执行，避免前台进程/全屏查询、WinForms UI 队列或安全软件介入拖住全局滚轮链。轮询已完全移出 UI 线程，命中的动作仍通过 `Post` 回到 UI 线程执行；任意鼠标键按住时会立即跳过排除和全屏判断并同时禁用边缘滚轮动作，避免与手势起始竞争、也避免一次滚动同时触发手势滚轮和边缘滚轮；摩擦边会排除角落区域，按沿边方向的反向位移计数并在触发后防重复，滚轮边命中时会吞掉原始滚轮事件，并投递 `EdgeScrollHintRequested` 供覆盖层显示动作名称；局部设为“不显示”时直接跳过该事件。光标位置改用带返回值检查的 `GetCursorPos`：锁屏、UAC 或唤醒过渡期间该调用会失败，而 `Cursor.Position` 会静默返回 `(0, 0)`（正好是左上角），曾经因此每次唤醒都误触发左上角动作；休眠恢复后还会额外忽略 2 秒光标采样，等输入桌面稳定。
- `EdgeHitTester.cs`：集中四角、普通边缘、摩擦边和边缘点击的屏幕几何命中计算，并提供到边距离计算；边缘点击按配置厚度夹取 1–16px 并排除 18px 角落，保留屏幕遍历和边界优先级。
- `FrictionTracker.cs`：维护单次摩擦边的位移方向、计数、触发后冷却和超时重置状态。
- `EdgeActionConfigNormalizer.cs`：将当前版本的边缘动作配置规范为运行时所需形态；边缘点击归一化鼠标键并清空滚轮方向，四类边缘操作都保留 `program` 动作。
- `EdgeActionFormatting.cs` 和 `EdgeLocation.cs`：分别提供边缘动作失败名称格式化及运行时边缘位置模型/配置位置映射；`EdgeActionNameFormatter` 还提供按下提示用的 `GetHintName`，未命名时优先回退到快捷键/窗口/音量等命令摘要。
- `ForegroundWindowFullscreenDetector.cs`：判断当前前台窗口是否处于无边框全屏，供手势和边缘操作的全屏禁用设置共用；Win32 查询部分只做窗口句柄取数和委托，几何/样式判断在 `FullscreenWindowHeuristics.cs` 中。
- `FullscreenWindowHeuristics.cs`：全屏判定的纯函数部分——窗口是否覆盖显示器（含 2px 容差、负坐标副屏）、标题栏样式位和带边框最大化窗口识别，便于单元测试。
- `GestureRecognizer.cs`：把鼠标轨迹转换为稳定的方向模式；识别前按有效移动距离抽样，单笔手势保留 8 方向，多笔手势默认回退到更宽容的横/竖方向以贴近 WGestures 手感。
- `GestureRuntimeDefaults.cs`：手势识别和边缘操作运行时阈值常量，包括最小移动距离、识别步数、边缘厚度、摩擦距离、边缘点击的默认/最小/最大感应宽度（5/1/16）与原地松键容差（6px）、超时、滚轮一格对应的 120 物理刻度和手势结束后约 300ms 的滚轮抑制窗口。
- `HotkeyDeliveryPolicy.cs`：快捷键动作在前台激活失败后的纯策略：只有单个非修饰键才允许降级投递；判断当前前台是否已最小化或属于 Shell UI（这两种状态无法由后台进程接管，不再等待激活）；并构造 `WM_KEYDOWN`/`WM_KEYUP` 的 `lParam`（扫描码、扩展键位、抬键的前一状态/转换位），便于单元测试。
- `GestureMatcher.cs`：将识别出的鼠标键、鼠标键修饰集合、方向模式和滚轮修饰与已加载规则进行匹配，并按作用域优先级选择命中项；`Match` 与 `MatchWheel` 都要求修饰集合精确相等。
- `GestureScopeContext.cs`：用于规则匹配的窗口 app/有序分类上下文模型。
- `ForegroundWindowScopeContextProvider.cs`：读取前台窗口或指定窗口句柄的进程名，进程信息统一通过 `WindowProcessCache` 获取。
- `WindowProcessCache.cs`：窗口句柄到进程身份的短期缓存（64 项、1 秒过期，命中时校验进程号防止句柄复用），供手势起始、排除项判断和 16ms 边缘轮询共用，避免这些线程反复做跨进程查询。
- `ProcessImageQuery.cs`：用 `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` + `QueryFullProcessImageNameW` 读取进程名和可执行文件路径，不再枚举模块；安全软件的受保护进程上 `Process.MainModule` 实测可达 700ms，而该方式约 0.15ms。查询本身超过 50ms 时记录 `slow-image-query` 警告，读取失败时才回退到 `Process.GetProcessById`。
- `ApplicationExclusionMatcher.cs`：按进程名或可执行文件路径匹配排除项并维护 `hasGestureRules` / `hasEdgeActionRules` 规则标志；`IsGestureExcluded` 只匹配 `DisableGestures == true` 的条目、`IsEdgeActionExcluded` 只匹配 `DisableEdgeActions == true` 的条目（两个开关互不影响，都关的条目保留但不拦截），无对应规则时提前返回 false；窗口到进程身份的解析与缓存由 `WindowProcessCache` 承担，避免在 hook 线程和 UI 轮询里做重量级跨进程查询。
- `ConfiguredScopeContextProvider.cs`：用配置里的应用程序列表把窗口进程名映射到有序分类列表，供作用域匹配使用。
- `ActionExecutor.cs`：按动作类型执行命令；快捷键通过 Win32 `SendInput` 执行，并按目标窗口线程的键盘布局用 `MapVirtualKeyEx` 补全扫描码和扩展键标志（Flutter 应用按扫描码区分物理键，扫描码为 0 会导致 Ctrl+C/V 等快捷键被丢弃）；前台激活失败时，单键降级投递会优先发给目标窗口线程的焦点窗口（`GetGUIThreadInfo`），焦点窗口不属于目标顶层窗口时退回目标窗口本身。窗口控制通过 `ShowWindow`、`SetWindowPos` 和窗口消息执行。快捷键注入失败（输入桌面切换、目标窗口完整性级别更高）时会先补发一次全量抬键避免 Win/Alt/Ctrl 卡住，再间隔 30ms 重试，最多 3 次；仍失败时抛出的异常带有按键名、成功注入的事件数和 Win32 错误码，便于从日志定位。程序动作对 `.exe`/`.com` 使用 `ProcessStartInfo.ArgumentList` 直接启动，保持字面量参数语义；其他路径改用 `UseShellExecute`，由默认关联程序打开文档、快捷方式、批处理或脚本，参数在这条路径上按 Shell 规则补引号。两种情况都不等待退出、不主动提权；Shell 打开文档时 `Process.Start` 可能返回空进程句柄，这视为成功而非失败。命中桌面、桌面托管窗口或其他 Shell UI 窗口（任务栏、任务视图、开始菜单、搜索）的窗口控制动作会直接忽略；音量/亮度会调用对应控制器并显示 OSD；亮度动作入队时携带手势路径末端坐标（`ActionDispatcher` 传入），无显式坐标时在入队瞬间用 `GetCursorPos`/`Cursor.Position` 捕获手势或光标所在屏幕。
- `DesktopWindowClassifier.cs`：通过桌面 Shell 窗口类以及父/拥有者链识别 `Progman`、`WorkerW` 和桌面视图，供窗口控制动作排除桌面目标；遍历逻辑在 `DesktopSurfaceWalker.cs` 中，Win32 句柄查询通过委托注入。
- `WindowControlTargetPolicy.cs`：判断窗口能否接收窗口控制和手势前置激活。只放行真正的应用窗口：先取顶层窗口，拒绝隐藏或已被 DWM 遮蔽（其他虚拟桌面、挂起 UWP）的窗口，再沿属主链用桌面分类器和 Shell UI 规则排除任务栏、任务视图、Alt+Tab 切换器、开始菜单、搜索、Shell 弹层以及 Shell 宿主进程的窗口。
- `ShellUiWindowHeuristics.cs`：Shell UI 窗口判定的纯函数部分——维护 Shell 窗口类清单（任务栏、任务视图、Alt+Tab 切换器、开始菜单、搜索、桌面外壳等）、Shell 宿主进程清单（explorer、ShellExperienceHost、StartMenuExperienceHost、SearchUI、TextInputHost、SiHost 等）、允许接收窗口控制的 explorer 文件夹窗口类清单，以及可见/未遮蔽窗口判定，便于单元测试。
- `DesktopSurfaceWalker.cs`：桌面外壳判定的纯函数部分——沿父窗口/属主窗口向上查找并去重，限制最多遍历 32 个关联窗口，各 Win32 查询由调用方传入。
- `AudioController.cs`：通过 Windows Core Audio API 读取和设置系统主音量、静音状态；没有默认音频设备或 COM 激活失败时只暂停 2 秒，之后自动重试，蓝牙耳机重连或音频服务恢复后无需重启应用。
- `BrightnessController.cs`：重写后的系统亮度控制器，按手势发生位置解析目标显示器（`MonitorFromPoint` → `GetMonitorInfoW` 取得设备名，`EnumDisplayDevicesW` 以 `EDD_GET_DEVICE_INTERFACE_NAME` 取得设备接口路径，如 `\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{GUID}`；与 WMI 比较前规范化为去掉 `\\?\` 前缀、`#` 换成 `\`、去掉末尾 `{GUID}` 与 `_N` 后缀），对目标屏做 DDC/CI 读写自检（写回当前值并回读验证），可写则按 min/max 映射 0–100 并在写后回读真实值；否则仅当目标屏 DeviceID 命中 WMI `WmiMonitorBrightness*` 实例（内置屏）时走 WMI，校验 `ReturnValue`（显式非 0 视为失败且不重试；为 `null` 即系统不返回时不视为失败，以回读 `CurrentBrightness` 为准）并回读 `CurrentBrightness`：写入后允许短暂回读延迟，在约 500ms 上限内每 35ms 轮询回读（最多 15 次），回读在容差内匹配期望值即成功，中间值或持续读取失败不视为成功、重试耗尽才判失败并记录重试次数与最后一次回读；DDC 写入后同样做轻量回读轮询（约 200ms 上限、每 30ms、最多 7 次，沿用 DDC 回读容差）；两者不可用或写入失败返回未应用（不支持），不降级到 Gamma 等软件调光。每次枚举物理显示器后都释放 `DestroyPhysicalMonitors` 句柄；`InvalidateCache()` 只递增缓存代数。另提供 `DiagnoseAll()` 供设置页「亮度调节检测」使用：用 `EnumDisplayMonitors` 枚举所有活动显示器，对每屏做 DDC/CI 读写自检（读取 min/cur/max 并写回当前值回读，同时记录 0–100 当前亮度）与 WMI 实例匹配 + 写回自检（匹配 `WmiMonitorBrightness` / `WmiMonitorBrightnessMethods` 实例，读当前值、`WmiSetBrightness` 写回当前值并回读校验，`ReturnValue` 规则与调节一致），再经 `BrightnessDiagnosticPolicy` 归纳通道、当前亮度、失败原因与主屏优先排序；`WmiMonitorID` 的厂商/友好名称仅作显示补充，读取失败不影响诊断。诊断是无破坏性的（不改变亮度、不写配置、不读写 `MonitorCapabilityCache`），并与 `Adjust` 共用私有 `HardwareSync` 锁串行执行，避免与亮度队列并发改写 DDC/WMI 或并发访问缓存字典。
- `BrightnessDiagnostics.cs`：亮度调节检测的模型与纯逻辑——`BrightnessDiagnosticDisplay`（`deviceName` / `deviceId` / `modelId` / `displayName` / `isPrimary` / `isWmiMatched` / `wmiOutcome` / `ddcOutcome` / `channel` / `currentBrightness` / `supported` / `reason`）、线协议取值常量、`BrightnessDiagnosticPolicy.Evaluate`（DDC 可写优先选 DDC，否则仅 WMI 实例匹配且写回自检通过才选 WMI，其余为不支持并生成细分原因）、`ExtractModelId`（从设备接口路径或 WMI `InstanceName` 取 `LEN9053` 之类型号段）、`ResolveDisplayName`、`DecodeWmiIdString`（解码 `WmiMonitorID` 的 uint16 名称数组）与主屏优先的稳定排序 `Sort`。
- `BrightnessChannelPolicy.cs`：亮度通道选择、DDC 读写自检结论（可写/只读/不可用）、百分比与 DDC 原始值映射、回读容差、WMI 写入成功判定、写入后回读轮询判定（WMI 约 500ms 上限 / 35ms 间隔 / 最多 15 次，DDC 约 200ms 上限 / 30ms 间隔 / 最多 7 次；`EvaluateWmiWriteAttempt` / `EvaluateDdcWriteAttempt` 返回 Retry/Succeeded/Failed，显式非 0 `ReturnValue` 立即失败，旧值/中间值/读取失败按预算重试，匹配期望才成功）和目标屏设备接口路径与 WMI `InstanceName` 的规范化匹配（去 `\\?\` 前缀、`#`→`\`、去末尾 `{GUID}` 与 `_N` 后缀，严格相等）的纯逻辑，供控制器与单测共用；同时保存不支持提示文案。
- `MonitorCapabilityCache.cs`：按目标屏身份键（`HMONITOR|设备名|DeviceID`）缓存探测出的亮度通道；显示器拓扑变化或目标屏变化时通过缓存键或 `Invalidate()` 递增代数失效重探，字典只在亮度队列的串行工作循环中读写（亮度调节检测不读写该缓存）。
- `BrightnessAdjustmentQueue.cs`：把亮度调节放到后台串行队列执行，并合并连续滚轮输入与最新手势锚点，避免 DDC/CI 等慢调用阻塞鼠标钩子或主 UI；不再缓存亮度基准，每次由控制器读取目标屏真实当前值后叠加增量并回读，成功时显示回读亮度的 OSD，不支持时经 `LevelOsdOverlay` 请求手势提示样式提示。
- `LevelOsdOverlay.cs`：音量和亮度 OSD 的线程安全请求入口，把手势、边缘操作和后台亮度队列的显示请求投递到主 UI 线程；另提供 `ShowBrightnessUnsupported(anchor)` 把“当前显示器不支持系统亮度调节”的提示请求（由 `MainForm` 复用 `MouseTrailForm.ShowGestureHint` 以手势提示样式显示）投递到 UI 线程，即使手势提示开关关闭也照常显示一次。
- `MouseInput.cs`：当移动距离太小，不足以构成手势时，重放一次普通右键或中键。
- `GestureInputCapture.cs`：在钩子回调内同步决定捕获/吞键；维护触发键、粘滞修饰集合、当前物理按住的鼠标键、被吞掉 down 的键和迟到抬键状态，并把路径事件无等待交给解析器。左键单独按下时始终放行，手势开始前已经按住的键不算修饰也不会被吞；手势结束后遗留的修饰键 up 继续吞到松开。捕获门控优先读取 `GestureCaptureGate` 快照。滚轮捕获在按住手势键且未暂停/录制时启用（不要求该按键配置滚轮规则），因此绘制手势期间的滚动不会传给目标程序；会话消费过滚轮后还会在结束后短时吞掉残留滚轮，避免快捷键触发后的滚动泄漏到目标程序。
- `GestureCaptureGate.cs`：在独立后台线程按 32ms 刷新"当前窗口是否禁止手势"的不可变快照（窗口句柄 + 是否拦截 + 时间戳，200ms 过期），内容包含排除项、桌面禁用和全屏判定；低级 hook 按下时只比较窗口句柄并读取布尔值，快照缺失、过期或窗口不匹配时才回退到一次同步判定，从而把 hook 线程与窗口/进程查询解耦。读取光标位置时会检查 `GetCursorPos` 的返回值，失败（锁屏、UAC、唤醒过渡）时保留上一份快照，避免把零坐标当成桌面窗口。刷新异常按每 10 秒最多一条记录 `refresh-failed`。
- `GestureParserWorker.cs`：独立最高优先级解析线程的 FIFO 工作队列；合并未处理的移动事件，并保证松键事件前先处理最后一个移动点。每个队列动作单独捕获异常并记录，线程意外退出后会在下一次入队时自动重建，避免单次异常让整条手势流水线永久失效。
- `GestureDirection.cs`：8 方向枚举。
- `GestureWheelDirection.cs`：滚轮修饰方向枚举（`Up` / `Down`）。
- `GestureRule.cs`：运行时规则以及快捷键、窗口、音量、亮度和程序动作模型；`WheelModifier` 非空时表示该规则需要方向路径 + 滚轮修饰共同匹配，`ExecuteOnWheel` 控制每格连续执行还是松键执行一次。
- `UnmatchedGestureHint.cs`：未匹配方向/彩蛋提示的纯内容定义——阈值 `EasterEggDirectionThreshold = 20`、内部写死短语池（`你是故意找碴是不是？` / `你干嘛~哈哈~哎哟~`）、`UnmatchedGestureHintContent(Text, IsEasterEggPhrase, EasterEggPhraseIndex, IsNewEasterEggPhrase)`；静态 `Resolve(pattern, nextPhraseIndex?)` 对空 pattern 返回空、≤20 返回 `OverlayMetrics.ToDirectionSymbols` 方向箭头、>20 用注入索引或 `Random.Shared` 抽取并夹紧；`CreateDirectionSymbols` / `CreateEasterEggPhrase` 供会话状态复用。彩蛋是否启用由配置 `uiSettings.gestureHint.easterEggEnabled` 控制（默认 `true`，设置页「启用彩蛋」开关，无说明文字），彩蛋语音由独立的 `uiSettings.gestureHint.easterEggSoundEnabled` 控制（默认 `false`，设置页「彩蛋音效」开关），短语池与阈值本身仍写死在内部。
- `UnmatchedGestureHintSession.cs`：单笔手势会话内的固定短语状态——按 `sessionId` 记录已选彩蛋短语索引，首次 >20 时随机一次并标记 `IsNewEasterEggPhrase = true`，同会话后续方向变化复用同一句（`false`）；会话切换或 `Reset()` 清空已选短语；≤20 方向不消耗随机；可注入随机索引便于确定性测试；`Resolve(sessionId, pattern, easterEggEnabled = true)` 在 `easterEggEnabled == false` 时清空已选短语并直接返回方向箭头（不消耗随机）。
- `UnmatchedHintAudio.cs`：彩蛋语音抽象与映射——`UnmatchedHintAudioClip`（`IntentionalTrouble` / `WhatAreYouDoing`）、`UnmatchedHintAudioMap`（短语索引 0/1 → 片段 → 嵌入资源 `WuGesture.App.Resources.Sounds.nsgyzcsbs.mp3` / `ngmhhy.mp3` 与缓存文件名）、`IUnmatchedHintAudioPlayer`（`Play(clip)` / `Stop()` / `Dispose()`）。
- `UnmatchedHintFeedback.cs`：未匹配提示的纯状态编排（可注入 fake 播放器测试）——组合 `UnmatchedGestureHintSession` 与 `IUnmatchedHintAudioPlayer`；会话切换先停旧音频；`ResolveUnmatched(sessionId, pattern, easterEggEnabled = true, soundEnabled = true)` 在彩蛋首次出现且 `soundEnabled` 时播放对应片段，同句后续方向变化不重播（默认 `soundEnabled = true` 仅保留无配置上下文直接调用的旧语义，协调器始终传入配置值 `easterEggSoundEnabled`，配置默认 `false`）；`easterEggEnabled == false` 时返回方向箭头、停止活动音频且不播放；`soundEnabled == false` 时仍返回彩蛋短语（单会话固定短语逻辑照常、不改变短语选择）、停止活动音频且不播放；方向预览/非彩蛋停止音频；`Reset()` 停止音频并清空短语会话（命中规则、清除、松手、取消、其它提示覆盖、释放等路径调用）；`Dispose()` 幂等停止并释放播放器。
- `DirectShowUnmatchedHintAudioPlayer.cs`：基于 Windows 自带 DirectShow（`quartz.dll` 的 FilterGraph COM 对象，零第三方依赖）的彩蛋语音播放器——按需将嵌入 mp3 幂等释放到 `%LocalAppData%\WuGesture\sounds\<文件名>`（经 `AppPaths.GetLocalAppDataDirectory("sounds")`，临时文件 + `File.Move(overwrite: true)`，已存在且长度一致直接复用）；通过 `RenderFile` 构建默认 MP3 解码 + 音频渲染管线，用 `IBasicAudio::put_Volume` 把本进程音频会话音量设为相对系统音量的 50%（`PlaybackVolumePercent = 50`，对应 -6.02 dB = `PlaybackVolumeHundredthsDb = -602`，即线性振幅 ×0.5，不修改系统总音量；`ResolveVolumeHundredthsDb` 按 20×log10(percent/100) 换算，0 = 静音 -10000，100 = 0），再 `IMediaControl::Run` 异步单次播放；`Stop()`/`Dispose()` 通过 `IMediaControl::Stop` 并释放 FilterGraph 立即停止，重复调用幂等；需在 STA 线程（覆盖层 UI 线程）调用。选型依据：本机实测 `mciSendStringW` 的 `mpegvideo` 驱动不可用、`waveaudio` 不支持 `setaudio` 音量，因此改用 DirectShow。资源缺失、目录/文件占用、COM 不可用、渲染/音量/播放/停止失败只记录 `AppLogger.Warning`，不抛异常；资源释放与音量换算提供可测静态方法。
- `MouseTrailForm.cs`：全虚拟桌面的透明分层覆盖窗，负责窗口生命周期、鼠标穿透、渲染编排和画面提交；DIB/HDC 后台缓冲、整窗/脏矩形提交和资源释放委托给 `LayeredOverlaySurface`。启动后预热窗口句柄、缓冲和全透明分层位图，但空闲时保持隐藏，避免覆盖自动隐藏任务栏；重新显示时直接提交实际脏区域，不重新创建图形资源或清空整个虚拟桌面。新轨迹接管旧提示时会合并两者脏矩形后一次清除、重绘和提交，提示和 OSD 淡出帧也只重绘自身区域；命中手势结束时同样按旧轨迹与提示范围处理，避免重复更新整个虚拟桌面。未匹配手势绘制中通过 `ShowDirectionGestureHint` 把仅方向箭头的提示更新到覆盖层；`EndPath` 结束时若当前提示是未匹配方向提示（`IsDirectionSymbolsHint`），会把它与轨迹的脏矩形合并后立即清除并停止提示计时，不等待手势提示的显示/淡出时长，边缘点击/滚轮命中等其他提示仍按原有逻辑进入自动隐藏。首次 `UpdateLayeredWindow` 提交失败会记录 Win32 错误、窗口状态和缓存/当前虚拟屏幕信息，并通知主窗体异步重建整套覆盖层资源。即使轨迹线关闭，提示仍可单独使用此覆盖层显示。覆盖层只在创建时是 `TopMost`，又因为 `WS_EX_NOACTIVATE` 永不激活，所以在 topmost 层内不会自行上浮；因此每笔新手势开始绘制、提示或 OSD 首次显示时会用 `SetWindowPos(HWND_TOPMOST, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE)` 把它重新插到 topmost 层顶部，避免晚于覆盖层创建、随后变成 topmost 的窗口（例如更新完立刻启动的程序）长期压在覆盖层之上；每次手势最多调用一次，不移动、不缩放、不激活、不触发重绘。覆盖层在构造时缓存虚拟屏矩形和对应尺寸的 DIB，因此显示缩放变化时必须重建整套资源：`MainForm.OnDpiChanged` 直接调度覆盖层恢复，覆盖层自身收到 `WM_DPICHANGED` 时也通过 `ScreenGeometryChanged` 通知主窗体（覆盖层横跨整个虚拟屏，只有它所在的那块显示器会收到该消息）。
- `MouseTrailRenderer.cs`：管理手势路径、轨迹画笔和增量轨迹绘制。
- `GestureHintRenderer.cs`：管理规则命中提示的样式、尺寸定位、显示/淡出计时和同层绘制；手势松键时预览提示立即按配置开始自动关闭，最终提示无缝接续预览并按同一配置重新计时，避免最终识别回调延后时提示停留。`TryExtendAutoHide` 供连续边缘滚动在名称和锚点未变时只重置停留计时器，不触发重绘。`ShowDirectionSymbols` 显示“仅方向箭头”的未匹配预览：方向箭头作为主体沿用各造型的字号/颜色/宽度布局与 `ResolveBoundsCore`，使用 `Segoe UI Symbol` 字体保证箭头可见，不显示规则名、不走“已触发”回退、不绘制右侧手势路径徽章/文字也不自动隐藏；`IsDirectionSymbolsHint` 标识当前提示为未匹配方向预览，`Clear()` 立即移除提示并停止计时、恢复透明度。`showGesturePath` 关闭时实际参与量宽/布局/绘制的路径为空（含定位预览），不预留路径宽度、不绘制路径文字或徽章。宽度一律按内容自适应（已移除宽度百分比/自动宽度字段；规则提示最大宽度为工作区宽减 24 DIP，未匹配方向/彩蛋预览单行展开并夹紧工作区），左右内边距统一取 `gestureHint.horizontalPadding`（0–64 DIP、默认 20，按 DPI 缩放，四造型量宽/绘制共用）；规则提示高度取 `heightPercent`（2–25、默认 5）按工作区高度换算，最小高度下限 24 DIP×DPI（不超过工作区高）而非造型预设高度；圆角按 `cornerRadiusFollowPreset` 决定使用造型预设（minimal 胶囊取短边一半）或自定义 `cornerRadius`（0–80、默认 16，夹到短边一半，允许 0 直角），旧配置缺布尔字段时按旧 0 哨兵/默认值推断。淡出计时委托 `OverlayFadeController`，圆角路径与颜色/透明度换算使用 `OverlayGeometry` / `OverlayColor`。
- `OsdIconLibrary.cs`：从 `Resources\Osd\*.svg` 嵌入资源加载 OSD 图标并缓存 `GraphicsPath`，按图标族内容包围盒统一缩放后绘制；音量按 0 或静音、1–33、34–66、>66（含超过 100 的值）选择四态图标，`currentColor` 在绘制时替换为 OSD 文字色；资源缺失或解析失败时返回 false，由调用方回退到手绘图标并记录一次日志。
- `OsdSvgParser.cs`：把 OSD 图标使用的有限 SVG 子集（path、line、polyline、polygon、rect、circle、ellipse 与 fill/stroke 继承）解析成 `OsdIcon`；不支持 CSS、渐变、transform 等，遇到非法输入抛 `FormatException` 交由 `OsdIconLibrary` 记录并缓存失败。
- `SvgPathParser.cs`：SVG path 数据解析器，支持 M/L/H/V/C/S/Q/T/A/Z 及相对命令，弧线按不超过 90° 的贝塞尔段近似。
- `OsdIcon.cs`：OSD 图标模型与绘制单元——`OsdIcon`（视口、形状、含描边的内容包围盒）、`OsdShape`（填充/描边绘制）、`SvgStyle`、`OsdPaint` 和图标名常量。
- `LevelOsdRenderer.cs`：管理音量/亮度 OSD 的图标、轨道、数值、位置、显示/淡出计时和同层绘制；音量与亮度各自读取 `levelOsd.volume` / `levelOsd.brightness` 独立卡片（颜色、强调色、时长、尺寸、圆角、造型、`classicRowGap`、`textScale`/`iconScale`、`offsetX`/`offsetY`；尺寸由 `width`/`autoWidth`/`heightPercent` 决定，已删除 `height`/`autoSize`，仅保留 `LegacyAutoSize`（JSON `autoSize`）在缺失 `AutoWidth` 时推断宽度并在归一化后清空；`GetEffectiveSize`：`AutoWidth == false` 时宽度取夹紧 120–480 的 `Width`，否则取造型预设宽 × DPI（classic 260 / expressive 240 / fluent 300 / minimal 300）；高度 = `round(造型预设高 × dpiScale × HeightPercent / 100)`（最小 1px，`HeightPercent` 夹 50–200，预设高 classic 120 / expressive 220 / fluent 56 / minimal 64）；圆角按 `cornerRadiusFollowPreset`（默认 true）决定使用造型预设（classic 20 / expressive 32 / fluent 8 / minimal 胶囊）或自定义 `cornerRadius`（0–210、默认 20，允许 0 直角并夹到短边一半），缺布尔字段时按旧 0 哨兵/默认 20 推断）；支持经典 / Expressive / Fluent / 极简四种造型（Fluent 为紧凑横排预设 300×56、圆角 8、2–3 DIP 细进度条，保留静音「静音」与 0 进度条语义；classic 顶部内容行与底部进度条行之间支持 `classicRowGap`（默认 24 DIP、范围 0–48，仅 classic 含 follow→classic 生效；`ComputeClassicRowGap` 按卡片高度动态收敛并保留 8u 底边距，默认 24 还原旧布局）；四种造型共用卡片 `textScale`/`iconScale`（配置 25–400%，默认 100；`ResolveRenderScaleFactor` 渲染实际生效收敛到 25–150%，classic/fluent/minimal 文字放大时同步扩宽读数预留区，expressive 圆形图标按纵向可用空间与卡片宽度双重收敛并下移读数，保持与 `OverlayMetrics`/前端预览一致）；`RenderPreview` 按预览 kind 读取对应卡片。音量图标优先通过 `OsdIconLibrary` 绘制四态 SVG，失败时回退到手绘喇叭；亮度图标暂时仍按 24×24 逻辑网格用 GDI+ 手绘。图标颜色跟随 OSD 文字色，不再依赖嵌入 PNG。淡出计时、圆角路径和颜色/透明度换算与提示气泡共用 `OverlayFadeController` / `OverlayGeometry` / `OverlayColor`。
- `FadeOverlaySurface.cs`：把带淡出透明度的内容先绘制到预乘 alpha 的离屏位图，再合成到共享分层窗口缓冲区，使文字抗锯齿不受透明黑底影响。
- `LayeredOverlaySurface.cs`：分层覆盖窗口的 DIB 后台缓冲——创建屏幕 DC、内存 DC、32 位 DIB 和 `Graphics`，提供整窗 `UpdateLayeredWindow` / 脏矩形 `UpdateLayeredWindowIndirect` 提交，并在释放时恢复旧位图、删除 DIB/DC；提交失败返回 Win32 错误码和 API 名，由 `MouseTrailForm` 负责日志和重建通知。
- `OverlayFadeController.cs`：覆盖层共用的“显示时长 → 淡出”计时模板，先运行显示计时器，到点后按 16ms 帧推进淡出 alpha，内容存在性和淡出时长由持有者提供；提示气泡和 OSD 共用这一套时序。
- `OverlayColor.cs`：覆盖层共用的颜色/透明度换算——0–100 配置值转 0–255 alpha、覆盖 alpha，以及在当前颜色自带 alpha 基础上按配置百分比缩放。
- `OverlayGeometry.cs`：覆盖层共用的圆角矩形路径，半径按短边一半夹取，半径为 0 时退化为直角矩形。
- 运行时窗体会从配置里的 `uiSettings` 读取并应用轨迹颜色、线宽、未激活/激活透明度、提示泡泡外观和显示/淡出时长，以及音量/亮度 OSD 的显示时长、尺寸、圆角和位置。三个渲染器独立维护内容和淡出 alpha，任一层结束都不会清空其他层。

全屏拖拽定位（`Overlay/OverlayPositioning.cs`、`Overlay/OverlayPositioningInputHook.cs` 与 `MouseTrailForm.cs`）：

- 三个浮层（音量 OSD、亮度 OSD、手势提示）可在设置页点击「在屏幕中定位」后进入拖拽定位：宿主在真实桌面上用 `MouseTrailForm` 复用 renderer 的预览绘制（同外观主题、颜色、圆角、尺寸与正式显示一致），只显示目标浮层预览；预览卡片之外的像素仍保持点击穿透。
- 桌面宿主接收 `start-overlay-positioning`（`target: volume|brightness|gestureHint`）后，按当前屏幕工作区和 `uiSettings` 当前偏移开始会话；`stop-overlay-positioning` 或设置页再次触发可结束。鼠标左键按住预览卡片拖动会把偏移夹紧在工作区与 ±2000 范围内，实时通过 `overlay-positioning` 消息（`phase: started/moved/ended/canceled`）回传 WebView；松手提交并写入配置，`Esc`、右键卡片、捕获意外丢失或点击预览外取消并还原起始偏移。
- 定位期间临时移除 `WS_EX_TRANSPARENT`，`WM_NCHITTEST` 仅在预览卡片内返回 `HTCLIENT`，其余区域返回 `HTTRANSPARENT`；结束/取消时恢复点击穿透、卸载输入钩子并隐藏空覆盖层。拖拽实时只在内存更新偏移，松手后通过 `ConfigurationCoordinator.SaveCurrent()` 走现有后台写盘队列落盘，不破坏正常手势轨迹、提示和 OSD 的淡入淡出计时。

手势流水线：

```text
MouseHook
-> GestureInputCapture (high-priority hook callback: capture decision and event enqueue only)
-> GestureParserWorker (dedicated high-priority parser thread)
-> GestureService
-> GestureRecognizer / wheel notch accumulator
-> GestureMatcher
-> ActionExecutor
-> MouseTrailForm
-> WebView 状态
```

重要行为：

- 右键/中键按下后成为本次手势的触发键；触发键按下/抬起在手势跟踪期间会被吞掉。左键不能起手，单独按下时正常点击。
- 触发键之后按下左键或另一个鼠标键会粘滞为该手势的修饰，down/up 都被吞掉，整个手势内持续有效；修饰键抬起不结束手势，触发键抬起才结束。手势开始前已经按住的键既不算修饰也不吞。
- 中键作为触发键时，按下/抬起在手势跟踪期间会被吞掉，避免触发目标程序的原生中键事件；轨迹线会在松开时隐藏并保留资源供下一次手势复用，若命中规则则提示会无缝保留至配置的显示时长结束，再按淡出时长消失。
- 触发键上的横向滚轮只吞掉、不参与规则匹配；垂直滚轮作为滚轮修饰参与匹配。
- 如果移动太小且没有任何规则匹配（也没有有效的已匹配规则预览），就会按原触发按钮重放一次普通右键或中键点击；修饰键点击不补发。短轨迹只要绘制中已命中规则预览（变色/显示规则名），松手就直接执行该规则，不再被小位移分支拦截；松键释放点导致最终方向序列变化时回退到最后已匹配规则预览的方向序列重新匹配执行，未匹配方向预览或已清除/取消的预览不会回退。
- 滚轮手势以“方向 + 修饰”工作：按住右键/中键后先绘制方向手势，再继续按住滚动滚轮。滚轮上/下本身构成修饰符，与当前识别出的方向路径一起精确匹配规则；方向为空 + 滚轮修饰表示按住直接滚动。滚轮事件按 120 的物理刻度累计，方向反转会清零累计，单次事件最多触发 5 格。`ExecuteOnWheel = true` 时每一格立即执行一次并持续响应，松键不再执行，单格动作执行本身不会结束轨迹和提示的显示；`false` 时滚轮只用于选择规则，松开按键时执行一次。滚动期间轨迹和提示保持可见，滚轮方向变化会立即切换到对应规则的提示并跟随最新路径末端，无匹配方向只清除提示、保留轨迹。首次匹配后方向路径冻结，反向滚动会改选最新匹配的单次规则；只要会话消费过滚轮，松键时就不再重放右键/中键点击，并在结束后约 300ms 内继续吞掉残留滚轮。暂停和录制期间滚轮继续传给目标程序；按住手势键期间即使没有配置滚轮规则，滚轮也不会滚动目标应用。
- 移动过程中会增量识别当前轨迹；一旦按当前鼠标键和方向匹配到规则，透明轨迹覆盖层会立即在当前鼠标屏幕底部居中显示规则名。
- 动作仍在右键抬起后发起；提示完成后，快捷键和窗口控制动作按手势顺序在后台队列执行；音量和亮度仍在 UI 线程执行。`start-window` 的目标前置紧贴后台快捷键/窗口控制执行，避免快捷键注入到用户随后切换的窗口；失败会异步上报。快捷键目标无法前置且动作为单个无修饰键时，会降级为直接投递到目标窗口（记录 `hotkey-posted-to-target`），组合键仍跳过。窗口控制动作的目标窗口由应用行为设置决定。
- 窗口控制动作的目标窗口由 `uiSettings.appBehavior.targetWindowMode` 决定：默认 `start-window` 会在鼠标按下时按起点坐标解析顶层窗口，并使用该窗口的进程和分类上下文匹配 `app > category > global` 规则；松开后会直接将该起始窗口设为当前激活窗口，再执行动作。`current-window` 会保留当前活动窗口的规则上下文，并直接对动作执行时的当前窗口执行。两种模式都不依赖鼠标结束位置，起始窗口无法解析时不会执行动作。
- 鼠标手势或边缘操作只会对真正的应用窗口执行窗口控制。桌面 Shell 及其托管窗口（包括 Wallpaper Engine 的桌面宿主）、任务栏、任务视图（Win+Tab）、Alt+Tab 切换器、开始菜单、搜索、Shell 弹层、隐藏窗口和被 DWM 遮蔽的窗口全部跳过，也不会把这些目标设为前台。向任务视图/Alt+Tab 这类 Shell UI 窗口发送“最小化”或“关闭窗口”会让 explorer.exe 在 `Windows.UI.Xaml.dll` 中崩溃（`0xc000027b`）并重启整个 Shell，表现为系统卡死；`explorer.exe` 除文件夹窗口和对话框外、以及其他 Shell 宿主进程的所有窗口都按 Shell UI 处理。快捷键、音量和亮度仍按原流程执行。
- `GestureService` 支持暂停；暂停时保留全局 hook，但不识别、不吞掉中/右键输入，并清理当前轨迹与预览提示，供配置界面录制手势使用。
- `GestureService` 会读取应用行为里的排除项，并按每条排除项的「禁用手势」开关决定是否拦截手势（`IsGestureExcluded` 只匹配 `disableGestures=true`；「禁用边缘操作」开关不影响手势，即使只勾选边缘操作，手势仍可正常使用，反之只禁用手势时边缘操作/边缘点击/边缘滚动仍可用）；`start-window` 在鼠标按下时按起始窗口判断排除项，`current-window` 则按当前前台窗口判断。命中手势排除项时不启动手势跟踪，也不吞掉原始鼠标输入。边缘操作的排除判断见 `EdgeClickController` / `EdgeActionService`，只受「禁用边缘操作」开关控制。
- 开启"在桌面禁用鼠标手势"后，目标窗口是桌面 Shell 视图（`Progman`、`WorkerW`、`SHELLDLL_DefView` 及其子窗口，含 Wallpaper Engine 等桌面宿主）时不启动手势跟踪，原始鼠标输入照常传递；判定复用 `DesktopWindowClassifier`，并随每次配置保存/重载即时生效。
- 托盘暂停和配置界面左上角状态标识共用同一个临时用户暂停状态，配置界面录制暂停则是独立暂停来源；运行时按用户暂停和录制暂停合并后的状态控制 `GestureService` 和 `EdgeActionService`。
- 快捷键录制由后端低级键盘 hook 完成；录制期间会阻止 `Win` 等系统级按键继续传递，松开所有按键后回传组合键。
- 钩子回调必须保持快速：`GestureInputCapture` 只做捕获决定、按键吞入状态和路径事件投递，不会等待手势解析、透明覆盖层或 WebView。`GestureParserWorker` 在独立的最高优先级线程中串行调度 `GestureService` 的路径、规则和会话状态；轨迹、提示、OSD 与 WebView 通知仍通过异步 WinForms 消息投递，不等待返回。动作会切回 WinForms 消息线程或后台动作队列执行。读取窗口所属进程一律走 `WindowProcessCache` / `ProcessImageQuery`，禁止在钩子回调、解析线程或边缘轮询里使用 `Process.MainModule` 或模块枚举：安全软件的受保护进程会让这类调用阻塞数百毫秒，历史上曾导致卡巴斯基窗口上的手势和鼠标移动严重卡顿。
- 动作执行失败会被捕获，并通过 `GestureActionFailed` 上报。

## 配置

后端配置实现路径：

```text
src\WuGesture.App\Configuration
```

配置文件（标准模式）：

```text
%AppData%\WuGesture\wugesture.settings.json
```

设置文件为单个 `wugesture.settings.json`，顶层保留原配置 schema，并额外包含 `windowState` 对象保存窗口位置/大小/最大化状态；便携模式下该文件直接放在 `<程序目录>\wugesture.settings.json`（由 `AppPaths` 统一解析，无 `data` 子目录，便携模式下日志、WebView2 profile 等仍留在 `%LocalAppData%\WuGesture`）。旧 `gestures.json` 在新文件不存在时做一次简单改名，旧 `window-state.json` 不迁移（忽略）。

配置相关文件：

- `GestureConfig.cs`：JSON DTO；`categories` 独立保存空分类，避免以空手势规则作为分类占位；`actions` 保存顶层可复用动作库，`rules` / `edgeActions` 通过 `actionId` 引用，同时保留内嵌 `action` 作为旧版本兼容镜像。
- `GestureConfigContract.cs`：配置和运行时共享的字符串契约常量，包括 scope、鼠标按键、动作类型、操作名、边缘触发类型/位置、边缘滚轮方向、关闭按钮行为和启动模式（`normal` / `admin` / `skip-uac`）。
- `SettingsFileStore.cs`：`wugesture.settings.json` 单文件的共享存储层：进程级锁串行化后台配置写盘与 UI 线程窗口状态写入的 read-modify-write；`WriteConfig` 保留已有顶层 `windowState`，`WriteWindowState` 只替换 `windowState` 并保留配置/其他未知顶层字段；写入经同目录 `.tmp` + `File.Replace`（回退覆盖移动）原子替换并清理临时文件；`wugesture.settings.json` 缺失且同目录有旧 `gestures.json` 时做一次简单改名迁移；旧 `window-state.json` 忽略。
- `GestureConfigStore.cs`：加载、保存、重置默认配置，并处理本地/WebDAV 配置的 JSON 读写（默认路径来自 `AppPaths.GetSettingsFilePath()`，便携模式为 `<exeDir>\wugesture.settings.json`，否则 `%AppData%\WuGesture\wugesture.settings.json`；保存通过 `SettingsFileStore.WriteConfig` 保留窗口状态）与 `LoadedGestureConfig` 组装；`Prepare` 只做 schema 校验、归一化和运行时规则映射而不写盘，供自动保存先应用内存配置、再交给后台写盘。缺少或过旧版本的配置会先备份（本地配置）再按当前默认值补全可读取字段并保存为当前版本，损坏配置才重置；未来版本始终拒绝覆盖。无法读取配置、配置目录不可写或未来版本配置会抛出 `GestureConfigLoadException`，由 `Program` 向用户显示原因后退出；备份失败时保留原文件并以内存配置继续运行，通过 `LoadedGestureConfig.Warning` 交给窗口提示。保存复用 `SettingsFileStore` 的原子写入：先写同目录的 `wugesture.settings.json.tmp` 并刷盘，再用 `File.Replace` 一步替换（不支持替换的文件系统回退到覆盖移动），任何失败路径都会清理临时文件，断电或崩溃不会留下被截断的设置文件。旧版的布尔字段 `uiSettings.appBehavior.runAsAdministrator` 会在与默认值合并之前迁移为 `startMode`（`true` → `admin`，`false` → `normal`），因此旧配置不会在合并时丢掉提权设置，下一次保存后旧字段也不再写回。
- `GestureConfigLoadException.cs`：配置不可读、配置目录不可写或版本高于当前支持版本时抛出的用户可读异常；`Program` 在创建主窗口前显示原因并退出，原文件保持不变。
- `GestureConfigNormalizer.cs`：集中当前配置 schema 的空值补全、UI 设置范围校验和排除项规范化；后端仍是配置校验的最终权威。
- `GestureActionLibrary.cs`：动作库与引用治理入口。加载、保存、导入和 WebDAV 恢复都会在同一次归一化中把缺少 `actionId` 的内嵌动作提升为 `actions[]` 条目（按“名称 + 命令内容”去重、生成稳定的 `act_` 前缀 id），再用库中的命令刷新内嵌镜像；引用存在时以库为准，引用断裂时回退内嵌动作并修复 `actionId`，空快捷键等未配置动作不会进入动作库。绑定自身的显示名称不被库名称覆盖，`schemaVersion` 保持 `1`，旧版本仍可读取内嵌字段。
- `ApplicationIdentityNormalizer.cs`：集中可执行文件名/进程名的规范化，供配置、排除项和应用分类匹配复用。
- `ConfigStorageContract.cs`：单文件设置名（`ConfigFileName = "wugesture.settings.json"`）、旧配置文件名（`LegacyConfigFileName = "gestures.json"`）与顶层窗口状态字段名（`WindowStatePropertyName = "windowState"`）常量。
- `ConfigWriteScheduler.cs`：配置写盘的串行后台队列（单个后台线程 + `Monitor`）。尚未开始的写入会被新的写入直接替换，因此一次拖动只落一次盘；`Flush` 供重载/导入/导出/WebDAV 在读写文件前同步等待，`Dispose` 在退出前等待最后一次写入完成（最多 3 秒）。写盘结果通过 `MainForm.BeginInvokeSafe` 回到 UI 线程后再回执前端。
- `GestureUiSettings.cs`：持久化的 UI 设置模型，包括配置界面外观、侧栏、轨迹窗、提示泡泡、音量/亮度 OSD、手势灵敏度和首次启动引导的完成状态。
- `GestureConfigMapper.cs`：把配置 DTO 映射为运行时 `GestureRule`；快捷键动作的默认名称改用 `HotkeyDisplayFormatter` 生成可读组合，不再直接拼接配置键名。
- `DefaultGestureConfig.cs`：当前用户配置快照的安全默认值，包含全局规则、空分类/应用归属、UI/应用行为和边缘操作；WebDAV 凭据不写入默认配置。
- `DefaultGestureRules.cs`：默认全局规则。
- `WebDavConfigSyncService.cs`：WebDAV 配置备份/恢复服务，负责测试连接、上传本地配置、下载远端配置并按远程路径规则创建目录。远程路径只有以 `.json` 结尾时才按文件名处理，其余按目录追加 `wugesture.settings.json`，并拒绝包含 `..` 的路径；设置页对明文 `http://` 显示传输警告。
- `WebDavProtocolContract.cs`：WebDAV 协议方法、请求头、认证 scheme、媒体类型和超时常量。
- `rules` 消息和保存请求会携带独立 `categories` 列表，空分类无需依赖手势规则或程序归属即可保留。

当前支持的配置：

- `schemaVersion`：当前值为 `1`；本地配置缺少版本或版本过旧时会备份原文件，保留类型兼容的同名字段、以当前默认值补齐缺失或无效字段，并保存为当前版本；JSON 损坏时才重置默认配置，未来版本配置不会被当前版本覆盖。
- `scope`：支持 `global`、`category:<分类名>`、`app:<进程名>`；运行时优先匹配 app，其次按程序分类关联顺序匹配 category（越靠前优先级越高），最后匹配 global。
- `mouseButton`：触发键，支持 `right`、`middle`；`left` 或未知值回退为 `right`，运行时按当前触发键区分规则。
- `modifierButtons`：触发后按下的鼠标键集合，支持 `left`、`right`、`middle` 的子集；会去重、去掉触发键并固定为 `left,right,middle` 顺序，缺省为 `[]`。规则身份由 `mouseButton` + `modifierButtons` + `pattern` + `wheelModifier` 共同决定。
- `pattern`：手势方向列表，例如 `["Down", "Right"]`；留空时必须同时配置 `wheelModifier`，表示按住后直接滚动。
- `wheelModifier`：可选滚轮修饰，支持 `up`、`down`；为空表示普通方向手势。
- `executeOnWheel`：仅在有 `wheelModifier` 时生效；`true` 表示按住期间每滚动一格执行一次（适合音量、亮度等连续控制），`false` 表示滚轮只用于选择规则，松开按键时执行一次。
- `action.type`：支持 `hotkey`、`window`、`volume`、`brightness` 和 `program`；`program` 仅用于普通鼠标手势和边缘点击，其它边缘操作会在加载时降级为空快捷键。
- `action.keys`：按键列表，例如 `["Control", "W"]`；允许为空，表示先保存手势，之后再补命令，空命令规则不会参与运行时执行。
- `action.operation`：窗口控制操作，仅在 `action.type` 为 `window` 时使用；当前支持 `toggle-topmost`、`toggle-maximize`、`minimize`、`close`。
- `action.operation`：音量控制在 `action.type` 为 `volume` 时支持 `increase`、`decrease`、`mute`；亮度控制在 `action.type` 为 `brightness` 时支持 `increase`、`decrease`。
- `action.amount`：音量/亮度的 `increase`、`decrease` 步进值，范围 1-100。
- `action.path` 与 `action.arguments`：程序动作要打开的文件或程序路径和有序参数列表；`.exe`/`.com` 直接启动，其他文件交给 Shell 用默认关联程序打开；路径为空的规则会保留配置但不参与运行，参数仅去除空白和空值，不解析格式。
- `actions`：顶层可复用动作库；每项包含 `id`、`name` 和与内嵌动作相同的命令字段（`type`、`keys`、`operation`、`amount`、`path`、`arguments`）。`id` 由前端生成或归一化阶段按内容哈希生成，保存时由宿主保留；`name` 只用于动作库展示，不覆盖引用方自己的显示名称。旧配置没有该字段时会在加载阶段由内嵌动作自动补全。
- `actionId`：手势规则和边缘操作对 `actions[]` 的引用。存在且有效时以库中的命令为准；为空或引用断裂时回退内嵌 `action` 并自动修复。保存时同时写入 `actionId` 和内嵌 `action` 镜像（dual-write），保证旧版本应用仍能读取配置。
- `edgeActions`：独立的全局边缘操作列表；每项包含 `enabled`、`triggerType`、`location`、`mouseButton`、`wheelDirection`、`frictionCount`、`actionName`、`hintEnabled`、`actionId` 和 `action`。`triggerType` 支持 `corner`、`friction`、`wheel`、`click`；`corner` 的位置为四角，`friction/wheel/click` 的位置为四边，`wheel` 额外区分滚轮 `up/down`，`click` 额外用 `mouseButton` 区分 `left/middle/right`（默认全部关闭）。`actionName` 是可选的动作名称，空字符串表示未命名；未命名时 UI 和运行时按命令摘要回退，仍为空时再使用触发类型、位置、鼠标键与滚轮方向生成的描述。名称不会在命令变化时自动改写。`hintEnabled` 是边缘点击和边缘滚动的局部提示三态：缺省或 `null` 跟随对应全局开关，`true` 始终显示，`false` 不显示；配置序列化时省略 `null`。
- `categories`：独立的分类名称列表，用于保留尚未配置手势或关联程序的空分类。
- `applications`：应用程序归属列表，每项包含 `name`、`displayName`、`path`、`categories`；`categories` 是有序分类列表，运行时通过前台进程名匹配 `name`，分类同手势时越靠前优先级越高；`displayName` 只用于 UI 展示和编辑。
- `uiSettings.mouseTrail`：轨迹窗设置，包含 `enabled`、`inactiveColor`、`activeColor`、`inactiveThickness`、`activeThickness`、`inactiveOpacity`、`activeOpacity`；`enabled` 关闭时不再绘制轨迹线。
- `uiSettings.appearance`：配置界面外观设置，包含 `theme`、`colorSource`、`seedColor`、`schemeVariant`、`uiStyle`、`iconVariant`、`hideTitleBar` 和四个标题栏颜色字段；`theme` 支持 `system`、`light`、`dark`，默认 `system` 跟随 Windows 主题，侧栏底部按钮按 `system → light → dark → system` 三态循环，完整配色来源在「主题&外观」页。`colorSource` 支持 `preset`（默认）、`custom`、`system`；`seedColor` 保存种子色；`schemeVariant` 默认 `tonalSpot`。`uiStyle` 是界面风格包 id，默认 `default`，宿主只做宽松格式校验（去空白、转小写、长度 ≤ 32、只允许 `[a-z0-9-]`，非法值回落 `default`），不维护具体风格白名单；风格是否存在由前端 `theme/uiStyles.ts` 注册表判定并回落 `default`（当前已注册「MD3 经典」`default`、`expressive`「Expressive 胶囊」与 `fluent`「Fluent 轻量」），运行时写入 `document.documentElement.dataset.uiStyle`，由 `styles/ui-styles/_<id>.scss` 覆盖 `--wg-*` 语义变量与 `data-*` 钩子（新增纯令牌风格只需新增 SCSS 令牌包、在 `_index.scss` 的 `@use`、注册表加一项；需要新视觉钩子时给节点补 `data-*` 属性即可，桌面端无需改动）。用户在「主题&外观 > 界面风格」切换后写入草稿并随配置保存，默认配置与默认值仍为 `default`。`iconVariant` 是图标风格偏好，默认 `default`：`default` 普通/未选中图标为线性、侧栏导航与列表当前选中/激活项为填充（`AppIcon` 的 `selected`），`auto` 跟随界面风格（`default` 线性，`expressive` / `fluent` 填充，未知风格回落线性），`line` 强制线性，`filled` 强制填充；宿主宽松校验（去空白、转小写，合法值 `default` / `auto` / `line` / `filled` 保留，非法或空值回落 `default`）并在 `rules` payload 的 `appearance.iconVariant` 下发，用户在「主题&外观 > 图标风格」选择「默认 / 跟随界面风格（当前：线性/填充）/ 线性 / 填充」，手动选择后切换界面风格不改变图标变体，选回 `auto` 恢复联动、选回 `default` 恢复空心/选中实心，选择随配置保存并同步到所有 `AppIcon`。`hideTitleBar` 是否隐藏自绘标题栏，默认 `false`，由「主题&外观 > 窗口」的「隐藏标题栏」开关切换，随配置保存、导入导出和 WebDAV 同步；开启后整条自绘标题栏消失（不新增拖动区/窗口按钮，可用 Win+↑/↓/←/→、Alt+F4、Alt+Space 与托盘操作窗口），页面铺满客户区；标题栏显示与隐藏两种模式下左侧边栏都贴边直角不内缩，仅右侧主内容容器四角 8px 圆角 + 应用最右侧 3px 留白，最大化时取消留白与圆角。`lightTitleBarColor` / `lightTitleBarTextColor` / `darkTitleBarColor` / `darkTitleBarTextColor` 由前端根据当前色板的 `surface-container-low` / `onSurface` 回写（标题栏底色与侧边栏默认表面 `--wg-sidebar-surface` 同色），宿主在保存后立即重绘自绘标题栏和托盘菜单（标题栏底部无分隔线，Win11 1px 窗口边框由 DWM `DWMWA_COLOR_NONE` 去除）。宿主下发的 `systemAccent` 只存在于运行态消息中，不写入配置文件。
- `uiSettings.sidebar`：配置界面侧栏状态，包含 `collapsed` 和 `revealDistance`；`collapsed` 当前默认 `true`，用户收起或展开侧栏后立即保存，配置窗口和 WebView2 重建后恢复该状态，侧栏淡出后会保留滚动位置；`revealDistance` 是侧栏收起后鼠标靠近窗口左边缘的唤醒距离（4-80 像素，默认 24），设置页「设置 > 侧栏」可调，运行时用窗口级 `pointermove` 判断光标进入该范围后展开，不再依赖固定热区。
- `uiSettings.gestureHint`：提示泡泡设置，包含 `enabled`、`showGesturePath`、`displayDurationMs`、`fadeDurationMs`、`fontFamily`、`fontSize`、`textColor`、`backgroundColor`、`backgroundOpacity`、`horizontalPadding`、`heightPercent`、`cornerRadiusFollowPreset`、`cornerRadius`、`appearanceTheme`、`offsetX`、`offsetY`；`showGesturePath` 默认 `true`，控制提示窗右侧是否显示识别到的手势方向（Classic 小号路径文字 / Expressive 圆角路径徽章 / Fluent 次级色小字路径，极简胶囊不显示路径），关闭后量宽与绘制均不预留路径空间。宽度始终按内容自适应（已移除 `widthPercent`/`autoWidth`），`horizontalPadding` 为左右内边距（0–64 DIP，默认 20）；`heightPercent` 范围 2–25、默认 5，规则提示高度按工作区高度百分比换算并保留最小高度下限 24 DIP（不再以造型预设高度为下限）；`cornerRadiusFollowPreset` 为是否跟随造型预设圆角（默认 `true`），`cornerRadius` 为自定义圆角（0–80，默认 16，仅跟随预设为 `false` 时生效，允许 0 直角）；旧配置缺少布尔字段时归一化按旧 0 哨兵或等于默认 16 推断为跟随预设，其余正值视为自定义；停留 300ms。`offsetX/offsetY` 以屏幕工作区中心为原点（0,0 居中），夹紧在 ±2000 且整体限制在工作区内；`appearanceTheme` 为 `follow`（跟随界面风格）/ `classic` / `expressive` / `fluent` / `minimal`。旧 `bottomOffsetPercent` 及 `cornerRadius` 28 旧默认值只用于识别旧配置（旧默认圆角先归 0 再按跟随预设推断，旧位置字段读入后丢弃，偏移默认居中），不再写回。提示绘制在全虚拟桌面轨迹覆盖层而非独立窗体，`enabled` 关闭时不再显示手势命中文本，`displayDurationMs` 为停留时长、`fadeDurationMs` 为 0 时立即消失，百分比字段按当前鼠标屏幕工作区宽高换算。
- `uiSettings.levelOsd`：音量/亮度 OSD 设置，新 schema 为 `{ enabled, volume, brightness }`：`enabled` 为总开关；`volume` / `brightness` 各是完整卡片 `LevelOsdCardUiSettings`，字段包含 `displayDurationMs`、`fadeDurationMs`、`backgroundColor`、`backgroundOpacity`、`textColor`、`trackColor`、`accentColor`（音量默认 `#64C8FF`、亮度默认 `#FFC828`）、`width`（手动宽度 120–480，默认 210，仅 `autoWidth=false` 时生效）、`autoWidth`（是否使用造型预设宽度：默认 `true` 用 classic 260 / expressive 240 / fluent 300 / minimal 300，`false` 用 `width`；旧配置缺少 `autoWidth` 时按旧 `autoSize` 推断）、`heightPercent`（高度占造型预设高度百分比 50–200、默认 100，有效高度 `round(预设高度 × 百分比 / 100)`，预设高度 classic 120 / expressive 220 / fluent 56 / minimal 64）、`cornerRadiusFollowPreset`（是否跟随造型预设圆角，默认 `true`）、`cornerRadius`（自定义圆角像素 0–210、默认 20，仅跟随预设为 `false` 时生效，允许 0 直角；旧配置缺布尔字段时按旧 0 哨兵/默认 20 推断为跟随预设，其余正值视为自定义）、`appearanceTheme`、`classicRowGap`（默认 24、0–48，classic 顶部行与进度条行距）、`textScale`/`iconScale`（默认 100、25–400，渲染实际生效收敛到 25–150）、`offsetX`/`offsetY`（以屏幕工作区中心为原点，默认 0,0 居中，夹紧 ±2000 且整体限制在工作区内）。已删除 `height`/`autoSize`（归一化后不再写回；`GestureConfigStore.MigrateLegacyLevelOsdAutoSize` 仅在旧卡片只有 `autoSize` 没有 `autoWidth` 时把旧值映射为 `autoWidth`）；旧 `volumeColor`/`brightnessColor`/`volumeOffsetX`/`brightnessOffsetX` 及旧扁平字段、旧位置迁移字段已全部移除（本机旧配置已一次性备份并迁移）；OSD 由全虚拟桌面透明覆盖层绘制，不再创建独立窗体；`appearanceTheme` 为 `follow` / `classic` / `expressive` / `fluent` / `minimal`，`fadeDurationMs` 为 0 时立即消失。
- `uiSettings.gestureSensitivity`：手势灵敏度配置，包含 `percent`，范围 0-200，默认 110；100 对应标准手感，数值越高越容易识别短距离手势。
- `uiSettings.appBehavior`：应用行为设置，包含 `launchAtStartup`、`showConfigWindowOnLaunch`、`startMode`、`closeButtonBehavior`、`targetWindowMode`、`webViewRelease`、`webViewReleaseMinutes`、`disableGesturesInFullscreen`、`disableGesturesOnDesktop`、`disableEdgeActionsInFullscreen`、`edgeClickThickness`、`edgeClickHintEnabled`、`edgeScrollHintEnabled` 和 `excludedApplications`；`launchAtStartup` 默认关闭，用户主动开启后才写入自启动项。`showConfigWindowOnLaunch` 默认开启，控制普通启动时是否显示配置窗口，关闭后仅后台驻留并可从托盘打开，开机自启动始终后台运行。`startMode` 默认 `normal`（普通启动）；`admin` 每次启动都以管理员权限重启，UAC 被拒绝或提权失败时应用不启动并直接退出，普通启动会先提示原因，后台启动只记录日志；`skip-uac` 通过最高权限计划任务启动，仅在首次启用和任务失效时请求一次管理员授权，任务创建失败时本次以普通权限继续运行并提示。关闭按钮行为支持 `minimize-to-tray`、`minimize-to-taskbar`、`exit`。`targetWindowMode` 支持默认的 `start-window` 和 `current-window`。`webViewRelease` 决定隐藏到托盘后配置界面的存活策略：默认 `immediate` 立即释放；`5m`/`10m`/`30m`/`never` 分别保留 5/10/30 分钟或直到退出；`custom` 使用 `webViewReleaseMinutes`（1–1440 分钟，默认 5）。保留期间宿主被挂起，恢复时直接唤醒，因此从托盘再次打开几乎无延迟；未知取值回退 `immediate`，分钟数会被夹到合法区间。全屏禁用开关默认关闭，分别停止手势识别和边缘操作。`edgeClickThickness` 是边缘点击的感应宽度（1–16 物理像素，默认 5），在「边缘点击」页顶部调整并立即生效。`edgeClickHintEnabled` 是边缘点击按下提示的全局开关（默认开启），局部 `hintEnabled` 可覆盖它；最终显示还要求 `gestureHint.enabled` 开启。`edgeScrollHintEnabled` 是边缘滚动提示的全局开关（默认开启），同样可被局部 `hintEnabled` 覆盖；音量/亮度动作在对应提示窗开启时不显示气泡。排除项包含 `name`、`displayName`、`path`、`disableGestures`（默认 `true`，旧配置缺字段保持 `true`、显式 `false` 保留）和 `disableEdgeActions`（默认 `false`）；「禁用手势」为 true 时命中的程序不执行鼠标手势（捕获门控、解析门控、跟踪中配置变更取消、录制态保护均只看该开关），「禁用边缘操作」为 true 时禁用触发角/摩擦边/边缘滚动/边缘点击（含提示与轮询门控）且不影响手势；两个开关可任意组合或同时关闭（都关时条目保留但实际不产生拦截）。临时暂停只由托盘菜单和配置界面侧栏状态标识控制，不写入配置。
- `uiSettings.webDav`：WebDAV 备份设置，包含 `address`、`userName`、`password` 和 `remotePath`。设置页可把当前完整配置导出到本地 JSON，或从本地 JSON 导入并覆盖主配置文件；本地导入/导出不包含窗口状态（`BuildExportDocument` 会移除设置文件顶层的 `windowState`，导入只替换配置并保留本地窗口状态）。导出的 JSON 会清空 `webDav.password`，本地配置和 WebDAV 备份仍保留口令。设置页也可测试 WebDAV 连接；测试当前配置成功后，才允许把当前完整配置保存到 WebDAV，或从 WebDAV 下载配置并覆盖本地配置；恢复后会刷新规则匹配、边缘操作、应用行为和 UI 设置。地址使用明文 `http://` 时设置页会显示传输警告；远程路径只有以 `.json` 结尾才按文件名处理，否则按目录追加 `wugesture.settings.json`。
- `uiSettings.update`：更新设置，包含 `checkForUpdates`（默认 `true`）和 `source`（`gitee` 或 `github`，默认 `gitee`），编辑入口在侧栏最外层的「关于&更新」页（更新源和启动时自动检查开关可直接编辑，页面同时保留检查更新按钮与状态提示；旧 `/settings/update` 路由重定向到 `/about`）。进程启动时只自动检查一次；关闭开关后手动检查仍可用。Gitee 是默认源，国内访问更稳定；检查时会比较两个源的版本号并取较高者，因此任一源落后都不会造成回退安装，两个源都不可用时才报告失败。更新包下载到 `%LocalAppData%\WuGesture\updates\<版本>`，校验通过后由独立的 PowerShell 脚本在当前进程退出后替换安装目录并重启，替换日志写入 `%LocalAppData%\WuGesture\logs\update-*.log`。
- `uiSettings.onboarding`：首次启动引导设置，当前包含 `welcomeCompleted`（默认 `false`）。前端在收到宿主 `rules` 消息后才判断，避免默认值先触发弹窗；完成或跳过后写回 `true` 并随主配置保存，因此导入/导出和 WebDAV 恢复会一并带上该状态，恢复默认设置后会重新弹出。侧栏底部「?」打开的帮助弹窗提供「重新观看引导」，只重开弹窗、不清除标记。

默认初始配置不包含 WebDAV 凭据、分类或具体程序归属，仅保留全局规则、界面偏好及已启用的边缘操作；后续新增配置字段仍由默认值和归一化逻辑补齐。

数值归一化规则在宿主和前端保持一致：能读出数值的字段只做区间收敛（越界时贴到最近的边界，不丢弃用户设置），缺失、类型错误或无法解析时使用该字段自己的默认值；只有音量/亮度步进把 0 和负数视作“未设置”，统一回退到默认步进 5。排除项按进程名识别：保存前去掉目录和扩展名（`notepad.exe` 存为 `notepad`），比较时忽略大小写；只有两侧都带路径时才改用路径比较。

默认全局规则：

```text
Left        -> 返回 / Alt + Left
Right       -> 前进 / Alt + Right
Down,Right  -> 关闭窗口
DownLeft    -> 最小化
Down,Left   -> Enter
UpRight     -> 最大化
```

## WebView 前端

路径：

```text
src\WuGesture.App\Web
```

Web 前端有独立项目地图：

```text
src\WuGesture.App\Web\PROJECT_STRUCTURE.md
```

根文档只记录桌面宿主和 Web 子项目之间的集成关系；页面、路由、组件、图标、前端状态模块、WebView 消息细节、TypeScript 类型检查（`pnpm typecheck`）和仅开发环境注册的 `#/dev/md3` 设计令牌预览页以 Web 子项目文档为准。

宿主集成：

- 配置界面由 WebView2 承载：桌面宿主通过虚拟主机 `https://appassets.wugesture.invalid/` 加载宿主输出目录中的 `Web`；窗口使用宿主自绘标题栏（`TitleBarController`，窗体侧接线见 `MainForm.Chrome.cs`），标题为 `WuGesture`。`uiSettings.appearance.hideTitleBar` 开启时整条自绘标题栏消失（不新增拖动区/窗口按钮），`App.vue` 通过 `resolveAppShellClasses` 给根容器按需附加 `app-shell--frameless`（仅标记 `hideTitleBar`）与 `app-shell--content-rounded`（仅非最大化：应用最右侧 3px 留白 + 右侧主内容容器 `.app-shell__content` 四角 8px 圆角，左侧边栏保持贴边直角不内缩；标题栏显示/隐藏均生效），最大化时去掉内容圆角与留白贴满屏幕；最大化状态由宿主 `window-state` / `status.windowMaximized` 同步。界面结构、侧栏和页面交互见 Web 子项目文档。
- `Web/index.html` 只保留铺满窗口的 `#app` 和主题背景色：Vue 挂载前的空窗期由宿主进程的透明启动动画（`BootSplashForm.cs`）负责，页面本身不再内联骨架或旋转弧。`Web/src/App.vue` 在配置和初始路由都就绪、并且浏览器画出一帧后向宿主发送 `ui-ready`，宿主据此显示主窗口并让动画收尾；宿主重建 WebView2（冷启动普通显示、更新重启或托盘恢复）时窗口是隐藏的，rAF 可能被节流，所以前端同时挂了一个 200 ms 的兜底定时器，不会因为等不到帧而卡住。
- 手势列表和动作库名称列共用全局类 `.inline-name-field`（`styles/_components.scss`），列表尺寸、状态叠层与键帽视觉集中在 `styles/tokens/_list.scss` 的 `--wg-list-*` / `--wg-row-*` / `--wg-sortable-*` / `--wg-keycap-*` 语义变量（含名称列的 `--wg-list-inline-field-font-size` / `-line-height` / `-font-weight`），页面壳、侧栏、区块卡片与边缘卡片集中在 `styles/tokens/_layout.scss` 的 `--wg-card-*` / `--wg-shell-*` / `--wg-sidebar-*` / `--wg-edge-*` / `--wg-focus-ring-*` 语义变量，通用控件（按钮、图标按钮、输入/选择器、搜索框、复选框/开关、弹窗、滚动条）集中在 `styles/tokens/_control.scss` 的 `--wg-control-*` / `--wg-icon-size-*` / `--wg-icon-button-*` / `--wg-button-*` / `--wg-field-*` / `--wg-dialog-*` / `--wg-scrollbar-*` 语义变量（单行输入统一 40 高、8 圆角、`outlineVariant` 描边，弹窗无描边 28 圆角、24 内边距，弹窗内部区块用 `surfaceContainer` / `surfaceContainerLow` 色块 + 16 圆角（`--wg-dialog-block-*`）替代边框与分隔线，弹窗/选择器选项行走 `--wg-dialog-option-*`（默认连续行无分割线、实色 hover，Expressive 16px 圆角磁贴行），图标 16/20/24 三档）；按钮类控件统一去描边（`AppButton` 的 `outlined` 保留变体名但视觉无边框，`AppChip`、弹窗选项按钮、预设色板按钮、边缘操作热区与可点击卡片同样无描边），默认透明或纯容器底色，hover / focus / pressed 通过 `currentColor` 状态层叠加淡色，输入框 / 下拉框 / 开关仍保留各自描边；默认「MD3 经典」为零装饰线基线：列表容器/表头透明无描边无圆角，表头仅保留 12/16 次要色文字，行 hover/focus 使用整行实色 `surface-container-high`（`--wg-list-inline-field-hover-surface` 透明、聚焦保留 `surface-container-highest` 淡底 + 底部 2px 主色下划线），区块卡 `.section-card` 无描边、16px 圆角、`surface-container` 底，侧栏隐藏右侧分隔线并靠 `surface-container-low` 色阶区分，键帽去描边（`--wg-keycap-border-width: 0px`）并用 `surface-container-highest` 底 + `on-surface-variant` 文字；组件只引用语义变量和各自列宽，界面风格通过 `[data-ui-style]` 覆盖语义变量。空态统一由 `components\ui\EmptyState.vue` 承载（`panel` / `compact` / `inline`，无描边纯色块，边框宽度取 `--wg-list-empty-border-width: 0px`，根节点带 `data-empty-state` 钩子），列表行用 `data-list-row`、选中行用 `data-row-state="selected"`、行内图标操作用 `data-row-action`（由 `--wg-row-action-*` 约束，普通操作默认常显；删除类危险操作附加 `data-row-action="danger"`，默认透明占位并在行 hover / focus-within 或按钮聚焦时显示；侧栏删除仍默认隐藏），表格式列表补充 `data-list-table`（根节点）/ `data-list-head`（表头）/ `data-list-command`（命令列），非表格式行容器标记 `data-list-stack`，手势片段标记 `data-gesture-part="trigger|modifier|direction|wheel|text"`（`default` 不额外着色，`expressive` 改为彩色徽章）；`IconActionButton` 的 class/style/`data-*` 落在 `HoverBubble` 外层触发节点以承载 grid/flex 布局，其余属性与点击事件留在内部 `button`；图标按 16/20/24 三档随按钮尺寸映射（行内 36→20、紧凑 32→16、页面级 40→24）。页面壳四边统一 24 留白（窄内容区 16、expressive 四边 32），页面标题 headline-small（24/32）、描述 body-medium（14/20）次要色，页头与内容间距 24；卡片头用 `.section-heading` + `.section-summary` 显示小号次要色计数摘要（`utils\listCount.ts` 统一口径：未过滤「共 N …」，过滤时「显示 M / N …」），与页面标题重复的卡片头（全局/动作库/排除项）只保留计数摘要，其余保留标题并附计数（「程序 · 3 个」）；侧栏搜索框、工具区新增与子项删除按钮对齐紧凑档 32，子项图标改为无底色容器（颜色继承父级），页脚帮助入口保留 `?` 文字（本地图标注册表暂无 `help-circle` 等合适图标）；关联分类上移/下移改为 `IconActionButton` compact 箭头图标按钮（下移旋转 180°），动作库引用入口统一为 `AppButton` tonal sm 胶囊；列表行前置图标统一为 32 无底色块 + 24 图片（侧栏子项 24 + 图片 24 / SVG 20）。`page-stack` / `section-title` / `section-actions` 只由 `styles/_components.scss` 定义，相邻 `RulesSection` 卡片间距由 `RulesSection` 自身负责、不再依赖页面私有的 `.rules-panel`；`uno.config.js` 只保留 `section-head` shortcut。`styles/ui-styles/_expressive.scss` 是首套非基线风格（id `expressive`，全部规则限定在 `:root[data-ui-style='expressive']`）：24px 去描边区块卡、透明列表容器与隐藏表头、60 高 16px 圆角行磁贴（8px 行距）、彩色手势徽章（键盘键帽保留 1px 描边与次级色）、危险操作后置显隐、28px 圆角纯色空态、primary-container 侧栏激活胶囊与略放大的页面壳间距；弹窗 32px 圆角（`--wg-expressive-radius-dialog`）、28px 留白与 16px 圆角磁贴选项行（8px 间距），下拉浮层 16px 圆角与 16px 圆角磁贴项，提示气泡 12px 圆角。
- 前端主题引擎（`Web/src/theme/scheme.ts`）以 seed 生成浅/深两套 MD3 角色色板并注入 `<style id="md-scheme">`，首屏使用 `localStorage` 缓存（色板和明暗模式分开缓存），挂载前先套用上次的模式，避免深色配置首屏闪白；宿主配置到达前不按默认值改写 `data-theme`。切换明暗只翻转 `data-theme`，切换配色只替换样式文本。自定义取色器的 `input` 事件只更新草稿，每帧最多重算一次色板且不写缓存，关闭取色器时才补写缓存并持久化。前端在配置加载后把标题栏四个颜色字段回写为色板的 `surface-container-low` / `onSurface`（标题栏底色与侧边栏默认表面同色，去掉底部分隔线后由 DWM `DWMWA_COLOR_NONE` 去除 Win11 窗口边框），宿主保存配置时同步更新标题栏、WebView 默认底色和托盘菜单。界面风格与主题同策略：`theme/uiStyles.ts` 是风格注册表（当前注册 `default`、`expressive` 与 `fluent`），`theme/applyUiStyle.ts` 把归一化后的 id 写入 `document.documentElement.dataset.uiStyle` 并缓存到 `localStorage`（`wugesture.ui-style.v1`）；宿主在 `WebViewHost` 文档创建脚本中同时注入 `data-theme` 与 `data-ui-style`（来自配置 `uiSettings.appearance.uiStyle`，注入前按同一宽松规则校验），前端挂载前优先保留宿主注入值、其次读取缓存，非法值回落 `default`，宿主配置到达前不按默认值覆盖缓存；主题&外观设置页（`pages\settings\theme\index.vue`）的「界面风格」单选组切换时立即调用 `applyUiStyle` 并经 `useUiSettingsDraft` 写回配置，`useAppearanceTheme` 同时监听 `uiStyle`。`theme/iconVariant.ts` 维护界面风格到默认图标变体的映射（`auto` 时 `default` → 线性，`expressive` / `fluent` → 填充）与响应式状态（`currentUiStyle` + `currentIconVariantPreference`，偏好默认 `default`），解析优先级为显式 `AppIcon variant` > 手动偏好（`appearance.iconVariant` 的 `line` / `filled`）> 默认偏好 `default`（`selected` 选中态填充、否则线性）> 按界面风格映射（`auto`）；`applyUiStyle` / `applyCachedUiStyle` 只同步当前风格（不覆盖图标风格偏好），`useAppearanceTheme` 监听 `appearance.iconVariant` 并在宿主配置加载后同步，`main.js` 首屏通过 `localStorage`（`wugesture.icon-variant.v1`）恢复上次偏好，`AppIcon` 读取响应式结果（含 `selected`）自动切换 Fluent Regular / Filled 图标（显式 `variant` 优先覆盖）。
- 宿主下发的 `rules` WebView 消息包含程序集 `appVersion`、配置、规则、程序、边缘操作和 UI 设置；运行态程序和排除项会附带应用图标，外观设置还会附带仅运行态的 `systemAccent`。
- 运行时动作失败通过 `gesture-action-failed` / `edge-action-failed` 通知前端（携带动作名和错误信息），前端用 Snackbar 提示并对同一错误做 5 秒去重，不再静默丢弃。
- 更新流程使用独立消息：前端发送 `check-update`、`start-update`、`cancel-update`、`open-update-page`，宿主回传 `update-available`、`update-none`、`update-error`、`update-progress`、`update-failed`、`update-restarting`、`update-completed`；具体字段见 Web 子项目文档。
- `WuGesture.App.csproj` 在 `.NET` 构建前自动执行 `pnpm exec vite build --outDir <宿主输出目录>\Web`；Vite 会清空该最终输出目录，源码 `Web` 目录不会被覆盖。普通构建输出到 `$(OutputPath)\Web`，`dotnet publish -o` 输出到实际 `$(PublishDir)\Web`，不生成或复制中间 `dist` 目录。
- 前端构建是增量的：`WebFrontendSource` 收集 `Web` 目录下除 `node_modules`、`*.md`、`*.test.*` 和 `*.spec.*` 之外的所有文件，作为 `BuildWebFrontend` 目标的 `Inputs`，输出为宿主 `Web\index.html`；源文件都不比 `index.html` 新时 MSBuild 直接跳过整个 `vite build`（只改 C# 的构建不会再跑前端）。测试文件不进入前端产物，也不会触发前端重建。Vite 会对资源名做哈希，任何真实前端改动都会重写 `index.html`，因此这个比较不会漏构建。

## 测试

测试工程路径：

```text
tests\WuGesture.App.Tests
├─ Application       # 宿主、协调器、WebView 消息与配置操作测试
├─ Configuration     # 配置存储、归一化、映射、动作库与调度器测试
├─ Contracts         # 前后端共享契约快照测试
├─ GestureEngine     # 识别、捕获、匹配、策略与窗口控制测试
├─ Overlay           # 浮层图标解析、定位、未匹配彩蛋/语音编排与 Fluent 浮层测试
├─ Updater           # 更新服务测试
├─ GlobalUsings.cs
├─ TemporaryDirectory.cs
└─ TestData.cs
```

`WuGesture.slnx` 包含桌面应用工程与 xUnit 测试工程。测试工程通过 `InternalsVisibleTo` 访问需要覆盖的内部纯逻辑，不直接驱动全局鼠标 hook、窗口前置或 WebView2；启用 `UseWindowsForms` 只是为了引用 `CloseReason` 等平台类型，测试本身不创建窗口。应用与测试工程都在 csproj 通过 `<Using Include="WuGesture.App.Configuration" />` 全局引入配置命名空间，对应 `Configuration/` 目录的 `WuGesture.App.Configuration` 命名空间。`Directory.Build.targets` 在解析程序集引用前移除 WebView2 包无条件附带、但项目未使用的 WPF 程序集引用，避免其引用的 WindowsBase 5.0 与 .NET 10 引用程序集冲突（MSB3277）。

当前单元测试覆盖：

- `GestureRecognizer`：有效移动距离、单笔 8 方向、多笔首段归一化和灵敏度。
- `GestureSession` / `GestureInputCapture`：会话生命周期、进度去重、捕获与吞键状态、触发键/粘滞修饰/预按键、暂停中断和迟到抬键。
- `WindowControlTargetPolicy` / `ConfigurationCoordinator` / `UpdateService`：可注入 Win32 查询的窗口控制目标判定（Shell 类与宿主进程、explorer 文件夹白名单、属主链、桌面/遮蔽）、配置保存/重载/导出/WebDAV 失败路径、发布信息解析与更新包 SHA256 校验。
- `WebViewOutboundPayloadFactory` / `WebViewHost` 守护：出站消息字段形状（状态含 `windowMaximized`、`window-state`、录制、配置/WebDAV 结果、应用选择、亮度诊断结果、更新状态）与 `WebView2._coreWebView2Controller` 私有字段名；配置协调器与界面默认值契约见下一条。
- 前后端共享契约：后端 `UiContractConsistencyTests` 与前端 `constants\uiContract.test.js` 读取同一份 `Web\src\constants\uiContract.snapshot.json`，校验 WebView 消息类型、配置枚举、界面数值边界和 `uiDefaults` 默认值；后端边界同时通过 `GestureConfigNormalizer.Normalize` 的上下界裁剪行为验证，默认值差异（`appearance.systemAccent` 仅前端运行时存在、`sidebar.collapsed` 前后端默认不同）在测试中显式记录。
- `FrictionTracker`：摩擦边方向反转计数、步进阈值、移动超时和触发重置条件。
- `GestureConfigNormalizer`：缺失分区补全、参数裁剪、分类去重、触发键/修饰键规范化、滚轮修饰裁剪与非法值回退、无滚轮修饰时重置触发方式、UI 数值收敛、颜色规范化、排除项清理，以及动作库提升和 `actionId` 引用修复；`webViewRelease` 已知取值保留、未知取值回退 `immediate`、`webViewReleaseMinutes` 夹到 1–1440；`iconVariant` 只接受 `default` / `auto` / `line` / `filled`，非法/空值回落 `default`（大小写与空白宽松处理）；`uiStyle` 缺省或非法格式回落 `default`，合法自定义 id 保留（不校验前端注册表）。
- `GestureConfigMapper`：规则/动作映射、无效动作丢弃、程序参数裁剪、音量步进收敛、触发键/修饰键往返转换、方向路径 + 滚轮修饰/触发方式往返转换。
- `GestureParserWorker`：预启动投递与最新移动点合并，松键前先处理最后一个移动点。
- `GestureMatcher`：`app > category > global` 作用域优先级、分类关联顺序、鼠标按键、完整方向模式、鼠标键修饰集合和滚轮修饰匹配。
- `EdgeHitTester`：多屏坐标、边缘优先级、摩擦边角落排除和到边距离计算。
- `AppLogWriter`：异步 JSONL 写入、轮转、保留和队列溢出标记。
- `WebViewRulesPayloadFactory`：`rules` 消息的配置映射、动作库 `actions[]`、`actionId` 引用、应用图标、应用版本、`keyDisplayNames` 可读键名映射字段，以及 `uiSettings.appearance` 的 `uiStyle` / `iconVariant` / `hideTitleBar` 等字段。
- `WebViewHost`：入站消息来源只接受映射的配置主机（`https://appassets.wugesture.invalid`），拒绝其他主机、http、file/about 和空来源。
- `UpdateCoordinator`：更新提示在窗口最小化或 WebView 未就绪时延迟并在恢复后只提示一次；解除便携禁用后便携模式走正常更新流程（自动检查读取设置、待提示正常发送、无可用更新返回常规提示）。
- `PortableMode`：标准/便携单文件路径（便携为 exe 根目录）与默认存储路径、固定与配置目录派生的互斥体/命名事件及 WebView2 profile、根目录配置文件与切换标记优先级、单文件启用/关闭迁移与源文件缺失写默认配置/保留非空源目录、双向失败回滚与标记清理、程序目录可写检测与切换标记写入、重启参数构造。
- `PortableUpdateStash`：更新暂存启动恢复——目标缺失时复制校验并清理 stash、目标已存在时保留现有并清理、无 stash、失败保留 stash 且不抛异常。
- `SettingsFileStore`：统一文件同时保存/加载配置与窗口状态且互不覆盖、窗口状态保存保留配置与未知顶层字段、缺失/损坏窗口状态回退默认、旧 `gestures.json` 简单改名且不覆盖已有新文件、旧 `window-state.json` 忽略、并发写入保留双方字段、导出/导入不破坏窗口状态。
- `WebViewOutboundPayloadFactory`（扩展）：`status` 载荷的 `isPortable` / `dataDirectory` / `windowMaximized` 字段（不再包含 `programDirectory`），以及 `window-state` 消息的 `type` 与 `maximized` 字段。
- `CommandLineQuoting`：重启命令行参数按 Windows 规则加引号，保留含空格、引号和尾随反斜杠的参数。
- `WebMessageRouter`：按类型分发、状态查询字符串、未知类型忽略、坏 JSON 与处理器异常被兜底且不影响后续消息。
- `CloseRequestPolicy`：标题栏/Alt+F4 与外部 `WM_CLOSE`（手势“关闭窗口”、任务管理器）都视为外部关闭请求，系统关机、`Application.Exit` 和其他系统原因不拦截。
- `TrayVisibilityPolicy`：关闭到托盘只隐藏一次、关闭过程中不再隐藏；隐藏到托盘后只有在“不是托盘恢复、也不是真正退出”的情况下才拒绝 Shell 的外部显示请求。
- `StartupWindowPolicy`：后台启动/关闭显示/更新重启时是否隐藏配置窗口，需要显示窗口的启动是否等待 Web UI 就绪，以及就绪前拦截首次显示、放行后恢复正常显示的判定。
- `BootSplashPlacementTests`：启动动画居中与 DPI 缩放——96 DPI 居中、忽略任务栏 `WorkingArea`、负坐标副屏（左/上/左上）、108/120/144/192 DPI 缩放后仍居中与半点远离零取整、多种屏幕尺寸、小于窗口的屏幕不夹紧、非正 DPI 回退 96。
- `TitleBarLayout`：自绘标题栏的按钮排列（关闭/最大化/最小化从右到左）、点击命中、标题可用区域和 DPI 缩放。
- `WindowStateStore`：DIP→物理像素换算（96/120/144 DPI）、默认尺寸居中、最小尺寸按工作区夹取、越界窗口重新居中、副屏位置保留，以及大于工作区的历史尺寸收缩。
- `GestureConfigStore`：当前配置保存、旧/损坏配置的备份重置、未来版本保护和旧导入拒绝；保存后不残留临时文件、无效配置不会覆盖原文件；`Prepare` 不写盘、空规则被拒绝；旧 `runAsAdministrator` 字段迁移为 `startMode` 且显式 `startMode` 优先。
- `ConfigWriteScheduler`：连续入队只落最后一次配置、`Flush` 等待写盘完成、`Dispose` 在退出前写出挂起的配置。
- `ScheduledTaskLauncher`：计划任务 XML 的最高权限/交互令牌/空触发器/固定命令行/无执行时限，注册命令路径的大小写不敏感比较，以及空 XML、损坏 XML、缺少命令时的状态判定。
- `ConfigurationCoordinator`：编辑器消息到 `GestureConfig` 的全字段映射、缺省分区按空列表处理、`uiSettings` 缺失时保留磁盘上的设置。
- `ProgramActionMappingTests`：程序动作的路径/参数归一化、空路径忽略、`.exe` 非 Shell 启动参数构造，以及文档/脚本走 Shell 打开时的参数补引号。
- `UpdateService`：发行标签解析与版本比较、Windows x64 更新包筛选（排除 debug/预发行包）、发布信息解析与字段回退、从发行说明解析 ZIP 的 SHA256、更新包哈希匹配/缺失/不匹配时的保留或删除、ZIP 路径穿越防护和更新源归一化。
- `ApplicationExclusionMatcher`：排除项路径优先/进程名回退匹配、忽略大小写、空规则、去目录去扩展名的身份归一化；两个独立开关（仅 `DisableGestures` 才手势排除、仅 `DisableEdgeActions` 才边缘排除、互不影响、四种组合、`Update` 重建规则标志、归一化透传、新条目默认 true/false）。`GestureConfigNormalizerTests` / `GestureConfigStoreTests` / `WebViewRulesPayloadFactoryTests` 覆盖旧配置缺 `disableGestures` 保持 true、显式 false 保留、归一化透传与 payload 输出两个字段。
- `EdgeActionConfigNormalizer`：缺 trigger/location 的项丢弃、四类边缘操作都保留 `program` 动作、边缘点击归一化鼠标键并清空滚轮方向、摩擦边/滚轮/边缘点击非法位置回退、四角操作保持原样、`hintEnabled` 三态原样保留。
- `ConfiguredScopeContextProvider`：应用名到分类的映射、忽略大小写、分类裁剪去重、未知应用保持原上下文、重复配置后写覆盖前写。
- `FullscreenWindowHeuristics`：窗口覆盖显示器的边界容差、负坐标副屏、标题栏样式和带边框最大化窗口判定。
- `ActionExecutorHotkeyTests`：常见按键的扫描码补全、方向键和右 Ctrl/Alt 的扩展键标志，以及不同字母不被映射到同一扫描码。
- `HotkeyDeliveryPolicyTests`：单键降级投递的准入判断、前台不可恢复状态（最小化/Shell UI）、`WM_KEYDOWN`/`WM_KEYUP` 的 `lParam` 构造和稳定日志标记。
- `ProcessQueryTests`：通过 `OpenProcess` + `QueryFullProcessImageNameW` 读取当前进程身份、无效 PID 返回失败，以及 `WindowProcessCache` 对空窗口返回失败/空进程名。
- `DesktopSurfaceWalker`：桌面外壳类识别、父窗口/属主窗口遍历、`root`/`rootOwner` 入口、循环链终止和 32 个关联窗口上限。
- `ShellUiWindowHeuristics`：Shell 窗口类识别（任务视图、Alt+Tab 切换器、任务栏、开始菜单、搜索等）、Shell 宿主进程识别、explorer 文件夹窗口与对话框放行、未知 explorer 窗口按 Shell UI 拦截、可见/未遮蔽判定以及大小写不敏感匹配。
- `OverlayPositioning`：偏移/工作区几何夹紧、三个定位目标的线协议映射与 `started → moved → ended/canceled` 会话状态机；`OverlayPositioningInputHook`：定位期间临时键盘/鼠标钩子（Esc、预览外左键）；`WebViewOutboundPayloadFactory`：`overlay-positioning` 回传字段。
- `OsdIconLibrary`：四个音量 SVG 嵌入资源的解析与绘制、0/1–33/34–66/>66 的图标分档（含负值和超过 100 的值）、`currentColor` 换色、未知图标回退，以及 path 的绝对/相对/H/V/Z 命令和椭圆弧近似。
- `GestureHintRenderer`：`showGesturePath` 关闭时 Classic/Expressive/Fluent 量宽变窄、绘制范围不超出收缩后的提示窗（仅纯绘制，不创建窗体）；Fluent 为 8px 圆角轻量单行卡片（预设高 48），路径以次级色小字附在标题后、不画徽章；`Clear()` 立即移除提示并停止计时/恢复透明度（覆盖 `autoHide: false` 预览提示与待自动隐藏提示），正常 `autoHide: true` 提示仍按配置显示/淡出；`ShowDirectionSymbols` 仅方向箭头预览在 Classic/Expressive/Fluent/Minimal 四种造型下箭头可见、不超出边界且不进入自动隐藏，`IsDirectionSymbolsHint` 标识可被立即清除的方向提示；扩展用例覆盖左右内边距按造型扩宽量宽并让文字内移、`heightPercent` 在 2–25 全区间单调增高（600 高工作区默认 5% 约 30px，不再被预设高度 48 吞掉）、圆角跟随预设按造型取经典 16 / Expressive 32 / Fluent 8 / Minimal 胶囊与自定义值（含 0 直角）生效；`GestureConfigNormalizerTests` / `WebViewRulesPayloadFactoryTests` 覆盖 `showGesturePath`、`horizontalPadding`、`heightPercent`、`cornerRadiusFollowPreset` 默认值、归一化保留与载荷字段。
- `GestureSession` / `GestureTrackingController`（未匹配方向预览）：`GestureSessionTests` 覆盖方向预览按方向序列去重、规则预览与方向预览互相切换、`ClearPreview` 同时清除两类预览；`GestureTrackingControllerTests` 覆盖未匹配移动发布方向预览（`IsUnmatchedDirectionPreview`）与同方向去重、方向变化更新、粘滞修饰在方向预览与规则预览间切换、命中规则仍走原规则预览、录制态不发布、滚轮未匹配清除方向预览、未匹配松手仍发布最终进度且不执行动作。
- `GestureSession` / `GestureTrackingController`（待办 #18：短轨迹与松键预览回退）：`GestureSessionTests` 覆盖 `TryBeginPreview` 保存 `PreviewRulePattern` 快照、传入列表后续修改不影响快照、同名规则重复预览更新为最新序列，以及 `TryBeginDirectionPreview`/`ClearPreview`/`Start`/`Cancel` 清理该状态与 `IsRulePreviewActive` 会话判断；`GestureTrackingControllerTests` 覆盖约 30px 短轨迹（低于 `minimumGestureDistance` 45px、高于 `EffectiveMove` 24px）命中规则时绘制中预览并松键执行 `Recognized`（不发布小位移最终进度）、同样短轨迹无匹配规则时仍不执行且保留原点击回放/空 pattern 最终进度、预览命中后松键追加释放点多出一个方向仍按最后已匹配预览规则执行（`Recognized` pattern 用预览序列、路径含释放点）、同名规则重复预览更新回退 pattern、命中后继续画成未匹配方向预览不执行旧规则、取消后不执行、松键时修饰键不再匹配对应规则时不回退执行。
- `UnmatchedGestureHint` / `UnmatchedGestureHintSession` / `UnmatchedHintFeedback` / `DirectShowUnmatchedHintAudioPlayer`：`UnmatchedGestureHintTests` 覆盖内部短语池、20/21 方向阈值、注入随机索引与越界夹紧、空 pattern，以及单会话固定短语（多次方向变化只随机一次、新会话重新随机、≤20 不消耗随机、`Reset()` 后同会话重抽、空 pattern 切会话重置、关闭彩蛋时 >20 也返回方向箭头且不消耗随机）；`UnmatchedHintFeedbackTests` 用 fake `IUnmatchedHintAudioPlayer` 覆盖首次彩蛋播放一次/方向变化不重播、两条短语映射、新会话或 `Reset` 停旧播新（含同一句重播）、方向预览不播放且会话切换停音频、`easterEggEnabled=false` 时不播放/中途关闭立即停音频/重新开启后重新抽取并重播；`soundEnabled=false` 时仍按单会话固定逻辑显示彩蛋短语且不播放、不改变随机抽取、中途关闭停止活动音频并保留短语、同一会话重新开启不立刻重播而下一会话播放、`easterEggEnabled=false` 优先于 `soundEnabled=true` 仍返回箭头且不播放；`Dispose` 幂等；`UnmatchedHintFeedbackTests` 旧的无音效参数直接调用保持“默认播放”语义；`GestureConfigNormalizerTests` / `GestureConfigStoreTests` / `WebViewRulesPayloadFactoryTests` / `UiContractConsistencyTests` 覆盖 `easterEggSoundEnabled` 默认 false、保留用户 true、旧配置缺字段 false、保存往返与 payload/契约输出；`DirectShowUnmatchedHintAudioPlayerTests` 覆盖短语→片段→资源/缓存文件名映射、嵌入 mp3 资源存在且非空、播放音量 50% 相对值换算（`-602` 百分之一分贝、边界 0/100/25/负值/超 100）、资源释放到临时缓存目录幂等/无 tmp 残留/读取锁定时复用已有文件。
- `OverlayFluentTests`：Fluent 浮层造型解析（`follow` + `uiStyle=fluent` 与显式 `fluent`）、预设几何（OSD 300×56 / 圆角 8，手势提示高 48 / 圆角 8）、取色（仅 `follow` 且解析为 Fluent 时取色板派生低对比 surface/轨道色；显式 fluent 与其它造型使用自定义颜色且角色完整，含 BadgeContainer）、渲染器尺寸/圆角与预览边界一致性；`LevelOsdClassicRowGapTests` 覆盖 classic 纵向行间距默认/夹紧/短卡片收敛/其它造型忽略、四种造型文字与图标缩放（25–400% 配置及 150% 渲染上限）像素变化；`OverlayRenderingCollection` 串行化共享 GDI 图标的渲染测试避免并发冲突；`OverlayFluentTests` 覆盖 Fluent 默认高度百分比 5 的提示尺寸与预设圆角；`OverlayCornerRadiusTests` 覆盖 OSD 跟随预设圆角按造型取值（classic 20 / expressive 32 / fluent 8 / minimal 胶囊）、自定义圆角含 0 直角并夹到短边、旧 0 哨兵归一化为跟随预设、自定义 0 直角与预设渲染像素不同（四种造型）；`LevelOsdSizingTests` 覆盖 OSD 尺寸模型（四造型 `autoWidth` 取预设宽 classic 260 / expressive 240 / fluent 300 / minimal 300 且 `heightPercent` 50/100/150/200% 高度为 `round(预设高 × % / 100)`、`autoWidth=false` 用手动 `width` 且高度仍按百分比、手动宽度夹 120–480、`heightPercent` 夹 50–200、默认预设宽 + 100% 高度、旧 `autoSize` 推断 `autoWidth`、DPI 缩放、有效尺寸驱动预览/最终边界）；`GestureConfigNormalizerTests` 覆盖音量/亮度卡片独立归一化、强调色默认与范围、手势提示 `horizontalPadding` 0–64 与 `heightPercent` 2–25 夹紧、OSD `autoWidth`（旧 `autoSize` 推断）与 `heightPercent` 50–200 夹紧、手势提示与 OSD 圆角跟随预设推断（旧 0 哨兵/默认值跟随、显式关闭允许 0 直角、跟随预设下 0 回填默认 16/20）；`UiContractConsistencyTests` 覆盖新契约快照（含移除旧宽度字段与 `levelOsdHeight`、新增 `levelOsdHeightPercent` 50–200、`hintHorizontalPadding`、`hintHeightPercent` 2–25、OSD 默认 `autoWidth: true`/`heightPercent: 100` 并移除 `height`/`autoSize`、`cornerRadiusFollowPreset` 与默认圆角值）。
- `BrightnessChannelPolicyTests`：DDC 只读不可写不选 DDC、DDC 可读写优先选 DDC、写后回读失败不选 DDC、内置屏 WMI 写入成功/失败（`ReturnValue` 非 0 失败、为 `null` 时以回读值为准、回读不匹配失败）、外接屏无 DDC 不误用 WMI、两者不可用返回不支持并带提示文案、百分比/原始值映射与回读容差、增量基于真实当前值并夹紧 0–100、`DeviceID`/WMI `InstanceName` 规范化匹配（`EDD_GET_DEVICE_INTERFACE_NAME` 接口路径对 `DISPLAY\..._N` 匹配，多厂商/多屏 `LEN`/`AUO`/`DEL` 接口路径与 `_0`/`_1` 后缀夹具匹配，外接屏不同 UID/接口路径、旧 PnP 设备 ID 与畸形空值不匹配），以及 `MonitorCapabilityCache` 按屏身份缓存、失效重探与移除。
- `BrightnessDiagnosticPolicyTests`：亮度调节检测的纯逻辑——DDC 可写优先选 DDC 并回传当前亮度、DDC 不可写时 WMI 实例匹配且写回回读通过才选 WMI、WMI 只读/写回失败/读取失败不误判可用、外接屏 DDC 只读与不可用给出细分原因、当前亮度夹紧 0–100、线协议取值映射、设备接口路径/WMI `InstanceName` 提取型号（`LEN9053` / `AUO1234` / `DEL4098` 与畸形输入）、`WmiMonitorID` 名称解码、显示名优先级与主屏优先稳定排序。
- 测试公共夹具：`TemporaryDirectory` 统一配置存储、后台写盘和日志写入测试的临时目录创建与清理；`TestData` 集中配置构造——`Config` / `ConfigWithEdgeActions` / `ConfigWithUi` / `Loaded` 负责配置骨架，`Hotkey` / `Volume` / `Window` / `Program` 负责内联动作，`Rule` / `Edge` 负责全局作用域和右键触发的规则、边缘动作默认值，需要非法原始值（null 列表、空白路径、未知类型）的用例仍直接写对象初始化器；`UpdateCoordinator.StageAvailableRelease` 是检查结果和测试共用的“记录待提示版本”入口，测试不再通过反射写私有字段。`WebViewRulesPayloadFactoryTests` 只保留载荷工厂用例，配置归一化用例归 `GestureConfigNormalizerTests`。

- 前端 `gestureEditorNormalizers`（Vitest）：枚举回退、数值收敛、作用域解析、排除项进程名归一化/去重与两个独立开关（缺省 `disableGestures=true`、`disableEdgeActions=false`，显式 false 保留）、边缘操作合并与边缘点击鼠标键、边缘点击/滚动提示三态与全局开关、手势提示显示手势路径默认值与开关、感应宽度收敛、启动模式白名单和旧布尔字段迁移、外观设置 `iconVariant` 白名单（`default` / `auto` / `line` / `filled`）归一化与非法值回落 `default`、`hideTitleBar` 默认 false 与保留 true/兼容 PascalCase。`GestureConfigNormalizerTests` / `GestureConfigStoreTests` / `WebViewRulesPayloadFactoryTests` 覆盖 `HideTitleBar` 默认 false、保留用户 true、旧配置缺字段 false、保存加载往返与 payload 输出；`WebViewOutboundPayloadFactoryTests` / `UiContractConsistencyTests` 覆盖 `status.windowMaximized`、`window-state` 与契约快照（`appearance.hideTitleBar=false`、`webViewMessageTypes` 含 `window-state`）。新增 `gestureEditor/context/useEditorExclusions.test.js`（新条目默认禁用手势不禁用边缘操作、重复添加保留已有开关、更新单个开关保留另一个并保存）、`pages/exclusions/ExclusionsPage.test.ts`（SSR 两个开关文案/状态/页面描述与切换补丁）。
- 前端 `gestureEditorPayloads`：规则/动作/程序/边缘操作（含边缘点击按键、程序参数与提示三态）/UI 设置（含边缘点击/滚动提示开关）到配置 payload 的映射、分类去重和 WebDAV 签名。
- 前端 `gestureEditorViewModels`：宿主规则与程序到编辑器模型的字段映射、默认值与分类去重。
- 前端 `gestureEditorCollections`：分类/程序侧栏条目的计数合并、空名称过滤和名称排序。
- 前端 `gestureEditorRuntimeMessages`：动作失败文案拼接、空值回退和 5 秒去重窗口。
- 前端 `brightnessDiagnostics`：亮度调节检测消息归一化（成功逐屏字段与枚举/数值收敛、失败清空列表并回退错误文案、缺少 `ok` 按失败处理）与展示文案（标题/副标题、通道/状态、亮度 `%`/不可用、DDC/WMI 自检描述）；`BrightnessDiagnosticCard`（SSR）覆盖说明文案、检测中禁用、逐屏展示、空态与错误态；`useEditorConfigBridge` 覆盖 `brightness-diagnostic` 消息路由。
- 前端 `gestureDirectionSegments` / `gestureEditorOptions` / `useGestureConfigPersistence`：方向箭头与滚轮片段旋转、边缘动作类型选项分层（四类边缘操作都继承独立基类并支持打开文件/程序）、边缘操作关闭弹窗时立即保存和本地保护解除时机；亮度调节检测发送 `diagnose-brightness`、等待期间忽略重复点击、回传后归一化结果以及浏览器预览的失败说明。
- 前端 `theme/iconVariant` / `components/ui/AppIcon`：默认偏好 `default`（未选中线性、选中态实心）、`auto` 风格映射（`default` 线性、`expressive` / `fluent` 填充）、手动 `line` / `filled` 覆盖、切换界面风格保持手动选择、切回 `auto` / `default` 恢复对应语义、显式 `variant` 最高优先级、未知风格/非法偏好回落 `default` 与首屏偏好缓存；`AppIcon.test.ts` 用 SSR 断言默认空心/选中实心、风格联动、手动偏好与显式覆盖渲染结果；`components/sidebar/sidebarSelection.test.js` 覆盖侧栏当前路径与命名路由参数匹配。
- 前端 `usePickerList` / `gestureEditorContext`：动作选择器与已有程序选择器共用的高亮环绕、跳过禁用项、输入法组词早退、搜索重置与 `aria-activedescendant`；手势编辑器上下文的单例状态引用稳定与 facade 键集合。
- 前端 `windowChrome` / `theme/scheme` / `useEditorConfigBridge` / `themeSettingsPage`：`resolveAppShellClasses` 中 `app-shell--frameless` 只由 `hideTitleBar` 决定、`app-shell--content-rounded` 只由非最大化决定（未隐藏+非最大化返回 `['app-shell--content-rounded']`，未隐藏+最大化返回 `[]`，隐藏+非最大化返回 `['app-shell--frameless', 'app-shell--content-rounded']`，隐藏+最大化返回 `['app-shell--frameless']`，空设置/缺省参安全回落）；`theme/scheme.test.ts` 断言标题栏底色为 `surface-container-low`、文字为 `on-surface`；`useEditorConfigBridge.test.js` 覆盖 `status.windowMaximized` 与 `window-state` 消息（含缺失 `maximized` 回落 false）；`pages/settings/theme/themeSettingsPage.test.ts` 用 SSR 渲染断言「窗口」卡片与「隐藏标题栏」开关默认关闭/开启后选中。

测试工程引用 `coverlet.collector`，覆盖率采集使用仓库根目录的 `coverlet.runsettings` 并生成 cobertura 报告：配置显式排除了 WinForms 窗体、WebView2 宿主、覆盖层渲染、低级 hook 和系统硬件/Shell 原生封装等 UI/原生壳层，纯策略、解析器和核心模型保留在统计分母中；CI 会把报告作为构建产物上传，并用 `scripts\check-coverage.ps1` 校验行/分支覆盖率不低于当前下限（行 42%、分支 41%），防止覆盖率悄悄回退。补测试后应同步上调该脚本里的下限。当前覆盖率集中在纯逻辑模块，钩子和动作执行仍然没有自动化覆盖；前端纯逻辑由 Web 子项目的 Vitest 测试覆盖，详见 `src\WuGesture.App\Web\PROJECT_STRUCTURE.md`。

## 构建与发布

构建：

```powershell
dotnet build WuGesture.slnx
```

默认 Debug 构建输出：

```text
artifacts\debug\WuGesture
```

默认 Debug 可执行文件名：

```text
WuGesture.exe
```

测试：

```powershell
dotnet test WuGesture.slnx
```

`dotnet test WuGesture.slnx` 会构建桌面应用和测试工程，并执行上述单元测试。

带覆盖率报告：

```powershell
dotnet test WuGesture.slnx --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory artifacts\test-results
```

持续集成：

- `.github\workflows\test.yml` 是共享的测试流程：通过 `.github\actions\setup-build` 安装 .NET / Node.js / pnpm（带 NuGet 与 pnpm 缓存）并还原前端依赖，然后检查 Prettier 格式、运行前端 TypeScript 类型检查（`pnpm typecheck`，含 `constants`/`utils` 的 JS 检查）、运行前端 Vitest 测试、用 `dotnet build -warnaserror` 构建（分析器警告即失败）、用 `dotnet format --verify-no-changes` 检查 C# 格式、运行带覆盖率的测试（`--settings coverlet.runsettings`），再用 `scripts\check-coverage.ps1` 校验覆盖率下限（42% 行 / 41% 分支）并上传报告。
- `.github\workflows\ci.yml` 在推送到 `main`、提交 PR 或手动触发时调用 `test.yml`，用于日常反馈。
- `.github\workflows\release.yml` 在 `v*` 标签上先调用 `test.yml`，测试失败时不会打包、不会创建 Release；失败后需要修复代码、删除标签并重新打标签。发行 job 有 45 分钟超时，环境准备同样复用 `setup-build`。
- `.github\dependabot.yml` 每周分组检查 NuGet、前端 npm 和 GitHub Actions 的依赖更新；依赖 PR 会走同一套测试流程。
- CI 与发布流程共用 `Directory.Build.props` 中的分析器配置；该文件只在 CI 中开启 `ContinuousIntegrationBuild`，本地构建保持原有速度。
- C# 格式统一由 `dotnet format` 维护；提交前可运行 `dotnet format WuGesture.slnx` 自动修复，`--verify-no-changes` 用于只检查不修改。

发布：

```powershell
.\scripts\publish-app.ps1
```

发布脚本会在执行 `dotnet publish` 前自动关闭正在运行的 `WuGesture`、清空输出目录，再重新生成发布产物，避免发布目录里残留旧的 `Wu Gesture.*` 文件。它将依赖框架的桌面应用直接发布为用户入口 `WuGesture.exe`，并将对应的 `WebView2Loader.dll` 放到输出根目录。发行包不包含 .NET；缺少 .NET 10 Desktop Runtime x64 时由 .NET Host 显示系统安装提示，应用启动后会检测 WebView2 Runtime 并提供官方下载引导。可通过 `-Version` 设置程序集版本，通过 `-RuntimeIdentifier` 和 `-SelfContained` 生成指定运行时的自包含产物。

自动发行：

- `scripts\common.ps1`：`scripts` 目录下各脚本共享的辅助函数——仓库根目录推导、清空/重建输出目录、发行版本号规范化（去 `v` 前缀、可选去预发布后缀）和原生命令退出码检查；`Updater\apply-update.ps1` 需要兼容 Windows PowerShell 5.1，不引用它。
- `scripts\generate-app-icon.ps1`：从 `Resources\wu.svg` 生成多尺寸 `wu.ico`。用 Windows 自带的 Microsoft Edge 无头模式渲染 1024px 母图（Chromium 无头窗口小于约 200px 时不会按窗口尺寸排版，所以先渲染大图再高质量缩小），16–64px 写成 32bpp DIB 帧、128/256px 写成 PNG 帧；只在修改品牌图标时手动运行，不参与 `dotnet build`。
- `scripts\publish-app.ps1`：发布应用目录的通用步骤，负责关闭运行实例、执行 `dotnet publish`、校验直接构建到输出目录的 Web 前端产物，并复制 `WebView2Loader.dll`；发布后会清除输出目录中意外残留的便携 `wugesture.settings.json`，避免用户配置进入更新包；它会将同一个应用目录同时传给 `dotnet publish -o` 和 MSBuild `OutputPath`，避免常规编译产物落到其他目录。
- `scripts\verify-package.ps1`：校验发行 ZIP 的完整性——必需文件（`WuGesture.exe`、`Web\index.html`、`WebView2Loader.dll`、WebView2 程序集等）齐全、`Web\index.html` 引用的哈希资源都存在、没有混入 `node_modules` 或 `*.test.*` / `*.spec.*`，也不允许包含 `WuGesture/wugesture.settings.json` 便携配置文件，并核对 `WuGesture.exe` 文件版本与标签版本一致。`package-release.ps1` 打包后会自动调用它，校验失败时不会继续发布。
- `scripts\check-coverage.ps1`：校验行/分支覆盖率不低于脚本内的下限（行 42%、分支 41%），只比较最新一批（10 分钟窗口）的 `coverage.cobertura.xml`，同批次每份报告都必须达标，供 CI 阻止覆盖率回退；可用 `-MinimumLineRate` / `-MinimumBranchRate` 临时覆盖。
- `coverlet.runsettings`：覆盖率采集配置，指定 cobertura 输出并通过 `ExcludeByFile` 显式排除 UI/原生壳层文件（WinForms 窗体、WebView2 宿主、覆盖层渲染、低级 hook、硬件/Shell 原生封装和生成代码），测试与 CI 命令统一通过 `--settings coverlet.runsettings` 使用它。
- `scripts\package-debug.ps1`：无需参数，调用 `publish-app.ps1` 生成 Debug `win-x64` 发布目录和 `WuGesture-debug-windows-x64.zip`。
- `scripts\package-release.ps1`：基于已创建的 `v*` Git 标签生成 framework-dependent `win-x64` 发布目录、版本化 ZIP 包和从相邻标签之间提交整理的 `RELEASE_NOTES.md`；ZIP 内的根目录固定为 `WuGesture`，而 ZIP 文件名保留版本号，ZIP 的 SHA256 以 `SHA256 (<ZIP 文件名>): <哈希>` 一行写入更新说明末尾，应用内更新直接读取发行说明校验，不再下载单独的校验文件。发行包不包含 .NET，缺少 .NET 10 Desktop Runtime 时由 .NET Host 显示系统安装提示。本地运行且打包、校验、更新说明全部成功后会自动调用 `sync-gitee.ps1` 同步 Gitee（GitHub Actions 中自动跳过，可用 `-SkipGiteeSync` 关闭）。
- `scripts\sync-gitee.ps1`：本地 Gitee 镜像脚本，先 `git fetch origin main` 并要求本地 `main` 与 `origin/main` 一致，然后把 `main` 和所有 `v*` 标签以普通 `push` 推送到 Gitee（默认远程 `gitee-origin`，可用 `-Remote` / `-Branch` / `-Upstream` / `-SkipTags` 调整）；分叉时直接报错，不会强制覆盖 Gitee 历史。
- `.github\workflows\release.yml`：GitHub 收到 `v*` 标签后先运行共享测试流程 `test.yml`，通过后才构建发行包、创建 GitHub Release 并只上传 ZIP；已存在发行版时会覆盖附件并同步刷新更新说明，保证说明里的 SHA256 与新 ZIP 一致。工作流顶层权限为 `contents: read`，只有 release job 拥有 `contents: write`。配置 `GITEE_REPOSITORY` 和 `GITEE_TOKEN` secrets 后，会镜像 `main` 和标签到 Gitee，并将相同的附件和更新说明发布至 Gitee；两个 Gitee secret 只注入到最后两个 Gitee 步骤的步骤级环境变量，checkout、依赖安装和打包步骤拿不到令牌，git push 通过临时 `GIT_CONFIG_*` 认证头访问远端，不把令牌写入 remote URL、命令行参数或 `.git/config`。
- `scripts\upload-gitee-release.ps1`：由 GitHub Actions 调用 Gitee API 创建发行版并上传 ZIP 附件；令牌只通过工作流 secret 传入，不存入仓库。

默认发布输出：

```text
artifacts\publish\WuGesture
```

默认打包输出根目录：

```text
artifacts\debug
artifacts\release
```

两个打包脚本都会先清空各自的输出根目录，再在其中生成应用目录 `WuGesture` 和对应 ZIP；发布脚本只清空 `artifacts\publish\WuGesture`。因此构建与发布产物仅使用 `artifacts\debug`、`artifacts\release` 和 `artifacts\publish` 三个根目录，不保留额外的中间输出目录。

默认发布可执行文件名：

```text
WuGesture.exe
```

`artifacts/` 已被 Git 忽略，用于统一存放 Debug 构建和发布产物。

## 何时更新此文件

在修改以下内容时，请更新此文件：

- 项目文件夹或解决方案布局
- 启动流程
- 手势引擎职责
- 配置文件路径或 schema
- WebView 消息契约（宿主侧收发；前端侧发送与处理见 Web 子项目文档）
- 构建/发布/测试命令
- 动作类型或规则作用域
- 测试结构
- Web 前端的页面、组件或交互细节（更新 `src\WuGesture.App\Web\PROJECT_STRUCTURE.md`，本文件只记录宿主集成）

如果只是某个现有文件里的小实现改动，请先检查这里；只有当文档中描述的行为真的变了，才需要更新。

## 2026-12-17 补充：#16 未匹配方向预览自适应与超长彩蛋

- **手势识别上限**：`GestureRuntimeDefaults.MaxGestureSteps` 由 12 提高到 64（安全上限，必须 >20），`GestureRecognizer` 可识别超过 20 个方向的手势，识别逻辑本身仍为线性扫描；不再在约 10–12 个方向处截断。
- **未匹配提示内容（纯内部，不暴露配置/菜单/契约）**：新增 `Overlay/UnmatchedGestureHint.cs`——阈值 `EasterEggDirectionThreshold = 20`，内部写死短语池 `你是故意找碴是不是？` / `你干嘛~哈哈~哎哟~`；`UnmatchedGestureHintContent` 带 `EasterEggPhraseIndex` / `IsNewEasterEggPhrase`。`GestureFeedbackCoordinator` 未匹配方向预览分支通过 `UnmatchedHintFeedback` + `UnmatchedGestureHintSession` 解析并进入 `MouseTrailForm.ShowUnmatchedGestureHint`：同一笔手势会话内首次 >20 时随机抽中一句后固定复用、不随方向变化重抽；新会话/`Reset` 后重新随机；≤20 显示方向箭头；仍通过 `GestureSession.TryBeginDirectionPreview` 按方向序列去重；未匹配松手/取消仍经 `IsDirectionSymbolsHint` 立即清除；命中规则提示逻辑不变。
- **彩蛋语音与音量（2026-12-17 最终修正）**：`Resources/Sounds/nsgyzcsbs.mp3`（「你是故意找碴是不是？」）与 `ngmhhy.mp3`（「你干嘛~哈哈~哎哟~」）以 `<EmbeddedResource Include="Resources\Sounds\*.mp3" />` 嵌入程序集；`UnmatchedHintAudioMap` 按短语索引 0/1 映射片段、资源名与缓存文件名；`UnmatchedHintFeedback` 仅在彩蛋短语首次出现时 `Play` 一次，同笔手势后续方向变化不重播，新会话（同一句或另一句）重新播放；松手（`OnProgressChanged` 非跟踪 / `EndPath`）、取消/清除（`OnPreviewCleared`）、切到匹配规则提示、录制完成、边缘点击/滚动提示覆盖、窗口/服务释放时 `Stop` 并重置短语会话。`DirectShowUnmatchedHintAudioPlayer` 使用 Windows 自带 DirectShow（`quartz.dll` FilterGraph COM）替代已不可用的 winmm MCI 播放，将嵌入 mp3 按需幂等释放到 `%LocalAppData%\WuGesture\sounds\`（经 `AppPaths.GetLocalAppDataDirectory`），`RenderFile` + `IBasicAudio::put_Volume(-602)` 把本进程音频会话设为相对系统音量的 50%（-6.02 dB，线性振幅 ×0.5，不修改系统音量）+ `IMediaControl::Run` 异步单次播放，`Stop`+释放 FilterGraph 立即停止；任何失败只记录 `AppLogger.Warning`，不崩溃、不影响手势/弹窗；不引入第三方 NuGet 包。`GestureFeedbackCoordinator` 构造函数支持注入 `IUnmatchedHintAudioPlayer`（默认 DirectShow 实现）。
- **彩蛋开关（2026-12-17 最终追加；同日再调整）**：新增配置字段 `uiSettings.gestureHint.easterEggEnabled`（C# `GestureHintUiSettings.EasterEggEnabled`，默认 `true`）与 `uiSettings.gestureHint.easterEggSoundEnabled`（C# `GestureHintUiSettings.EasterEggSoundEnabled`，`bool`，默认 `false`；`DefaultGestureConfig` 显式 `false`，`GestureConfigNormalizer` 保留用户 `true`/`false`、旧配置缺字段默认 `false`，`WebViewRulesPayloadFactory` 自动输出）；只有 `easterEggEnabled == true && easterEggSoundEnabled == true` 才播放彩蛋语音。`easterEggEnabled` 关闭时未匹配且方向数 >20 也按普通方向箭头显示、不播放语音、不消耗随机；`easterEggSoundEnabled` 关闭时仍按单会话固定逻辑显示彩蛋短语（照常随机、不改变短语选择）但不播放。前端「设置 > 外观&提示 > 手势提示」页的「启用彩蛋」开关去掉说明文字（只保留 label），并在附近新增无说明文字的「彩蛋音效」开关（`v-model="draft.gestureHint.easterEggSoundEnabled"` 并提交保存）；默认值/归一化/`uiContract.snapshot.json`/契约与测试同步；外观编辑器把两个字段都当行为开关保留（不纳入「重置」）。`MainForm.ApplyUiSettings` 调用 `GestureFeedbackCoordinator.ApplyUiSettings`，配置热更新关闭彩蛋或手势提示时立即停止音频并把当前未匹配预览从短语切回方向箭头（重新开启彩蛋时切回并重播），仅关闭音效时立即停音频并保留当前短语，重新开启音效不立刻重播当前手势、下一笔生效。
- **渲染行为**：`GestureHintRenderer` 以 `GestureHintContentKind`（`Rule` / `DirectionSymbols` / `EasterEggPhrase`）区分内容；`IsDirectionSymbolsHint` 同时覆盖方向箭头与彩蛋短语，`ShowDirectionSymbols`/`ShowEasterEggPhrase`/`ShowUnmatchedHint` 均不自动隐藏。未匹配模式始终按内容自适应宽高（不再读取已移除的固定宽度/高度百分比字段）并夹紧到工作区：宽度单行横向展开（`NoWrap`、`StringTrimming.None`、不按可用标题宽度截断），高度以造型预设为下限按文字高度自适应；工作区宽度不足时按 `bounds.Width / contentWidth` 等比缩小字号与内边距（下限 0.25×），保证最多 20 个方向箭头/长短语完整显示。四种造型（Classic / Expressive / Fluent / Minimal）沿用当前外观配置的颜色/背景/透明度/圆角与字体风格；Expressive 量宽内边距修正为对称 40u 避免省略；方向箭头用 `Segoe UI Symbol`，彩蛋中文短语使用系统中文 UI 字体候选（`Microsoft YaHei UI` → `Microsoft YaHei` → `SimSun` → `Segoe UI`）。普通规则提示、`showGesturePath` 与定位预览路径保持原逻辑。
- **测试**：新增 `Overlay/UnmatchedGestureHintTests`、`Overlay/UnmatchedHintFeedbackTests`、`Overlay/DirectShowUnmatchedHintAudioPlayerTests`；扩展 `GestureRecognizerTests`（>20 方向识别、安全上限 >20）、`GestureTrackingControllerTests`（20 方向箭头 / 21 方向彩蛋 / 匹配长规则仍走规则预览）、`GestureHintRendererTests`（四种造型长箭头串自适应横向展开不截断、大字号高度自适应、工作区夹紧、彩蛋中文短语渲染且不使用 `Segoe UI Symbol`、`Clear()` 立即清除）、`GestureConfigNormalizerTests`/`GestureConfigStoreTests`/`WebViewRulesPayloadFactoryTests`（`easterEggEnabled` 默认开启、保留用户关闭、载荷输出）；前端扩展 `OverlaySettingsPages.test.ts`（设置页「启用彩蛋」开关）、`gestureEditorNormalizers.test.js`（默认开启/保留关闭）、`overlayAppearanceEditor.test.js`（外观重置不重置该开关）。验证：后端 819 项全部通过、Debug 构建 0 警告 0 错误、`dotnet format --verify-no-changes` 通过；前端 `pnpm format:check`/`pnpm typecheck` 通过、`pnpm test` 44 文件 751 通过（8 跳过）。
- **计划**：`docs/design/待办项.md`（原 `ui-followup-plan.md`）第 16 节记录最终修正与语音播停规则；新增第 17 节「边缘操作插件化/拓展化」想法（用户仍在思考，未排期、不实施，仅计划，不改代码）；第 18–20 节记录 2026-12-17 新提出的三项待办；其中 #18、#19、#20 均已于 2026-12-17 实施完成（分别见文末同名补充）；已排期计划内待办清零。

## 2026-12-17 补充：#18 短轨迹预览命中即执行与松键预览回退

- **根因**：短轨迹双门槛不一致——预览按 `GestureRecognizer.EffectiveMove`（默认 24px）即可识别方向并命中规则、变色/显示规则名；松键 `FinishTracking`（非滚轮、非录制）原先先判断 `Points.Count < 2 || PathLength < minimumGestureDistance`（默认 45px），短轨迹被当作“位移太小”进入边缘点击/回放右键（中键）分支而不执行规则；次因是松键无条件追加释放点后重新识别，末段多出/改变方向会让最终 `Match` 为空。
- **会话预览快照**：`GestureSession` 新增 `PreviewRulePattern`（最后已匹配规则预览的方向序列快照，默认空）与 `IsRulePreviewActive(sessionId)`（会话匹配、`PreviewActionName` 非空且 `PreviewRulePattern` 非空）。`TryBeginPreview(sessionId, actionName, pattern = null)` 每次保存 pattern 的快照，同名规则重复预览虽仍返回 false 避免重复渲染但会更新为最新 pattern；`TryBeginDirectionPreview`/`ClearPreview`/`Start`/`Cancel` 同时清空 `PreviewRulePattern`。
- **松键回退与执行条件**：`GestureTrackingController.RaisePreviewMatch` 与 `ShowWheelPreview` 命中规则时把当前 pattern 传给 `TryBeginPreview`。`FinishTracking` 先对追加释放点后的完整轨迹识别并 `matcher.Match`；若最终不匹配且当前可见的是本会话规则预览，则用 `PreviewRulePattern` 按松键时的 button/modifiers/scope context 重新 `matcher.Match`，命中即采用该规则与预览 pattern（`Recognized`、日志/诊断与 `ActionDispatcher.Dispatch` 使用采用的 pattern，路径仍为完整轨迹）。只要最终或回退得到规则就直接执行，不受 `PathLength < minimumGestureDistance` / `Points.Count < 2` 拦截；只有没有任何匹配规则（也无有效规则预览）时才保留原小位移分支（边缘点击/回放右键或中键），长轨迹无匹配仍发布最终进度。未匹配方向预览、已清除/取消的预览不会回退；滚轮手势、录制、预览切换与边缘点击行为不变；无配置/前端改动。
- **测试与验证**：扩展 `GestureSessionTests`（快照保存/忽略外部列表后续修改/同名规则更新、方向预览/`ClearPreview`/`Start`/`Cancel` 清理、`IsRulePreviewActive`）与 `GestureTrackingControllerTests`（30px 短轨迹命中规则预览并松键执行；30px 短轨迹无匹配仍不执行且保留点击回放/空 pattern 最终进度；预览命中后释放点多出方向仍执行预览规则且 `Recognized` 用预览 pattern、路径含释放点；同名规则更新回退 pattern；命中后继续画到未匹配方向预览不执行旧规则；取消后不执行；松键修饰不再匹配时不回退）。`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误；`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build` 828 项全部通过；`dotnet format WuGesture.slnx --verify-no-changes` 通过；前端无改动未跑 pnpm。
- **计划**：`docs/design/待办项.md` 顶部说明、总览 #18 行与第 18 节更新为已完成，记录最终根因、实现、测试与验证结果（原“松键释放点漂移”猜测保留为兜底分支说明）。

## 2026-12-17 补充：#19 外观编辑器手势提示预览/内边距/圆角跟随与实时保存

- **配置 schema 变化（后端权威）**：`GestureHintUiSettings` 删除 `WidthPercent` / `AutoWidth`，新增 `HorizontalPadding`（DIP，0–64，默认 20）、`CornerRadiusFollowPreset`（`bool?`，默认配置为 `true`，归一化后固定非 null 布尔）、`CornerRadius` 默认 `DefaultCornerRadius = 16f`（0–80）；`HeightPercent` 默认 5、范围最终收紧为 2–25。`LevelOsdCardUiSettings` 删除 `Height` / `AutoSize`，新增 `AutoWidth`（`bool?`，默认配置 `true`）、`HeightPercent`（占造型预设高度百分比，50–200，默认 100）、`CornerRadiusFollowPreset`（`bool?`）、`CornerRadius` 默认 `DefaultCornerRadius = 20`（0–210），并保留 `LegacyAutoSize`（JSON 名 `autoSize`，空值不写回，仅供旧配置迁移读取）。`DefaultGestureConfig` 写入 `horizontalPadding: 20`、`heightPercent: 5`、`cornerRadiusFollowPreset: true`、`cornerRadius: 16`（手势提示）与 `autoWidth: true`、`heightPercent: 100`、`cornerRadiusFollowPreset: true`、`cornerRadius: 20`（音量/亮度卡片）。
- **归一化**：`GestureConfigNormalizer` 夹紧 `HorizontalPadding` 0–64、`HeightPercent` 2–25；手势提示仍先把旧 `bottomOffsetPercent` + 旧默认圆角 28 归 0；缺 `CornerRadiusFollowPreset` 时，`cornerRadius <= 0` 或等于默认值（提示 16 / OSD 20）视为跟随预设（`<=0` 回填默认值），其余正值视为自定义；显式跟随预设但数值 `<=0` 回填默认值（16 / 20）；显式关闭时允许 0 并夹紧到 0–80 / 0–210。OSD 卡片 `AutoWidth = AutoWidth ?? LegacyAutoSize ?? true`（`GestureConfigStore.MigrateLegacyLevelOsdAutoSize` 在默认值合并前把只有 `autoSize`、没有 `autoWidth` 的旧字段映射为 `autoWidth`，避免被默认合并丢弃）、`HeightPercent` 夹 50–200、`LegacyAutoSize = null`（不再写回），旧 `height` 不再读取。`GestureHintRenderer.NormalizeSettings` 与 `LevelOsdRenderer.NormalizeCard` 使用相同推断（后者同算 `AutoWidth ?? LegacyAutoSize ?? true` 与 `HeightPercent` 50–200）。
- **渲染**：`GestureHintRenderer` 宽度恒为内容自适应（规则提示最大宽度为工作区宽减 24 DIP，未匹配预览单行展开并夹紧工作区）；规则提示高度由 `heightPercent`（2–25）按工作区高度百分比换算、最小高度下限 `min(max(1, round(24 × dpiScale)), area.Height)`（24 DIP×DPI）替代造型预设高度下限；圆角按 `CornerRadiusFollowPreset == false` 使用自定义值（夹到短边一半、允许 0 直角），否则使用造型预设（minimal 胶囊取短边一半）；四种造型量宽/绘制左右内边距统一取 `HorizontalPadding × dpiScale`。`LevelOsdRenderer.GetEffectiveSize`：`AutoWidth == false` 时宽度取夹紧 120–480 的 `Width`，否则取 `Math.Round(preset.Width × dpiScale)`（classic 260 / expressive 240 / fluent 300 / minimal 300）；高度 `max(1, round(preset.Height × dpiScale × HeightPercent / 100))`（预设高 classic 120 / expressive 220 / fluent 56 / minimal 64，`HeightPercent` 夹 50–200）。`LevelOsdRenderer.ResolveCornerRadius` 同样按 `CornerRadiusFollowPreset` 判定预设或自定义圆角。
- **契约快照**：`uiContract.snapshot.json` 移除 `hintWidthPercent`，新增 `hintHorizontalPadding`（0–64）、`hintHeightPercent` 改 2–25；limits 删除 `levelOsdHeight`、新增 `levelOsdHeightPercent`（50–200）；`uiDefaults.gestureHint` 移除 `widthPercent`/`autoWidth`，改为 `horizontalPadding: 20`、`cornerRadiusFollowPreset: true`、`cornerRadius: 16`；`levelOsd.volume/brightness` 默认值新增 `autoWidth: true`、`heightPercent: 100` 并删除 `height`/`autoSize`，保留 `cornerRadiusFollowPreset: true`、`cornerRadius: 20`。
- **测试与验证**：新增 `Overlay/OverlayCornerRadiusTests.cs`、`Overlay/LevelOsdSizingTests.cs`；扩展 `GestureHintRendererTests`、`GestureConfigNormalizerTests`、`GestureConfigStoreTests`、`UiContractConsistencyTests`、`WebViewRulesPayloadFactoryTests`、`OverlayFluentTests`、`LevelOsdClassicRowGapTests`。`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误，测试 902 项全部通过（含新增 `LevelOsdSizingTests`），`dotnet format WuGesture.slnx --verify-no-changes` 通过。前端改动见 `src\WuGesture.App\Web\PROJECT_STRUCTURE.md` 同名补充（`pnpm format:check` / `pnpm typecheck` 通过，`pnpm test` 45 文件 779 通过、8 跳过）。
- **文档**：`docs/design/待办项.md` 顶部 Summary/第 7 行说明/总览 #19 行/第 19 节更新为已完成（保留原需求与根因，补充最终确认细节、实现、影响范围与验证数字）；Web 子项目 `PROJECT_STRUCTURE.md` 同步前端配置默认值、OSD 尺寸模型与预览公式、编辑器实时保存/自适应按钮与滑杆默认值标记。

## 2026-12-17 补充：#20 排除项拆分为「禁用手势」「禁用边缘操作」两个独立开关

- **配置模型与兼容**：`Configuration/GestureUiSettings.cs` 的 `ExcludedApplicationConfig` 新增 `DisableGestures`（`bool`，默认 `true`），保留 `DisableEdgeActions`（默认 `false`）。旧配置缺少 `disableGestures` 时反序列化保持属性初始值 `true`（原有排除项仍禁用手势），`GestureConfigStore` 对数组整体替换不覆盖元素默认值；显式 `false` 保留。`GestureConfigNormalizer.NormalizeExcludedApplication` 与 `ApplicationExclusionMatcher.NormalizeApplications` 透传两个开关。
- **匹配与归属**：`ApplicationExclusionMatcher` 新增 `hasGestureRules` / `hasEdgeActionRules`，`IsGestureExcluded` 仅匹配 `DisableGestures == true`，`IsEdgeActionExcluded` 仅匹配 `DisableEdgeActions == true`，并提供按 `(appName, appPath)` 匹配的 `internal` 重载；无对应规则时提前返回 false，保持手势门控与边缘 16ms 轮询性能路径。`GestureCapturePolicy`、`GestureSessionPolicy`、`GestureTrackingController`（含配置热更新取消跟踪与录制态保护）只受手势开关控制；`EdgeClickController`、`EdgeActionService`（轮询、`UpdateExcludedApplications`、滚轮门控快照）及边缘点击/滚动提示只受边缘开关控制。都关的条目保留但不产生拦截；`GestureService.UpdateExcludedApplications` 继续向三处分发同一快照。
- **payload 与前端**：`Application/WebViewRulesPayloadFactory.cs` 输出 `disableGestures` 与 `disableEdgeActions`（camelCase）；`utils/normalizers/applications.js` 归一化 `disableGestures ?? true`、`disableEdgeActions ?? false`；`utils/gestureEditorPayloads.js` 写回两个字段；`useUiSettingsDraft.js` 的排除项签名纳入 `disableGestures`；`useEditorExclusions.addExcludedApplication` 新条目经归一化默认 `disableGestures:true`、`disableEdgeActions:false`，重复添加已有条目保留原开关；`constants/uiContract.snapshot.json` 的排除项仍为 `[]` 无需变更。`pages/exclusions/index.vue` 每行改为两个 `ToggleCheckbox`「禁用手势」「禁用边缘操作」（`data-exclusion-toggle="gestures"` / `edge-actions`），通过 `pages/exclusions/exclusionToggles.js` 各自调用 `updateExcludedApplication` 保存，页面描述改为「按需禁用这些程序的手势或边缘操作」，开关组 `.exclusion-item__toggles` 支持换行并在 ≤720px 换到名称列下方。
- **测试与验证**：扩展 `ApplicationExclusionMatcherTests`、`GestureConfigNormalizerTests`、`GestureConfigStoreTests`、`WebViewRulesPayloadFactoryTests`、`gestureEditorNormalizers.test.js`、`gestureEditorPayloads.test.js`；新增 `useEditorExclusions.test.js`、`pages/exclusions/ExclusionsPage.test.ts` 与 `exclusionToggles.js`。`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误；`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build` 913 项全部通过；`dotnet format WuGesture.slnx --verify-no-changes` 通过；前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 47 文件 787 通过（8 跳过）。
- **文档**：`docs/design/待办项.md` 顶部 Summary、总览 #20 行与第 20 节改为已完成并记录最终实现/兼容/归属/测试与验证数字；根与 Web `PROJECT_STRUCTURE.md` 同步模型、匹配器、页面、测试与状态。

## 2026-12-17 补充：彩蛋设置调整（默认开启 + 声音独立开关默认关闭）

- **配置模型**：`GestureHintUiSettings.EasterEggEnabled` 保持默认 `true`、行为不变；新增 `GestureHintUiSettings.EasterEggSoundEnabled`（`bool`，默认 `false`）。`DefaultGestureConfig` 显式写 `EasterEggEnabled = true` / `EasterEggSoundEnabled = false`；`GestureConfigNormalizer` 保留用户 `true`/`false`，旧配置缺失该字段保持 `false`；`WebViewRulesPayloadFactory` 自动序列化 `EasterEggSoundEnabled`（payload 断言覆盖）。
- **播放条件**：仅 `easterEggEnabled == true && easterEggSoundEnabled == true` 才播放彩蛋语音。`easterEggEnabled == false` 时 >20 方向仍显示方向箭头、不显示彩蛋短语、不播放；`easterEggSoundEnabled == false` 时仍按单会话固定逻辑显示彩蛋短语（照常随机抽取、不改变短语选择）但不播放。
- **反馈编排**：`UnmatchedHintFeedback.ResolveUnmatched(sessionId, pattern, easterEggEnabled = true, soundEnabled = true)` 新增音效开关参数（默认 `true` 仅用于兼容无配置上下文的直接调用/旧测试“默认播放”语义）；`soundEnabled == false` 时返回彩蛋短语、`StopAudio()`、不调用 `Play`、`IsAudioActive == false`，`Reset`/`Dispose` 不变。`GestureFeedbackCoordinator` 未匹配分支与 `ApplyUiSettings` 传入 `settings?.GestureHint.EasterEggSoundEnabled ?? false`；热更新关闭音效立即停音频、保留当前彩蛋短语，重新开启音效不立刻重播当前手势（下一笔生效）；关闭彩蛋仍立即停音频并把当前未匹配预览切回方向箭头（重新开启彩蛋切回并重播）。
- **契约与前端**：`uiContract.snapshot.json` 的 `uiDefaults.gestureHint` 新增 `easterEggSoundEnabled: false`（`easterEggEnabled` 仍 `true`）；`DEFAULT_UI_SETTINGS.gestureHint` / `normalizers/gestureHint.js` 默认 `false`、保留 `true` 并兼容 PascalCase；`GestureHintSettings.vue` 去掉「启用彩蛋」说明文字（只保留 label），并新增无说明文字的 `ToggleCheckbox`「彩蛋音效」（`v-model="draft.gestureHint.easterEggSoundEnabled"`、`@change` 提交保存）；外观编辑器草稿/保存保留该字段、`resetOverlayEditorTarget` 不重置（与 `easterEggEnabled` 一样属行为开关）。
- **测试与验证**：扩展 `GestureConfigNormalizerTests`、`GestureConfigStoreTests`、`WebViewRulesPayloadFactoryTests`、`UiContractConsistencyTests`、`UnmatchedHintFeedbackTests`（音效关闭仍显示固定短语且不播放、中途关闭停音频、下一会话播放、同会话重开不重播、彩蛋关闭优先）；前端更新 `OverlaySettingsPages.test.ts`（无说明文字、存在「启用彩蛋」「彩蛋音效」）、`gestureEditorNormalizers.test.js`、`overlayAppearanceEditor.test.js`。`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误；`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build` 920 项全部通过；`dotnet format WuGesture.slnx --verify-no-changes` 通过；前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 47 文件 788 通过（8 跳过）。
- **文档**：`docs/design/待办项.md` 顶部 Summary/总览 #16/#16 节补充 2026-12-17 调整；根与 Web `PROJECT_STRUCTURE.md` 同步字段、播放条件、协调器/反馈编排、设置页开关与测试；未提交。

## 2026-12-17 补充：#21 隐藏标题栏 + 标题栏与侧边栏同色去边框 + 最大化状态同步

- **需求与最终方案**：用户要求支持隐藏自绘标题栏让页面铺满、标题栏与侧边栏同色去边框、圆角/留白位置后经用户纠正为最终语义：左侧边栏贴边直角不内缩，仅右侧主内容容器四角 8px 圆角 + 应用最右侧 3px 留白，标题栏显示/隐藏均生效，最大化时取消；先评估 A 方案（隐藏时保留可拖动区/窗口按钮），后按用户要求简化为纯隐藏——整条自绘标题栏消失，不新增拖动区或窗口按钮，窗口保留普通样式与原生缩放边框，可用 Alt+F4、Win+↑/↓/←/→、Alt+Space 系统菜单和托盘操作窗口（无鼠标拖动/双击最大化/鼠标窗口按钮/Snap Layouts 悬停面板）。
- **配置模型与契约**：`Configuration/GestureUiSettings.cs` 的 `AppearanceUiSettings` 新增 `HideTitleBar`（`bool`，默认 `false`）；`DefaultGestureConfig` 显式 `HideTitleBar = false`；`GestureConfigNormalizer` 保留普通 bool 语义（默认 false、旧配置缺字段 false、保留用户 true，仅补注释）；`WebViewRulesPayloadFactory` 输出 `uiSettings.appearance.hideTitleBar`。`WebViewMessageTypes` 新增 `WindowState = "window-state"`；`WebViewOutboundPayloadFactory.Status(status, isPortable, dataDirectory, windowMaximized = false)` 在 `status` 载荷增加 `windowMaximized`，新增 `WindowState(bool maximized)` 输出 `{ type: "window-state", maximized }`；`uiContract.snapshot.json` 的 `uiDefaults.appearance` 新增 `hideTitleBar: false`、`webViewMessageTypes` 新增 `"window-state"`，由 `UiContractConsistencyTests` 守护。
- **标题栏与外观**：`titlebar` 配色由前端 `theme/scheme.ts` 的 `deriveTitleBarColors` 改为取色板 `surface-container-low`（`on-surface` 文字），与侧边栏默认表面 `--wg-sidebar-surface` 同色；`TitleBarController.Paint` 删除底部分隔线，`ApplyDwmBorderColor` 将 `DWMWA_BORDER_COLOR` 设为 `DWMWA_COLOR_NONE (0xFFFFFFFE)` 去除 Win11 1px 窗口边框（Windows 10 忽略）。`TitleBarController` 新增 `isHidden` / `IsHidden` / `EffectiveHeight`（隐藏时 0）与 `ApplyHidden(bool)`（清空悬停/按下并 `ReleaseCapture`、`ApplyMetrics()` 用 `EffectiveHeight` 设置 `owner.Padding.Top`、`owner.PerformLayout()`）；隐藏时 `Invalidate`/`Paint` 直接返回、`TryHandleMessage` 返回 false 不拦截消息；`MainForm.Chrome.cs` 新增 `ApplyTitleBarHidden(bool)`。`WindowAppearance.Apply` 调用 `owner.ApplyTitleBarHidden(appearance.HideTitleBar)`，外观签名加入 `hidden`/`visible` 保证切换立即生效。
- **窗口最大化同步**：`MainForm` 新增 `lastPostedWindowMaximized` 与 `PostWindowStateIfChanged()`，在 `Resize` 且非最小化时调用，仅最大化状态变化才出站 `window-state`；`PostStatus` 同步更新该字段并在 `status` 中携带 `windowMaximized`。前端 `editorState` 新增 `isWindowMaximized: false`，`useEditorConfigBridge` 处理 `status.windowMaximized` 与 `window-state.maximized`（缺失字段回落 false）；`utils/windowChrome.js` 的 `resolveAppShellClasses` 解析 `app-shell--frameless`（仅 `hideTitleBar`）与 `app-shell--content-rounded`（仅非最大化），`App.vue` 绑定类并实现 `.app-shell` 外层统一 `--wg-sidebar-surface` 底、`.app-shell--content-rounded { padding-right: 3px; }`（仅应用最右侧留白）+ `.app-shell--content-rounded > .app-shell__body > .app-shell__content { border-radius: 8px; }`（仅右侧主内容容器四角圆角，左侧栏保持贴边直角，`.app-shell__content` 继续作为纵向滚动容器裁切且不用 `clip-path`），最大化时取消留白与圆角贴满屏幕；`pages/settings/theme/index.vue` 新增「窗口」卡片与「隐藏标题栏」开关（`@change="saveAppearance"`，`scheduleAppearance` 增加 SSR 无 `window` 保护）。
- **测试与验证**：后端扩展 `GestureConfigNormalizerTests`、`GestureConfigStoreTests`、`WebViewRulesPayloadFactoryTests`、`WebViewOutboundPayloadFactoryTests`、`UiContractConsistencyTests`；前端更新 `theme/scheme.test.ts`、`gestureEditorNormalizers.test.js`、`useEditorConfigBridge.test.js`，新增 `utils/windowChrome.test.js`、`pages/settings/theme/themeSettingsPage.test.ts`。`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误；`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build` 925 项全部通过；`dotnet format WuGesture.slnx --verify-no-changes` 通过；前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 49 个文件 803 通过（8 跳过；2026-12-17 圆角/留白位置修正后复验，未改 C#、未重跑 dotnet）。`TitleBarController` / `MainForm` / `WindowAppearance` 属 WinForms 壳层，沿用测试工程不创建窗口的约定未加直接单测。
- **文档**：`docs/design/待办项.md` 顶部 Summary/第 7 行、总览 #21 行与第 21 节补全为已完成；根与 Web `PROJECT_STRUCTURE.md` 同步配置/契约/实现/样式/页面/测试与验证数字；未提交。
