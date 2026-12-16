# 代码质量整改计划

> 本文件是 2026-12-14 全项目代码审查后的**持续跟踪计划**，记录问题清单、分批顺序和当前进度。
> 历史修复记录（2026-11-17 的 29 项审查）仍保存在 `docs/review-findings.md`，本文件不重复那批内容。
> 行号是审查时的快照，后续代码变动后以实际搜索为准。

- 审查范围：`src\WuGesture.App`（宿主 / 手势引擎 / 配置 / 覆盖层 / 更新器）、`src\WuGesture.App\Web`、`tests`、`scripts`、`.github`
- 审查基线（历史快照）：Debug 构建 0 警告；后端 482 个测试通过；前端 `typecheck` / Prettier 通过，Vitest 580 通过 / 8 跳过
- 当前进度：**全部计划项已完成，当前无活跃整改任务**。第 1 批（提交 `a122e3f`）；第 2 批（提交 `ca0b2d8`、`0c276f6`）；第 3 批（提交 `97549a4`，第 10 项 `GestureService` 拆分为门面 + `GestureTrackingController` / `GestureCapturePolicy` / `GestureSessionPolicy` / `GestureSessionFeedback`，第 11–13 项完成）；第 4 批（第 14 项提交 `09648f2`，第 15 项提交 `b3e1f00`）；原未进入批次的 10 项已完成（提交 `94a5d22`、`6f515da`）。唯一保留项是第 12 项的可选评估：`WebViewLifetime` 整体抽取已评估为**暂缓实施**（见第 12 项）

状态取值：

- `待办`：已确认，尚未处理
- `进行中`：正在处理
- `已完成`：代码已更新并通过下面的验证命令
- `需决策`：涉及产品行为或明显取舍，需要先确认
- `已排除`：复核后不成立或决定不做

## 批次总览

| 批次 | 内容 | 状态 |
|---|---|---|
| 第 1 批 | 低风险正确性 + 机械去重 | 已完成 |
| 第 2 批 | 重复业务逻辑收敛 | 已完成 |
| 第 3 批 | 结构性拆分（每项单独提交） | 已完成（第 12 项的可选 `WebViewLifetime` 评估已记录为暂缓实施） |
| 第 4 批 | 测试与契约护栏 | 已完成 |

## 第 1 批（已完成）

完成日期：2026-12-14。范围是低风险、可以机械验证的重复实现和异常路径。

- [x] **`QuoteArgument` 统一**
  - `Updater/UpdateService.cs` 的朴素转义与 `Application/UpdateCoordinator.cs` 的 `CommandLineToArgvW` 规则实现合并为 `Application/CommandLineQuoting.cs`。
  - 更新重启参数（`BuildLaunchArguments`）和更新脚本命令行共用 `Quote` / `Join`，保留空格、引号、尾随反斜杠和空参数语义。
  - 测试改为直接覆盖 `CommandLineQuoting`。
- [x] **`ConfigurationCoordinator` 去 `async void` + 统一异常模板**
  - 保存、重载、恢复默认、导出、导入统一走 `RunConfigOperation`，统一日志键和“操作失败：原因”的用户文案。
  - 3 个 WebDAV 入口改为普通 `void` + `RunWebDavOperation(Func<Task>)`，内部完整捕获异常，避免 `async void` 在等待后把异常抛到同步上下文。
  - 不改变 `WebMessageRouter` 的 `Action<string>` 契约。
- [x] **Win32 / 数据目录 / 错误码收口**
  - 新增 `Application/AppPaths.cs`：日志、WebView2 profile、诊断、启动交接、窗口状态、手势配置、更新缓存统一取路径。
  - 新增 `Application/NativeErrors.cs`：`ERROR_CANCELLED = 1223`。
  - 新增 `Application/NativeMethods.cs`：集中 `GetForegroundWindow`、`GetWindowThreadProcessId`（统一 `out uint`）、`GetCursorPos` + `POINT`、`GetAncestor`、`GetClassName`、`IsWindow`、`IsWindowVisible`、`IsIconic`、`IsZoomed`、`ShowWindow`、`SetWindowPos`。
  - 保留 `DesktopSurfaceWalker` / `DesktopWindowClassifier` 的委托注入；只保留 hook、GDI、分层窗口等单模块使用的局部声明。
- [x] **`GestureConfigStore.IsCompatibleValue` 性能修正**
  - 改用 `JsonNode.GetValueKind()`，删掉每个叶子节点两次 `ToJsonString()` + `JsonDocument.Parse`。
- [x] **前端三处去重**
  - `normalizeProgramArguments` 只在 `utils/gestureEditorNormalizers.js` 导出，视图模型和规则编辑器改为 import。
  - `commitGestureEditor` 先构造一份归一化 `values`，新建和编辑共用，删除 16+ 字段的双写。
  - 新增 `utils/gestureEditorRuleIdentity.js`，宿主配置合并复用 id 和编辑器判重共用同一身份键。
- [x] **Debug 版本号跟随远端**
  - Debug 构建初始版本 `0.0.0`；`UpdateService.CheckAsync` 取到远端最新版后把它设为当前版本并返回“无更新”，取不到则保持 `0.0.0`。
  - “关于”页和侧栏版本号同步显示远端版本（首次检查前为 `v0.0.0`），本地调试不再弹自我更新。
  - Release 仍使用程序集版本。

验证命令：

```powershell
dotnet build WuGesture.slnx -c Debug -warnaserror
dotnet test WuGesture.slnx --no-build
dotnet format WuGesture.slnx --verify-no-changes

# src\WuGesture.App\Web
cmd /c "pnpm format:check"
cmd /c "pnpm typecheck"
cmd /c "pnpm test"
```

结果：构建 0 警告 / 0 错误；后端 482 通过；前端 580 通过 / 8 跳过；格式与类型检查通过。

## 第 2 批（已完成）

目标：收敛重复的业务逻辑，保持行为不变。建议一个 PR 完成，必要时按项拆分提交。

- [x] **6. 抽出动作派发与边缘动作执行**（已完成）
  - `GestureService` 新增 `DispatchResolvedAction`：滚轮规则和松键规则共用“解析目标窗口 → 拒绝 Shell/桌面窗口 → 后台队列或前台激活 → 执行”，返回值携带目标检查/前台激活时间戳和结果枚举，松键路径继续按原字符串上报诊断；`WindowControlTargetPolicy`、`RunsInBackground`、`SetForegroundWindowForAction` 的语义未改。
  - 新增 `EdgeActionExecutor`，`GestureService` 与 `EdgeActionService` 的边缘点击共用“配置 → 运行时规则 → 执行”，日志键和失败事件仍由各自服务负责。
- [x] **7. 抽共享小工具**（已完成）
  - 新增 `OverlayFadeController`（显示/淡出三段计时）、`OverlayGeometry.RoundedRect`、`OverlayColor`（透明度/颜色换算），并接入 `GestureHintRenderer`、`LevelOsdRenderer`、`MouseTrailRenderer`。
  - 新增 `ThrottledLogGate`，替换 `MouseHook`、`GestureCaptureGate`、`EdgeActionService` 手写的限频 CAS 模板。
  - 新增 `UiThreadDispatcher`，替换 `GestureService` / `EdgeActionService` 的 `Post()` 模板；`LevelOsdOverlay` 因“没有上下文就不投递”的语义不同而保留原实现。
  - 新增 `WindowProcessCache.GetProcessName`，`GestureService` 和 `WindowControlTargetPolicy` 不再各写一份进程名回退。
  - 新增 `EdgeClickHintPublisher`，`GestureService` 的边缘点击提示三方法收敛为状态机。
- [x] **8. 测试基础设施**（已完成）
  - [x] 新增 `TemporaryDirectory` 夹具，`GestureConfigStoreTests`、`ConfigWriteSchedulerTests`、`AppLoggerTests` 三份实现合一。
  - [x] `UpdateCoordinatorPromptTests` 不再用反射写私有字段，改走 `UpdateCoordinator.StageAvailableRelease`（检查结果与测试共用）。
  - [x] 新增 `TestData` 夹具（`Config` / `ConfigWithUi` / `ConfigWithEdgeActions` / `Loaded` / `Hotkey` / `Volume` / `Window` / `Program` / `Rule` / `Edge`），`GestureActionLibraryTests`、`GestureConfigMapperTests`、`GestureConfigNormalizerTests`、`WebViewRulesPayloadFactoryTests`、`ProgramActionMappingTests`、`EdgeActionConfigNormalizerTests`、`EdgeActionNameFormatterTests` 不再各写一份全局作用域 + 内联动作初始化器；需要构造 null 列表、空白值、未知类型等非法原始值的用例仍直接使用对象初始化器，避免被夹具默认值掩盖。
  - [x] `WebViewRulesPayloadFactoryTests` 只保留载荷工厂用例；三个 `Normalize_*` 用例合并进 `GestureConfigNormalizerTests`（轨迹颜色并入参数化用例、缺失外观段并入 `FillsMissingSections`、非法主题单独参数化）。
- [x] **9. 脚本与 CI**（已完成）
  - 新增 `scripts\common.ps1`（仓库根目录、清空目录、版本规范化、原生命令退出码检查），`generate-app-icon`、`package-debug`、`package-release`、`publish-app`、`sync-gitee`、`verify-package`、`check-coverage` 改为复用；`Updater\apply-update.ps1` 保持 PowerShell 5.1 兼容，不引用它。
  - 新增 `.github\actions\setup-build\action.yml`，`test.yml` / `release.yml` 共用 .NET / Node.js / pnpm 版本、NuGet 与 pnpm 缓存和前端依赖安装；release job 增加 45 分钟超时。
  - 新增 `global.json` 固定 .NET SDK（10.0.403，`latestFeature` 前滚）。

验证命令与第 1 批相同（另加脚本语法检查）：

```powershell
dotnet build WuGesture.slnx -c Debug -warnaserror
dotnet test WuGesture.slnx --no-build
dotnet format WuGesture.slnx --verify-no-changes

# 脚本语法与共享函数
pwsh -NoProfile -Command "[System.Management.Automation.Language.Parser]::ParseFile('scripts\common.ps1', [ref]$null, [ref]$errors)"

# src\WuGesture.App\Web
cmd /c "pnpm format:check"
cmd /c "pnpm typecheck"
cmd /c "pnpm test"
```

结果：构建 0 警告 / 0 错误；后端 482 通过；`dotnet format` 通过；脚本可解析且 `check-coverage.ps1` 能定位仓库根目录并正常校验；前端检查与既有一致（本次未改前端）。


## 第 3 批（已完成）

目标：拆分职责过载的巨型文件。每项单独提交，避免一次改动面过大。

- [x] **10. `GestureService` 拆分**（已完成）
  - [x] 抽出 `ActionDispatcher`：派发、后台队列、前台激活、快捷键目标确认和诊断，`GestureService` 只保留识别事件与诊断编排。
  - [x] 抽出 `EdgeClickController`：边缘点击状态机、门控、提示与执行，`GestureService` 只转发钩子事件、配置变更和会话状态。
  - [x] 抽出 `WheelGestureController`：滚轮累计、整格切分、方向切换余量复位、方向路径冻结与松键待执行规则，`GestureService` 只做门控、匹配、预览和执行。
  - [x] 抽出 `GestureTrackingController`：跟踪中会话的状态机与事件编排——开始跟踪与起始诊断、移动采样、修饰键、滚轮处理、预览/进度发布、取消、松键后的录制回传/边缘点击回退/规则匹配与动作派发；所有可变状态仍只在解析线程读写。`GestureSessionFeedback` 单独承担预览/进度事件的 UI 投递、释放校验和跟踪进度合并节流；`EdgeClickHintEventArgs` 移到独立文件。
  - [x] 抽取窗口解析与采集策略：`GestureCapturePolicy` 持有钩子/采集门线程侧的 volatile 配置快照、`GestureCaptureGate` 生命周期和排除/桌面/全屏门控；`GestureSessionPolicy` 持有解析线程侧的 `GestureExecutionContext`、起始窗口解析和排除/禁用判定，两套快照保持拆分前“钩子即时、解析队列顺序”的双份语义。
  - [x] 最终 `GestureService` 只保留门面、hook 接线、配置变更转发与事件转发（约 405 行，拆分前约 1900 行）；会话跟踪的可变状态已全部移出。
- [x] **11. 覆盖层拆分**
  - [x] `OsdIconLibrary` 拆为 `OsdSvgParser`（SVG 子集解析）/ `OsdIcon`（模型与绘制单元）/ `SvgPathParser`（path 数据）/ `OsdIconLibrary`（资源加载、缓存与缩放绘制），现有测试改为直接覆盖 `OsdSvgParser.Parse`。
  - [x] `MouseTrailForm` 抽 `LayeredOverlaySurface`（DIB / Graphics / Present / Release），窗体只保留窗口外观、渲染编排和失败上报。
- [x] **12. `MainForm` 拆分**
  - [x] 抽出 `TitleBarController`：标题栏颜色/字体/悬停与按下状态、图标与三个按钮绘制、`WM_NCHITTEST`/`WM_NCMOUSEMOVE`/`WM_NCMOUSELEAVE`/`WM_NCLBUTTONDOWN`/`WM_NCACTIVATE` 等消息、`WM_NCCALCSIZE` 客户区扩展和 Windows 11 边框配色；`MainForm.Chrome.cs` 只剩接线和必须由窗体处理的 `base.WndProc` 调用与托盘隐藏保护。
  - [x] 抽出 `WindowAppearance`：外观解析、托盘菜单/窗体底色/WebView2 首帧/标题栏同步，以及“外观签名（含系统明暗偏好）未变就跳过”的短路；`MainForm.Windowing.cs` 不再持有 `appliedAppearanceSignature`。
  - [x] 可选评估：`WebViewHost` 的 `WebViewLifetime` 抽取（2026-12-16 评估结论：**暂缓整体抽取**）。`WebViewHost` 582 行中约七成为生命周期与浏览器进程回收，但直接依赖 WinForms `WebView2` / `CoreWebView2` 和窗口线程，仅搬移代码不提升可测性（覆盖率配置已排除 `WebViewHost.cs` 这类 UI/原生壳层），创建/释放/导航取消等竞态也缺少自动化测试；当前调用方只有 `MainForm`。若后续出现多窗口复用或需要给挂起/恢复补测试，优先抽 `WebViewBrowserProcessReaper` 和挂起消息缓冲区两个低风险小块，再评估是否抽 `WebViewLifetime`。
  - `MainForm` 只保留组装、WebView 消息派发和关闭协调。
- [x] **13. 前端结构拆分**
  - `gestureEditorContext.js` 按域拆 store / composable，context 只做聚合：抽出 `context\editorState.js`（模块级单例状态）、`context\editorIds.js`（id/身份键）、`context\useEditorConfigBridge.js`（宿主消息桥接与配置替换）、`context\useEditorApplicationFlow.js`（应用选择流程）、`context\useEditorExclusions.js`（排除项与待删动作确认）；facade 按域分组，键集合由 `gestureEditorContext.test.js` 锁定。
  - `gestureEditorNormalizers.js` 按域拆到 `utils\normalizers\*.js`，保留 `index.js` 导出路径：`gestureEditorNormalizers.js` 改为纯转发层，原有 17 个调用方和 2 个测试文件无需改动。
  - `ActionPickerDialog` / `ProgramPickerDialog` 共抽 `composables\usePickerList.ts`（搜索、过滤、高亮、键盘导航、滚动跟随）与 `components\picker\PickerShell.vue`（`BaseDialog` 外壳、搜索行、listbox 容器与空状态），`BaseDialog` 新增 `showHead` 关闭标题栏；新增 `usePickerList.test.js`。
  - `App.vue` 抽 `components\app\AppGlobalDialogs.vue`、`composables\useWelcomeFlow.js`、`composables\useExistingProgramPicker.js` 和 `composables\useUiReadyNotification.js`；`quickSearch` / 侧栏弹窗 / 欢迎流程 / 已有程序选择器的实例仍由 `App.vue` 创建后传入，避免重复调用产生独立实例。

第 3 批验证结果：Debug 构建 0 警告 / 0 错误；后端 489 通过；`dotnet format --verify-no-changes` 通过；前端 Prettier / typecheck 通过，591 通过 / 8 跳过（本次未改前端）。

## 第 4 批（已完成）

目标：补护栏，防止前后端契约和核心策略继续漂移。

- [x] **14. 契约一致性测试**（已完成）
  - 新增 `src\WuGesture.App\Web\src\constants\uiContract.snapshot.json` 作为前后端共享快照：40 项 WebView 消息类型、16 组配置枚举和 21 项界面数值边界。
  - 后端 `tests\WuGesture.App.Tests\Contracts\UiContractConsistencyTests.cs`：反射校验 `WebViewMessageTypes` 与 `GestureConfigContract` 各嵌套常量类；对每个后端强制边界用 `GestureConfigNormalizer.Normalize` 做下界/上界裁剪校验；快照中出现未登记的新边界会失败，目前 `amount` / `frictionCount` 显式登记为仅前端编辑器的输入范围（后端只保底正数，没有上限裁剪）。（`uiDefaults` 默认值快照见「原未进入批次的清单项」。）
  - 前端 `Web\src\constants\uiContract.test.js`：校验 `WEBVIEW_MESSAGE_TYPES`、`gestureEditorOptions.js` / `theme\scheme.ts` 中的枚举，以及 `GESTURE_EDITOR_LIMITS` 的 `min` / `max` 与同一快照一致。
  - 评估结论：暂不做单一来源生成。快照由两端测试共同读取，修改契约必须同时更新后端常量、前端常量和快照；后续若重复维护成本变高，再考虑由快照生成两端常量。
- [x] **15. 测试补齐与覆盖率口径**（已完成）
  - 可注入纯策略：`WindowControlTargetPolicy` 增加可注入 Win32 查询的判定重载（可见性/遮蔽、根窗口、属主链、Shell 类名/进程、桌面判定），新增 `GestureEngine\WindowControlTargetPolicyTests` 覆盖隐藏/遮蔽、子窗口按根窗口归类、Shell 类与宿主进程、explorer 文件夹白名单、属主链、循环与 32 层上限；`HotkeyDeliveryPolicyTests` 与 `ProcessQueryTests` 已覆盖其余纯策略，补充空窗口 `GetProcessName` 断言。
  - 配置异常路径：`ConfigurationCoordinator` 构造函数增加可选的 `GestureConfigStore` 注入；`ConfigurationCoordinatorTests` 覆盖保存非法 JSON、保存成功写盘回调、重载更高 schema 版本失败、导出非法 JSON 在弹窗前失败、WebDAV 恢复/备份非法 JSON 失败。
  - 更新下载与校验：`UpdateService.ParseRelease` 改为 `internal` 并补充发布信息解析/回退/拒绝用例；抽出 `VerifyPackageChecksumAsync`，测试匹配哈希、缺失哈希和哈希不匹配时删除更新包并抛出异常。
  - 新增 `coverlet.runsettings`：显式排除 WinForms 窗体、WebView2 宿主、覆盖层渲染、低级 hook 与系统硬件/Shell 原生封装等 UI/原生壳层，保留核心逻辑在统计分母中；同步接入 CI 与本地验证命令。
  - 按新分母调整下限：排除壳层后当前实测行覆盖率 47.43%、分支 45.71%（排除前为 27.5% / 27.5%），下限由 23% / 21% 上调为 **42% / 41%**，仍保留约 4 个百分点余量。

## 原未进入批次的清单项（已全部完成）

以下条目原未分配批次，现已逐项完成，保留记录便于追溯。

| 项 | 状态 | 说明 |
|---|---|---|
| 发行工作流令牌暴露 | 已完成 | `.github/workflows/release.yml` 顶层权限收窄为 `contents: read`，仅 release job 拥有 `contents: write`；`GITEE_REPOSITORY` / `GITEE_TOKEN` 从 job 级 env 移到最后两个 Gitee 步骤的步骤级 env，job 级只保留 `HAS_GITEE` 布尔判断；镜像推送改用步骤内有效的 `GIT_CONFIG_*` 认证头，不把令牌写入 remote URL/命令行/`.git/config`。Gitee API 脚本仍按接口要求使用查询串令牌，依赖 GitHub secrets 日志遮蔽，需使用最小权限短期令牌 |
| `BrightnessController` 静态可变状态 | 已完成 | 删除无调用者的 `InvalidateCache` 和未使用的 `cachedMonitorForCleanup` 字段，并在类注释中明确静态缓存只由 `BrightnessAdjustmentQueue` 的串行工作循环读写，将来跨线程接线前必须先加锁或移入队列 |
| `MSB3277` 被 `NoWarn` 屏蔽 | 已完成 | 新增 `Directory.Build.targets`，在 `ResolveAssemblyReferences` 前移除 WebView2 包无条件引入但项目未使用的 WPF 程序集引用（其引用的 WindowsBase 5.0 与 .NET 10 的 4.0 冲突）；两个 csproj 删除 `NoWarn;MSB3277` |
| 命名空间与目录不一致 | 已完成 | `Configuration/` 全部文件统一为 `WuGesture.App.Configuration`，`Overlay/LevelOsdOverlay.cs` 统一为 `WuGesture.App`；应用和测试工程通过 `<Using Include="WuGesture.App.Configuration" />` 全局引入配置命名空间，少数 Configuration 文件显式补充 `WuGesture.App.GestureEngine` 引用 |
| WebView 出站消息手写匿名对象 | 已完成 | 新增 `Application/WebViewOutboundPayloadFactory.cs` 集中构造状态、录制结果、配置/WebDAV 结果、应用选择、更新提示等全部出站消息；`MainForm`、`ApplicationPickerCoordinator`、`GestureFeedbackCoordinator`、`UpdateCoordinator` 不再手写匿名对象，并补充 `WebViewOutboundPayloadFactoryTests` |
| `WebViewHost` 反射读私有字段 | 已完成 | 注释补充守护测试指引，新增 `WebViewHostReflectionGuardTests` 锁定 `WebView2._coreWebView2Controller` 字段存在且为 `CoreWebView2Controller` 类型 |
| 数值边界三处维护 | 已完成 | 共享契约快照新增 `uiDefaults`，后端校验 `new GestureUiSettings()` 序列化结果与快照一致，前端校验 `DEFAULT_UI_SETTINGS` 与快照一致（显式记录 `appearance.systemAccent` 仅前端运行时存在、`sidebar.collapsed` 前后端默认值不同两项差异） |
| 测试目录扁平 | 已完成 | 测试按源码目录归入 `Application/`、`Configuration/`、`GestureEngine/`、`Overlay/`、`Updater/`、`Contracts/`，根目录只保留 `GlobalUsings.cs`、`TestData.cs`、`TemporaryDirectory.cs`；`AppLogWriterTests`、`ProgramActionTests`、`ProcessIdentityQueryTests` 同步重命名为 `AppLoggerTests`、`ProgramActionMappingTests`、`ProcessQueryTests` |
| `.editorconfig` CA 规则降级 | 已完成 | `CA1725`、`CA1806` 恢复为 warning 并修复全部违规（`WndProc` 参数名、显式丢弃 `ReleaseDC` / `GetWindowThreadProcessId` 返回值）；`CA1822`、`CA1838`、`CA1859`、`CA1861` 保留 `suggestion` 并在 `.editorconfig` 逐条写明原因 |
| `GestureParserWorkerTests` 2 秒超时 | 已完成 | 两个用例改为轮询执行结果的条件等待，超时放宽到 30 秒，慢 CI 上不再因固定 2 秒等待而抖动 |

## 实施约束

- 不改变 hook 线程、后台写盘、单实例、WebView2 消息来源校验等既有架构约束。
- `DesktopWindowClassifier` / `DesktopSurfaceWalker` 的委托注入是为可测试性保留的，不随 P/Invoke 收口一并删除。
- 每次改动完成后按仓库要求关闭正在运行的 `WuGesture`，执行 Debug 构建和测试；涉及结构、启动流程、配置、WebView 消息或核心职责变化时同步更新 `PROJECT_STRUCTURE.md`。
- 不自动执行 `git commit`；提交信息在改动完成后的回复中给出，等明确要求再提交。

## 验证命令

```powershell
dotnet build WuGesture.slnx -c Debug -warnaserror
dotnet format WuGesture.slnx --verify-no-changes
dotnet test WuGesture.slnx --no-build --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory artifacts\test-results
.\scripts\check-coverage.ps1

# src\WuGesture.App\Web
cmd /c "pnpm format:check"
cmd /c "pnpm typecheck"
cmd /c "pnpm test"
```

发行标签前的完整门禁见 `AGENTS.md` 和 `docs/releasing.md`。
