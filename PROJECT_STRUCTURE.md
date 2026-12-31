# WuGesture 项目文件位置索引
路径 → 职责的极简索引；架构、行为、配置与发布细节见 `docs/architecture.md`、`docs/releasing.md`。
## 根目录树
```text
WuGesture/
├─ .github/                  # workflows/、actions/setup-build/、dependabot.yml
├─ docs/                     # architecture.md、releasing.md、memory.md、design/待办项.md、images/
├─ scripts/                  # 12 个 PowerShell 脚本
├─ site/                     # 预览站点：产品单页与 demo 包装页
├─ src/WuGesture.App/        # Application、Configuration、Extensions、GestureEngine、Overlay、Resources、Updater、Web、csproj
├─ src/WuGesture.Extensibility/ # 扩展契约 SDK（AGPL-3.0-only）
├─ tests/WuGesture.App.Tests/ # 按模块分目录的 xUnit 测试
├─ tests/WuGesture.ExtensionTestFixtures/ # 测试假插件工程
├─ .vscode/                  # 编辑器设置
└─ 根文件                    # AGENTS.md、README.md、PROJECT_STRUCTURE.md、Directory.Build.*、其余根配置
```
## 根目录文件
- `AGENTS.md` — 代理协作与改动约束
- `README.md` — 用户功能、安装与构建概览
- `PROJECT_STRUCTURE.md` — 项目文件位置索引（本文件）
- `LICENSE.txt` — 项目许可全文（AGPL-3.0-only，版权方 illlustionary）
- `WuGesture.slnx` — .NET 解决方案
- `Directory.Build.props` — 共用构建属性、分析器开关与 NuGet 依赖锁定（各项目目录 `packages.lock.json`）
- `Directory.Build.targets` — 移除 WebView2 WPF 引用冲突
- `coverlet.runsettings` — 覆盖率采集配置
- `global.json` — 固定 .NET SDK 版本
- `.editorconfig` — 代码风格与规则约定
- `.prettierrc.json` — Prettier 格式化规则
- `.gitignore` — Git 忽略规则
- `.env.example` — 环境变量与 GitHub Actions secrets 配置示例（不含真实凭据）
## docs
- `docs/architecture.md` — 架构与行为说明
- `docs/releasing.md` — 本地发布与维护流程
- `docs/memory.md` — 当前程序内存占用现状（后台常驻与配置窗口，含测量方法）
- `docs/design/待办项.md` — 未完成或搁置的想法（结构与测试债务）
- `docs/images/` — README 截图与演示 GIF
## scripts
- `scripts/common.ps1` — 脚本共享辅助函数（进程停止、版本标签校验与路径解析、原生命令执行）
- `scripts/build-site.ps1` — 组装 GitHub Pages 预览站点输出到 `artifacts\site`
- `scripts/check-coverage.ps1` — 校验覆盖率阈值
- `scripts/draft-release-notes.ps1` — 由提交生成附注标签更新说明草稿
- `scripts/generate-app-icon.ps1` — 由 SVG 生成多尺寸 ICO
- `scripts/package-debug.ps1` — 生成 Debug 调试压缩包
- `scripts/package-release.ps1` — 按附注标签正文生成带版本的发行包
- `scripts/publish-app.ps1` — 发布应用到输出目录并校验扩展 SDK 程序集
- `scripts/sync-gitee.ps1` — 同步 main 与标签到 Gitee
- `scripts/tag-release.ps1` — 由本地草稿创建附注标签并推送发行
- `scripts/upload-gitee-release.ps1` — 上传 Gitee 发行版附件
- `scripts/verify-package.ps1` — 校验发行 ZIP 完整性
## site
- `site/index.html` — 产品单页：可交互手势试玩、功能特性、界面导览、下载安装与常见问题
- `site/styles.css` — 产品单页与 demo 包装页共用样式（浅色/深色主题、手势试玩与灯箱等交互样式）
- `site/site.js` — 产品单页交互脚本（主题切换、手势试玩、截图灯箱与回到顶部；源码直开时图片回退到 `docs/images/`）
- `site/demo/index.html` — 在线体验包装页，用 iframe 嵌入前端构建产物；共享明暗主题选择
- `site/favicon.svg`、`site/favicon.ico` — 站点图标（应用原始 `Resources/wu.svg`、`Resources/wu.ico` 的副本），构建时同步注入 `demo/app/`
- 站点图片在构建时由 `docs/images/` 复制为 `assets/images/`，不在 `site/` 内另存副本。
## .github
- `.github/workflows/ci.yml` — 推送/PR 触发测试入口
- `.github/workflows/test.yml` — 共用构建、格式与单测流程
- `.github/workflows/release.yml` — `v*` 标签打包发行流程
- `.github/workflows/pages.yml` — `main` 变更站点/前端/截图时构建并部署 GitHub Pages
- `.github/actions/setup-build/action.yml` — 构建环境准备 action
- `.github/dependabot.yml` — NuGet/npm/Actions 依赖更新
## 桌面应用 src/WuGesture.App
- `WuGesture.App.csproj` — 应用工程定义、前端构建集成与 `win-x64` 发布 RID（同目录 `packages.lock.json` 锁定 NuGet 依赖）
### Application/（58）
- `Application/AppIdentity.cs` — 应用身份、事件名与启动参数常量
- `Application/AppLogger.cs` — 应用级 JSONL 日志
- `Application/AppPaths.cs` — 本地/漫游/便携路径解析
- `Application/DirectorySync.cs` — 便携迁移与更新暂存恢复的目录复制/校验/清理辅助
- `Application/ApplicationIconDataUrl.cs` — 程序图标转 PNG DataURL 缓存
- `Application/ApplicationPickerCoordinator.cs` — 程序/窗口拾取消息协调
- `Application/ApplicationRestart.cs` — 便携切换后的重启辅助
- `Application/ApplicationTargetPickerForm.cs` — 全屏窗口拾取取景窗体
- `Application/BootSplashAnimation.cs` — 启动动画时间轴与缓动计算
- `Application/BootSplashForm.cs` — 启动动画透明浮窗
- `Application/BootSplashLogo.cs` — 启动 Logo 折线几何数据
- `Application/BootSplashPlacement.cs` — 启动动画居中几何计算
- `Application/CloseRequestPolicy.cs` — 关闭请求类型判定
- `Application/CommandLineQuoting.cs` — Windows 命令行参数转义
- `Application/ConfigurationCoordinator.cs` — 配置保存/重载/导入导出协调
- `Application/ElevationLauncher.cs` — 提权与计划任务启动编排
- `Application/ElevationState.cs` — 管理员令牌与用户 SID 检测
- `Application/ExtensionCoordinator.cs` — 扩展页 WebView 消息处理、商店索引/安装/更新/卸载统一操作管线、手动执行与名称刷新回调
- `Application/MainForm.cs` — 主窗字段、构造装配、关闭/服务释放与 UI 线程辅助
- `Application/MainForm.Boot.cs` — 启动动画、WebView2 就绪等待与主窗首次显示
- `Application/MainForm.Chrome.cs` — 主窗自绘标题栏接线
- `Application/MainForm.Configuration.cs` — 配置应用、动作名称刷新、UI/扩展设置同步、开机自启与应用行为
- `Application/MainForm.Initialization.cs` — 后台初始化编排、服务启动与启动失败处理
- `Application/MainForm.Overlays.cs` — 浮层窗体生命周期、覆盖层定位/预览、亮度诊断与恢复
- `Application/MainForm.Tray.cs` — 托盘显隐/恢复、关闭行为、暂停状态与更新通知
- `Application/MainForm.WebCommands.cs` — WebView 唤醒/目录/录制/暂停命令处理
- `Application/MainForm.WebMessages.cs` — WebView 入站消息分派、状态/规则/结果回发与事件转发
- `Application/MainForm.Windowing.cs` — 主窗状态持久化与托盘隐藏
- `Application/NativeErrors.cs` — Win32 错误码常量
- `Application/NativeMethods.cs` — 共用 Win32 P/Invoke 声明
- `Application/PasswordPromptForm.cs` — 导入/恢复配置时输入 WebDAV 加密密码的模态对话框
- `Application/PortableMode.cs` — 便携模式判定与设置/扩展迁移
- `Application/PortableUpdateStash.cs` — 更新期间便携配置与扩展兜底恢复
- `Application/Program.cs` — 程序入口、启动参数与运行生命周期
- `Application/Program.HelperModes.cs` — 计划任务辅助模式与参数解析
- `Application/Program.SingleInstance.cs` — 既有实例唤醒/退出请求与监听
- `Application/Program.Startup.cs` — 便携启动恢复日志、异常日志与 WebView2 Runtime 检查
- `Application/ScheduledTaskLauncher.cs` — 高权限计划任务注册与触发
- `Application/StartupHandoff.cs` — 计划任务启动标记传递
- `Application/StartupWindowPolicy.cs` — 启动期窗口显示时机与首次最大化策略
- `Application/SystemTheme.cs` — 系统应用明暗偏好读取
- `Application/TitleBarController.cs` — 自绘标题栏绘制与命中
- `Application/TitleBarLayout.cs` — 标题栏纯几何计算
- `Application/TrayMenuController.cs` — 托盘图标、右键菜单与系统通知控制
- `Application/TrayMenuRenderer.cs` — 托盘菜单自绘渲染
- `Application/TrayVisibilityPolicy.cs` — 托盘隐藏与外部显示请求策略
- `Application/UpdateCoordinator.cs` — 更新检查（含每日自动检查与后台通知）/下载/重启协调
- `Application/WebMessageRouter.cs` — WebView 入站消息路由
- `Application/WebViewExtensionsPayloadFactory.cs` — extensions、扩展索引、操作结果与动作结果负载构造
- `Application/WebViewHost.cs` — WebView2 生命周期与导航宿主
- `Application/WebViewHostContract.cs` — 虚拟主机与 profile 路径契约
- `Application/WebViewMessageDtos.cs` — WebView 入站消息 DTO
- `Application/WebViewMessageTypes.cs` — WebView 消息类型常量
- `Application/WebViewOutboundPayloadFactory.cs` — 出站消息 payload 构造
- `Application/WebViewRulesPayloadFactory.cs` — rules 消息 payload 构造
- `Application/WindowAppearance.cs` — 标题栏/窗体/WebView 主题同步
- `Application/WindowStateStore.cs` — 窗口位置尺寸与最大化持久化
- `Application/WindowsAccentColor.cs` — 系统强调色读取缓存
### Configuration/（19）
- `Configuration/ApplicationIdentityNormalizer.cs` — 程序名/进程名规范化
- `Configuration/ConfigStorageContract.cs` — 配置文件名与存储常量契约
- `Configuration/ConfigWriteScheduler.cs` — 配置写盘串行合并队列
- `Configuration/DefaultGestureConfig.cs` — 默认用户配置快照
- `Configuration/DefaultGestureRules.cs` — 默认全局手势规则
- `Configuration/GestureActionLibrary.cs` — 动作库与引用治理
- `Configuration/GestureActionNaming.cs` — 动作显示名称三级解析与默认名
- `Configuration/GestureConfig.cs` — 配置 JSON DTO 模型
- `Configuration/GestureConfigContract.cs` — 配置/运行时字符串契约
- `Configuration/GestureConfigLoadException.cs` — 配置加载失败异常
- `Configuration/GestureConfigMapper.cs` — 配置到运行时规则映射
- `Configuration/GestureConfigNormalizer.cs` — 配置补全与范围校验
- `Configuration/GestureConfigStore.cs` — 配置加载/保存/导入导出存储
- `Configuration/GestureUiSettings.cs` — UI 设置持久化模型
- `Configuration/HotkeyDisplayFormatter.cs` — 虚拟键名转可读文本
- `Configuration/SettingsFileStore.cs` — 单文件设置读写共享层
- `Configuration/WebDavConfigSyncService.cs` — WebDAV 配置备份与恢复
- `Configuration/WebDavPasswordProtector.cs` — WebDAV 密码 PBKDF2+AES-GCM 加解密与 DPAPI 密钥保护
- `Configuration/WebDavProtocolContract.cs` — WebDAV 协议常量
### Extensions/（10）
- `Extensions/ExtensionCatalogClient.cs` — 插件索引拉取、Release 资产筛选与索引解析
- `Extensions/ExtensionDirectoryTransaction.cs` — 扩展目录暂存移入、更新备份/回滚与清理
- `Extensions/ExtensionLoader.cs` — 单插件可回收加载上下文、动作发现与释放
- `Extensions/ExtensionManager.cs` — 扩展目录入口、锁内状态访问、启停与卸载
- `Extensions/ExtensionManager.Fingerprint.cs` — 目录文件指纹与快照深比较
- `Extensions/ExtensionManager.Lifecycle.cs` — 加载器释放、目录删除重试与回收移动
- `Extensions/ExtensionManager.Loading.cs` — 扩展目录扫描、清单校验与加载激活
- `Extensions/ExtensionManager.Snapshots.cs` — 快照构造、目录名解析、日志适配与条目模型
- `Extensions/ExtensionManifest.cs` — extension.json 解析与校验（含 keywords 规范化）
- `Extensions/ExtensionPackageStager.cs` — 插件包下载、SHA256 校验、安全解压与清单核验
- `Extensions/ExtensionRuntime.cs` — 静态入口与动作成功通知，供动作执行器调用
- `Extensions/ExtensionStartupActions.cs` — 任务栏控制扩展的启动隐藏恢复与禁用/卸载/退出恢复动作
- `Extensions/ExtensionState.cs` — 状态枚举、快照模型与日志委托
- `Extensions/ExtensionStore.cs` — 插件商店门面（协调索引拉取、包暂存与目录事务，持有 HttpClient 生命周期）
### GestureEngine/（63）
- `GestureEngine/ActionDispatcher.cs` — 滚轮/松键动作派发队列
- `GestureEngine/ActionExecutor.cs` — 动作派发、扩展动作与光标坐标
- `GestureEngine/ActionExecutor.Hotkey.cs` — 快捷键发送重试与目标窗口投递
- `GestureEngine/ActionExecutor.Keyboard.cs` — 键盘布局/扫描码解析与输入事件构造
- `GestureEngine/ActionExecutor.Native.cs` — SendInput/PostMessage 等 P/Invoke 与输入结构体
- `GestureEngine/ActionExecutor.Program.cs` — 程序启动参数与 shell 引号
- `GestureEngine/ActionExecutor.SystemActions.cs` — 音量与亮度系统动作
- `GestureEngine/ActionExecutor.Window.cs` — 窗口控制与置顶切换
- `GestureEngine/ApplicationExclusionMatcher.cs` — 排除项匹配与规则标志
- `GestureEngine/AudioController.cs` — 系统音量与静音控制
- `GestureEngine/BrightnessAdjustmentQueue.cs` — 亮度增量后台串行队列
- `GestureEngine/BrightnessChannelPolicy.cs` — 亮度通道选择与判定
- `GestureEngine/BrightnessController.cs` — 显示器亮度调节控制
- `GestureEngine/BrightnessDiagnostics.cs` — 亮度检测模型与纯逻辑
- `GestureEngine/BrightnessHardware.cs` — 亮度 DDC/WMI/显示器硬件访问
- `GestureEngine/ConfiguredScopeContextProvider.cs` — 配置分类转作用域上下文
- `GestureEngine/DesktopSurfaceWalker.cs` — 桌面外壳窗口链判定
- `GestureEngine/DesktopWindowClassifier.cs` — 桌面/Shell 窗口识别
- `GestureEngine/EdgeActionConfigNormalizer.cs` — 边缘动作运行时规范化
- `GestureEngine/EdgeActionExecutor.cs` — 边缘动作共享执行核心
- `GestureEngine/EdgeActionFormatting.cs` — 边缘动作名称格式化
- `GestureEngine/EdgeActionService.cs` — 边缘操作服务生命周期、配置更新与 UI 投递
- `GestureEngine/EdgeActionService.Contracts.cs` — 边缘动作事件参数、测试依赖接缝与执行结果
- `GestureEngine/EdgeActionService.Detection.cs` — 边角/摩擦边命中判定与全屏/排除判断
- `GestureEngine/EdgeActionService.Execution.cs` — 边缘动作筛选、执行与失败通知
- `GestureEngine/EdgeActionService.Polling.cs` — 后台鼠标轮询、光标/按键读取与抑制窗口
- `GestureEngine/EdgeActionService.Wheel.cs` — 边缘滚轮匹配、提示请求与串行动作队列
- `GestureEngine/EdgeClickController.cs` — 边缘点击状态机
- `GestureEngine/EdgeClickHintEventArgs.cs` — 边缘点击提示事件参数
- `GestureEngine/EdgeClickHintPublisher.cs` — 边缘点击提示发布状态机
- `GestureEngine/EdgeHitTester.cs` — 边缘与角落命中几何计算
- `GestureEngine/EdgeLocation.cs` — 边缘位置枚举模型
- `GestureEngine/ForegroundWindowFullscreenDetector.cs` — 前台全屏窗口检测
- `GestureEngine/ForegroundWindowScopeContextProvider.cs` — 前台窗口作用域上下文
- `GestureEngine/FrictionTracker.cs` — 摩擦边触发状态跟踪
- `GestureEngine/FullscreenWindowHeuristics.cs` — 全屏判定纯函数
- `GestureEngine/GestureActionFailedEventArgs.cs` — 动作失败事件参数
- `GestureEngine/GestureCaptureGate.cs` — 手势门控后台刷新快照
- `GestureEngine/GestureCapturePolicy.cs` — 解析线程采集门控策略
- `GestureEngine/GestureDirection.cs` — 8 方向枚举
- `GestureEngine/GestureDpiScale.cs` — 光标所在显示器的 DPI 缩放查询
- `GestureEngine/GestureInputCapture.cs` — 钩子侧捕获与吞键状态机
- `GestureEngine/GestureMatcher.cs` — 手势规则匹配与优先级
- `GestureEngine/GestureMouseButton.cs` — 触发键与修饰键枚举
- `GestureEngine/GestureParserWorker.cs` — 手势解析工作线程队列
- `GestureEngine/GesturePreviewClearedEventArgs.cs` — 预览清除事件参数
- `GestureEngine/GestureProgressEventArgs.cs` — 手势进度事件参数
- `GestureEngine/GestureRecognizedEventArgs.cs` — 手势识别事件参数
- `GestureEngine/GestureRecognizer.cs` — 轨迹转方向模式识别
- `GestureEngine/GestureRecordingCompletedEventArgs.cs` — 录制完成事件参数
- `GestureEngine/GestureRule.cs` — 运行时规则与动作模型
- `GestureEngine/GestureRuntimeDefaults.cs` — 手势/边缘运行时阈值常量
- `GestureEngine/GestureScopeContext.cs` — 规则匹配作用域上下文
- `GestureEngine/GestureService.cs` — 手势服务门面与生命周期
- `GestureEngine/GestureSession.cs` — 单次手势会话状态
- `GestureEngine/GestureSessionFeedback.cs` — 会话反馈事件发布与节流
- `GestureEngine/GestureSessionPolicy.cs` — 目标窗口与禁用策略
- `GestureEngine/GestureStartDiagnostics.cs` — 手势启动分段诊断日志
- `GestureEngine/GestureTrackingController.cs` — 手势跟踪状态机、生命周期与采样
- `GestureEngine/GestureTrackingController.Completion.cs` — 松键收尾、录制/滚轮/普通手势完成与动作派发
- `GestureEngine/GestureTrackingController.Preview.cs` — 进度发布与方向/规则预览
- `GestureEngine/GestureTrackingController.Wheel.cs` — 滚轮蓄积、滚轮修饰规则与连续动作执行
- `GestureEngine/GestureTrajectory.cs` — 录制轨迹归一化到 SVG 画布的预览工具
- `GestureEngine/GestureWheelDirection.cs` — 滚轮修饰方向枚举
- `GestureEngine/HotkeyDeliveryPolicy.cs` — 快捷键投递降级策略
- `GestureEngine/KeyboardShortcutRecorder.cs` — 快捷键录制键盘钩子
- `GestureEngine/MonitorCapabilityCache.cs` — 目标屏亮度能力缓存
- `GestureEngine/MouseHook.cs` — 全局低级鼠标钩子
- `GestureEngine/MouseHookEventArgs.cs` — 鼠标钩子事件参数
- `GestureEngine/MouseInput.cs` — 小位移右键/中键重放
- `GestureEngine/ProcessImageQuery.cs` — 进程镜像路径查询
- `GestureEngine/ShellUiWindowHeuristics.cs` — Shell UI 窗口判定纯函数
- `GestureEngine/ThrottledLogGate.cs` — 限频日志开关
- `GestureEngine/UiThreadDispatcher.cs` — UI 线程投递辅助
- `GestureEngine/WheelGestureController.cs` — 滚轮手势可变状态控制
- `GestureEngine/WindowControlTargetPolicy.cs` — 窗口控制目标判定策略
- `GestureEngine/WindowProcessCache.cs` — 窗口进程身份短期缓存
### Overlay/（24）
- `Overlay/DirectShowUnmatchedHintAudioPlayer.cs` — 彩蛋语音 DirectShow 播放
- `Overlay/FadeOverlaySurface.cs` — 淡出内容离屏合成绘制
- `Overlay/GestureFeedbackCoordinator.cs` — 手势反馈覆盖层与消息协调
- `Overlay/GestureHintRenderer.cs` — 规则提示与预览渲染计时
- `Overlay/LayeredOverlaySurface.cs` — 分层窗口 DIB 绘制表面
- `Overlay/LevelOsdOverlay.cs` — 音量/亮度 OSD 请求入口
- `Overlay/LevelOsdRenderer.cs` — 音量/亮度 OSD 渲染计时
- `Overlay/MouseTrailForm.cs` — 全桌面透明轨迹覆盖窗
- `Overlay/MouseTrailRenderer.cs` — 手势轨迹与画笔绘制
- `Overlay/OsdIcon.cs` — OSD 图标模型与绘制单元
- `Overlay/OsdIconLibrary.cs` — 嵌入 OSD 图标加载缓存
- `Overlay/OsdSvgParser.cs` — OSD SVG 图标解析器
- `Overlay/OverlayColor.cs` — 覆盖层颜色与透明度换算
- `Overlay/OverlayFadeController.cs` — 覆盖层显示/淡出计时模板
- `Overlay/OverlayGeometry.cs` — 覆盖层圆角矩形路径
- `Overlay/OverlayMetrics.cs` — 浮层预设尺寸、圆角、居中定位、字体创建与方向符号
- `Overlay/OverlayPositioning.cs` — 拖拽定位模型与事件参数
- `Overlay/OverlayPositioningInputHook.cs` — 定位期间临时输入钩子
- `Overlay/OverlayThemePalette.cs` — 浮层造型与主题色板
- `Overlay/SvgPathParser.cs` — SVG path 数据解析器
- `Overlay/UnmatchedGestureHint.cs` — 未匹配方向/彩蛋提示内容
- `Overlay/UnmatchedGestureHintSession.cs` — 单会话彩蛋短语状态
- `Overlay/UnmatchedHintAudio.cs` — 彩蛋语音抽象与映射
- `Overlay/UnmatchedHintFeedback.cs` — 未匹配提示状态编排
### Updater/（4 .cs + 1 .ps1）
- `Updater/AppVersionComparer.cs` — 宿主与扩展更新共用的版本号解析/比较规则
- `Updater/UpdateModels.cs` — 更新检查/进度/失败模型
- `Updater/UpdateService.cs` — Release 查询与更新下载
- `Updater/UpdateSources.cs` — 更新源定义与归一化
- `Updater/apply-update.ps1` — 独立更新替换脚本
### Resources/
- `Resources/wu.ico` — 应用图标
- `Resources/wu.svg` — 应用图标矢量源
- `Resources/Osd/volume-{mute,low,medium,high}.svg` — 音量四态 OSD 图标
- `Resources/Sounds/{ngmhhy,ciallo}.mp3` — 未匹配彩蛋语音
- Web/：前端详细结构见 `src/WuGesture.App/Web/PROJECT_STRUCTURE.md`
## 扩展 SDK src/WuGesture.Extensibility
- `WuGesture.Extensibility.csproj` — SDK 工程定义与 `win-x64` 发布 RID（同目录 `packages.lock.json` 锁定 NuGet 依赖）
- `ExtensionApi.cs` — 契约版本与程序集名常量
- `IWuGestureExtension.cs` — 扩展入口接口
- `IExtensionAction.cs` — 扩展动作接口
- `ExtensionActionContext.cs` — 动作执行上下文
- `README.md` — SDK 用法、许可边界与接口版本规则
## 测试 tests/WuGesture.App.Tests
- `Application/`（46 个）：主窗策略、便携/更新、WebView 消息与扩展协调器（按场景分 partial）等
- `Configuration/`（18 个）：配置存储、规范化（按场景 partial）、映射、动作名称解析与默认配置等
- `Contracts/`（1 个）：UI 契约一致性
- `Extensions/`（20 个）：扩展清单解析、加载器/运行时、启动动作、加载状态、执行/禁用、卸载清理、插件商店索引/安装/更新（按场景 partial）与共享测试夹具
- `GestureEngine/`（52 个）：识别、匹配、动作、音频、键盘、边缘与亮度等（按场景分 partial）
- `Overlay/`（17 个）：渲染、定位、OSD 与彩蛋语音等（按场景分 partial）
- `Updater/`（2 个）：更新服务与共享版本比较
- `GlobalUsings.cs`、`TemporaryDirectory.cs`、`TestData.cs` — 测试全局 using 与共享辅助
- `WuGesture.App.Tests.csproj` — xUnit 测试工程（同目录 `packages.lock.json` 锁定 NuGet 依赖）
## 测试假插件 tests/WuGesture.ExtensionTestFixtures
- `WuGesture.ExtensionTestFixtures.csproj` — 引用 SDK 的测试假插件工程（同目录 `packages.lock.json` 锁定 NuGet 依赖）
- `TestExtension.cs` — 正常扩展：echo/fail 动作与 Dispose 标记
- `FaultyExtensions.cs` — 构造/GetActions 异常、空动作、混合动作与释放假扩展
- `TestMarker.cs` — 跨加载上下文追加标记文件的辅助
## 维护规则
- 仅记录“路径 → 模块/文件职责”索引；架构与行为见 `docs/architecture.md`，发行与脚本流程见 `docs/releasing.md`。
- 增删文件、调整目录布局、启动流程、配置、构建发布、WebView 消息或核心模块职责时同步更新本索引与 `Web/PROJECT_STRUCTURE.md`。
- 文档落点、过程性文档清理与前后端索引边界见 `AGENTS.md`「文档放置与维护」。
