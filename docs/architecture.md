# 架构说明

WuGesture 的桌面宿主使用 WinForms 和 WebView2；配置界面是独立的 Vue3 + Vite 工程。原生侧负责输入钩子、手势识别、规则匹配和动作执行，WebView2 负责编辑和展示配置。

## 启动与依赖

发行包直接以 framework-dependent 的 `WuGesture.exe` 作为桌面应用入口，开机自启动、管理员重启和计划任务也直接调用该文件。普通启动默认显示配置窗口，可在应用行为中关闭并改为后台驻留；开机自启动始终后台运行。

### 启动模式

应用行为中的启动模式有三态：

- `normal`：不请求提权。
- `admin`：在启动服务前用 `runas` 重启自身；用户在 UAC 提示中取消或提权失败时不会以普通权限继续运行，而是退出（普通启动先提示原因，后台启动只记录日志），避免出现权限不完整的手势服务。
- `skip-uac`：首次启用时通过一次 UAC 创建 `HighestAvailable` + `InteractiveToken` 的计划任务（动作固定为 `WuGesture.exe --scheduled-launch`），此后每次启动由隐藏的 `--task-handover <pid>` 进程等待旧实例退出后触发该任务，不再弹出 UAC。

任务本身的注册和删除由 `--task-create` / `--task-delete` 两个提权辅助实例完成：它们在创建界面、读取配置或获取单实例互斥体之前，按自身可执行文件路径创建或删除计划任务后立即退出，普通权限实例只负责等待并复查结果，因此首次启用和后续清理都各只需一次 UAC。任务创建失败时本次降级为普通权限继续运行并提示，切换回其他模式时删除任务。

由于任务动作固定，任务实例无法通过命令行接收启动参数，旧实例先把“后台启动/更新后重启”写入 `%LocalAppData%\WuGesture\pending-startup`，由 `--scheduled-launch` 实例读取后删除。

### 运行环境与单实例

- `.NET 10 Desktop Runtime x64` 未安装时，.NET Host 会在应用代码执行前显示系统安装提示。
- 应用启动后会检查 WebView2 Runtime；缺少时显示下载引导并退出，避免在初始化配置界面时出现不明确的异常。
- 单实例由局部命名互斥体保证，重复启动只唤醒已运行实例的配置窗口。
- 带 `--exit` 启动时不创建窗口、不读取配置也不触发提权，而是通过命名事件让已运行实例走正常退出流程，因此普通权限进程也能关闭以管理员身份运行的实例；但退出请求只等待原实例确认收到，不等待进程完全退出，调用方仍需等待进程结束（仓库脚本统一使用 `scripts/common.ps1` 的 `Stop-WuGestureProcess`）。

### 配置保存

本地配置保存采用原子替换：先写同目录临时文件并刷盘，再用 `File.Replace` 一步替换，断电或崩溃不会留下被截断的 `wugesture.settings.json`。

WebDAV 密码默认明文保存以兼容旧配置；在 WebDAV 设置中开启“加密保存密码”并设置独立加密密码后，密码字段使用 PBKDF2-SHA256 派生密钥与 AES-GCM 加密（带 `wg-enc:v1:` 前缀）写入配置文件，加密密码本身以 Windows DPAPI（当前用户）包裹为 `encryptionKeyProtected` 保存在本机，运行时、定时自动备份和 WebDAV 操作会自动解密，无需再次输入。前端只收到明文 WebDAV 密码和加密开关状态，不接触 DPAPI 字段；新加密密码仅在保存时随消息提交一次，保存前即转为 DPAPI 密文并从持久化配置移除。导出配置时，未开启加密则清空 WebDAV 密码，开启加密则保留可解密的密文并移除本机 DPAPI 字段；导入或从 WebDAV 恢复遇到加密密码且本机无法自动解密时会弹出密码输入框，取消输入则清空 WebDAV 密码并关闭加密，由用户重新填写。关闭加密后恢复明文保存并清除密文相关字段。

## 手势流水线

```text
MouseHook
-> GestureInputCapture (high-priority hook callback: capture decision and event enqueue only)
-> GestureParserWorker (dedicated high-priority parser thread)
-> GestureService
-> GestureRecognizer / wheel notch accumulator
-> GestureMatcher
-> ActionExecutor
-> MouseTrailForm / WebView 状态
```

### 输入与解析线程

`MouseHook` 只负责把输入交给 `GestureInputCapture`；捕获层在钩子回调内同步决定是否吞键，并把路径事件无等待投递给独立的 `GestureParserWorker` 线程。`GestureParserWorker` 串行调度 `GestureService`，后者跟踪右键或中键轨迹；滚轮、修饰键变化和手势开始事件都排在最新移动点之后解析，避免依赖轨迹的事件抢在待处理移动之前读到旧路径。`GestureRecognizer` 将轨迹转换为方向模式，`GestureMatcher` 按当前前台窗口的作用域选择规则，`ActionExecutor` 执行命中的动作。这样钩子线程不会等待识别、覆盖层或 WebView。

### 触发键与修饰

先按下的右键/中键是触发键，之后按下的左键或另一个鼠标键作为粘滞修饰参与规则身份：同方向、不同修饰集合可以命中不同规则，左键只能做修饰、不能起手，手势开始前已经按住的键不算修饰也不会被吞。

### 识别与阈值

手势阈值以 96 DPI 下的逻辑单位定义，每次手势开始时按光标所在显示器的 DPI 缩放为物理像素：`GestureDpiScale` 通过 `MonitorFromPoint` + `GetDpiForMonitor` 读取 effective DPI，查询失败或缺少系统导出时回退 1.0，缩放作用于 `EffectiveMove`、`MinimumTurnDistance`、最短手势距离与移动采样间距，角度阈值不缩放。

方向识别按当前规则库逐笔画门控：只有规则在对应笔画位置配置了斜向方向时才按 8 方向量化，否则按 4 方向正交判定，避免把直线误判成相邻斜向；首段方向在 2×`EffectiveMove` 的暂定窗口内按“起点→当前点”的整体向量重新量化，达到稳定距离后才锁定并允许转向判定。多段手势中，若规则要求下一笔画为斜向，转向门槛降为 40°（`MinimumDiagonalTurnAngle`），正交转向仍使用原转向阈值，因此多段斜向规则可以命中；Relaxed 极端档的 `DirectionTolerance` 为 55°，会把 45° 变化视为同向，属于既有灵敏度边界，该档下多段 45° 斜向转向仍不会触发。

### 滚轮修饰

滚轮不是独立手势，而是按住手势键时叠加的修饰符：先用方向手势选中规则，再继续按住滚动滚轮，滚轮上/下与当前方向路径和鼠标键修饰集合一起精确匹配；方向为空 + 滚轮修饰表示按住直接滚动。滚轮事件按 120 的物理刻度累计，`ExecuteOnWheel = true` 时每格立即执行一次，`false` 时滚轮只用于选择规则、松开按键时执行一次。按住手势键滚动期间，连续规则执行动作不会结束轨迹和提示，提示会随滚轮方向切换并跟随轨迹末端。只有当前按键存在滚轮修饰规则时才参与规则匹配；按住手势键期间左/右/中键点击和滚轮一律被吞掉（与 WGestures 一致），不会传给目标应用，而暂停和录制期间输入仍照常传递。

### 性能约束

钩子回调、手势解析线程和 16ms 边缘轮询都属于延迟敏感路径，任何对"外部进程"的查询都可能被安全软件的自防卫机制拖慢。窗口所属进程的身份统一由 `WindowProcessCache` 提供（1 秒短期缓存），底层用 `OpenProcess` + `QueryFullProcessImageNameW` 读取，不枚举模块也不访问 `Process.MainModule`。实测在卡巴斯基 UI 进程上，`MainModule` 单次约 700ms，而 `QueryFullProcessImageNameW` 约 0.15ms；钩子回调超过 10ms 或进程查询超过 50ms 都会写入应用日志以便发现回归。

为避免同类问题影响输入链，手势捕获门控和边缘操作轮询都不在各自的触发线程上做查询：`GestureCaptureGate` 在后台线程按 32ms 发布"当前窗口是否禁止手势"的快照，hook 只读快照；`EdgeActionService` 的 16ms 轮询也运行在独立后台线程，UI 线程只接收已命中的动作。

### 提交与重放

手势跟踪期间，触发键和修饰键的按下/抬起事件都会被吞掉；方向手势的最短距离按轨迹各点到起点的最远距离（`MaxDistanceFromStart`）判断，未达阈值时不匹配或执行规则、也不显示规则名称预览，只显示方向箭头，松键后仅重放触发键对应的普通右键/中键单击，修饰键点击不补发，滚轮与录制分支不经过该提交门控。滚轮手势消费过滚轮后不再重放该单击，并在结束后约 300ms 内继续吞掉残留滚轮，避免快捷键触发后的滚动泄漏到目标程序（例如 Ctrl+滚轮缩放）。

普通方向动作在按钮抬起时执行，连续滚轮动作在每一格立即执行；达到最短手势距离后方向手势才提交并显示规则名称预览，匹配结果可在移动或滚动过程中由全虚拟桌面轨迹覆盖层显示。最终提示会无缝接续预览，按 `gestureHint` 独立的显示和淡出时长消失；覆盖层显式鼠标穿透，不阻挡底层应用操作。

### 覆盖层渲染

该覆盖层由 `MouseTrailForm` 承担分层窗口、原生缓冲区和画面提交，`MouseTrailRenderer` 负责路径与轨迹绘制，`GestureHintRenderer` 负责提示样式、布局和淡出状态，`LevelOsdRenderer` 负责音量/亮度 OSD 的图标、轨道、数值、布局和淡出状态。OSD 造型支持 `classic`、`expressive`、`fluent`、`minimal`、`segmented`（极简分段）与 `ring`（环形进度），其中后两种仅用于音量/亮度 OSD，手势提示配置为它们时回退到经典单行造型。各造型不绘制额外边框线或内高光，只在卡片外保留统一柔和阴影；阴影遵循 CSS `box-shadow` 语义，颜色由 `shadowColor` 控制（6 位 hex，默认 `#64646F`），不透明度由 `shadowOpacity` 控制（0–100，默认 20），偏移由 `shadowOffsetX` / `shadowOffsetY` 控制（-32–32 DIP，默认 0 / 7），模糊半径由 `shadowBlur` 控制（0–64 DIP，默认 29，0 为硬边），扩散由 `shadowSpread` 控制（0–32 DIP，默认 0）；不透明度为 0 或模糊与扩散均为 0 时无阴影。宿主按 DPI 换算为物理像素后，先在临时位图中按偏移与扩散绘制圆角矩形（alpha 为颜色 alpha 乘不透明度），对 alpha 做 3 次可分离盒式模糊，再排除卡片内部合成到覆盖层，并按阴影范围同步扩大离屏画布与脏矩形；默认参数对应 `rgba(100, 100, 111, 0.2) 0px 7px 29px 0px`，前端预览用同一组参数生成单条 CSS `box-shadow`。`uiSettings.levelOsd.shareConfig`（默认 `true`）开启时，亮度提示复用音量卡片的全部配置（包括位置偏移），仅保留亮度自身的 `accentColor`（默认 `#FFC828`）；关闭后恢复 `brightness` 卡片原有的独立配置，亮度数据在共享期间始终保留。旧配置读取时，若卡片含旧 `shadowSize` 且没有新阴影字段，旧默认（`#000000` / 8 / 8 或缺省）迁移为新默认，其余已自定义配置按扩散、模糊、20% 不透明度、0/7 偏移与旧颜色迁移；前端归一化采用相同规则。OSD 可通过 `hideIcon` / `hideText` 独立隐藏图标与文字（`segmented` 本无文字）：隐藏任一侧后剩余内容在内容区居中，进度条仍保留，classic / expressive / ring 保持原位置，fluent / minimal 移至卡片底部，两侧都隐藏时进度条单独居中。`LevelOsdRenderer` 的 Expressive 读数使用 `GenericTypographic` 派生格式测量和绘制，避免默认格式内边距裁掉个位数或多个字符。

覆盖层的全屏 DIB 缓冲按需创建：启动时只创建窗口句柄，不分配像素缓冲；首次手势开始时（或首次真正需要绘制/测量/显示时）才创建；覆盖层隐藏且连续约 60 秒无显示内容后释放，下次使用时再创建。因此空闲后首次手势会有数毫秒初始化开销，后台常驻内存不再随分辨率和显示器数量增长。

`LevelOsdOverlay` 会把来自手势、边缘操作和后台亮度队列的 OSD 请求投递回主 UI 线程；亮度队列判定目标屏不支持系统亮度调节时也经它通知主窗体复用 `MouseTrailForm.ShowGestureHint` 显示手势提示样式的失败提示。

各渲染器使用独立 alpha 和生命周期，避免一个提示淡出或隐藏时影响其他内容；它们复用同一覆盖窗口，避免独立提示窗的定位和显示时序问题。

## 规则作用域

规则可使用以下作用域：

- `global`：所有应用可用的默认规则。
- `category:<分类名>`：前台应用被归属到该分类时可用。
- `app:<进程名>`：仅当前台进程名匹配时可用。

同一鼠标键、修饰集合和手势模式存在多个匹配项时，程序规则优先于分类和全局规则。应用程序可按关联顺序归属多个分类，分类规则冲突时越靠前的分类优先级越高；应用程序归属由配置中的 `applications` 列表维护，使用前台进程名进行匹配。

## 动作与运行时界面

当前动作类型包括快捷键、窗口控制、音量控制、亮度控制、运行程序和扩展动作。

### 动作库与命令

动作命令集中保存在配置顶层的 `actions` 共享动作库中，手势规则和边缘操作通过 `actionId` 引用，内嵌 `action` 只作为旧版本兼容镜像。

`GestureActionLibrary` 在加载、保存、导入和 WebDAV 恢复时把缺少引用的内嵌动作按“名称 + 命令内容”提升为 `act_` 前缀的库条目，再用库中命令刷新镜像；引用存在时以库为准，引用断裂时回退内嵌动作并自动修复 `actionId`，没有按键、路径或操作的未配置动作不会进入动作库。配置界面的“动作库”页可以集中编辑动作，并查看每个动作被哪些规则或边缘操作引用（引用位置）；仍被引用的动作不能直接删除，修改命令会同步到全部引用。

动作库条目的名称留空时，前端在编辑或输入框失焦保存时自动写入该动作的默认名称（扩展动作优先取扩展快照的 `displayName`）；后端 `GestureActionLibrary.Normalize` 不做旧配置迁移，旧数据中的空名称保持原样。手势规则与边缘操作的显示名称统一按“用户自定义名称（`actionName`）→ 所引用动作库条目名称 → 动作命令默认名”三级解析（后端 `GestureActionNameContext`、前端 `getActionDisplayName`）；`actionName` 只保存用户显式输入的名称，留空时引用跟随动作库改名与命令变化，不再写入手势助记符或边缘触发描述。动作默认名在前后端保持一致：`快捷键：<按键>`（无按键为 `快捷键`）、`窗口：最大化/还原` / `窗口：置顶/取消置顶` / `窗口：最小化` / `窗口：关闭窗口`（其余 `窗口控制`）、`静音`、`音量±N`、`亮度±N`、程序文件名（缺失为 `打开文件或程序`）；扩展动作优先取扩展动作的 `displayName`，缺失时回退 `扩展: <extensionId>/<actionId>`，两者都缺失时为 `扩展动作`。扩展重载、安装、更新、卸载成功或配置应用后刷新名称上下文并重建规则与 `GestureMatcher`。动作库弹窗与手势、边缘弹窗一致：关闭弹窗或输入框失焦时自动保存（动作库页直接写盘，手势/边缘内嵌新建动作加入动作库并写回当前绑定），不再提供取消/保存按钮。

### 边缘操作与边缘点击

边缘操作独立于手势规则，可配置触发角、摩擦边、边缘滚轮和边缘点击。边缘点击按每条动作配置的鼠标键（左/中/右）在屏幕四边热区触发，感应宽度由 `uiSettings.appBehavior.edgeClickThickness` 控制（1–16 物理像素，默认 5），几何命中与角落排除由 `EdgeHitTester` 计算；它不走 16ms 的 `EdgeActionService` 轮询，而是由 `GestureService` 在输入钩子路径中处理：左键先交给 `GestureInputCapture` 判断是否作为手势修饰，未命中且落在边缘热区时吞掉按下与抬起，松键位移不超过 6px 才执行该边的左键动作；右/中键沿用已有手势会话，小位移松键分支在 6px 内改执行边缘点击，否则照常重放原生点击。

边缘点击复用边缘操作的分组排除、全屏禁用、录制暂停和休眠恢复抑制门控，但遵循排除项的 `disableEdgeActions` 开关。按下时（右/中键在会话起始且仍处于热区时）由 `GestureService` 通过 `EdgeClickHintShown` 请求与手势共用的动作名称提示，命中完成和移动/取消时分别发出 `EdgeClickHintCompleted` / `EdgeClickHintCleared`；提示的显示由全局 `edgeClickHintEnabled` 与每条动作的 `hintEnabled` 三态（跟随全局 / 始终显示 / 不显示）共同决定，并受 `gestureHint.enabled` 约束。

### 快捷键与运行程序

快捷键通过 `SendInput` 注入，注入失败时会先补发全量抬键避免修饰键卡住，再短暂重试；仍失败则记录按键、成功事件数和 Win32 错误码。

运行程序动作在后台队列启动或打开所选文件：`.exe`/`.com` 直接启动，其他类型（文档、快捷方式、批处理、脚本）交给 Shell 用默认关联程序打开，参数按配置顺序传入，不等待退出也不主动提权。

### 窗口目标与系统唤醒

窗口控制和手势前置激活只作用于真正的应用窗口：桌面、任务栏、任务视图、Alt+Tab 切换器、开始菜单、搜索、Shell 弹层、隐藏窗口和被 DWM 遮蔽的窗口都会跳过。这些窗口不属于用户应用，向任务视图/Alt+Tab 这类 Shell UI 窗口发送“最小化”或“关闭窗口”会让 explorer.exe 在 `Windows.UI.Xaml.dll` 中崩溃并重启整个 Shell，表现为系统卡死。

边缘轮询只接受 `GetCursorPos` 成功返回的光标位置，并在系统唤醒后短暂忽略采样——唤醒过渡期间该调用会失败，而 WinForms 的 `Cursor.Position` 会静默返回 `(0, 0)`，正好命中左上角触发角。

### 原生界面与配置

原生侧还提供轨迹线、手势提示、音量/亮度 OSD，以及全屏禁用、应用排除、暂停和托盘驻留。各项显示行为由 `uiSettings` 配置控制。

配置界面的侧栏有固定展开、仅图标（rail，72px）和收起后悬浮展开三种形态，由 `uiSettings.sidebar.collapsed` / `iconOnly` 控制；`uiSettings.sidebar.width`（200–420，默认 256）是固定展开态的持久化宽度，可拖拽侧栏右边缘或在设置页调节，仅固定展开态可拖拽。展开与 rail 之间平滑过渡宽度并淡出/淡入文字、分组正文与页脚图标；收起时宽度收缩并轻位移淡出，收起后的边缘悬浮展开与退出分别使用加速/减速曲线，拖拽调宽时禁用宽度过渡。rail 下悬停分组图标（延迟由 `uiSettings.sidebar.railHoverDelay` 控制，0–3000ms，默认 500ms，0 为立即弹出）或点击分组图标不再浮出整条侧栏，而是在图标右侧弹出独立的 `SidebarRailPopover` 气泡（悬停打开时移出图标与气泡后自动关闭，点击打开时保留原行为），气泡内容复用四个共享分组正文组件（`Sidebar*GroupBody`），支持搜索、新增、重命名与删除，点击外部、Escape、路由变更或离开侧栏/气泡后关闭；气泡从锚点方向缩放淡入，退出更快。rail 下底部页脚隐藏「帮助」与「主题切换」两个低频按钮（展开侧栏后恢复，`Ctrl+K` 仍可打开搜索），仅保留「搜索」和侧栏模式切换按钮竖向排列。底部侧栏模式切换按钮按「完整展开 → 仅图标 → 悬浮展开 → 完整展开」三态循环，图标与提示文案随当前模式切换：完整展开显示 `panel-left-contract`（「切换到仅图标」），仅图标显示 `panel-left`（「切换到悬浮展开」），悬浮展开显示 `panel-left-expand`（「切换为完整展开」）。页面切换统一使用柔和短位移（Shared axis）过渡：由 `App.vue` 外层路由视图按实际路由路径作为过渡 key（覆盖全部页面、嵌套子页与动态参数，query/hash 变化不触发），通过 `<Transition mode="out-in">` 串行执行，旧页向左轻移 `16px` 并淡出（`--md-sys-motion-duration-route-exit` 160ms、`emphasized-accelerate`），新页从右侧 `16px` 滑入到位并淡入（`--md-sys-motion-duration-route` 260ms、`emphasized-decelerate`），位移由 `--md-sys-motion-route-offset` 控制，遵守 `prefers-reduced-motion`；`NestedRouteView` 仅负责嵌套路由承载。

### 轨迹录制与预览

录制手势时，`GestureRecordingCompletedEventArgs` 已带有完整采样轨迹 `Path`，`GestureFeedbackCoordinator` 通过 `GestureTrajectory.Normalize` 将屏幕坐标按包围盒较长边等比缩放并居中到 1000×1000 SVG 画布（四周留白 70、X/Y 同一缩放系数、Y 轴不翻转，超过 512 点时等距抽样并保留首尾），随 `gesture-recorded` 消息的 `trajectory` 字段发给前端。

规则配置新增可选 `trajectory`（`[[x,y], ...]` 整数点数组，坐标 0..1000）；`GestureConfigNormalizer` 过滤非法项、夹紧坐标、合并连续重复点，有效点少于 2 个时置空并在序列化时省略该字段，旧配置缺失该字段保持兼容。轨迹仅用于配置界面的预览展示，不参与手势识别、规则匹配或动作执行，也不保存时间戳与时长字段。

Web 手势列表最左侧显示 SVG 轨迹缩略图：有录制轨迹的规则按真实点数组绘制；没有轨迹的旧规则按方向 `pattern` 生成等长示意折线兜底；纯滚轮规则显示占位。缩略图颜色、透明度与粗细直接读取 `uiSettings.mouseTrail` 的未激活样式，鼠标悬停或键盘聚焦时切换为激活样式并描边播放一次；点击缩略图打开全屏预览弹窗，可重播，样式取激活项（全屏线宽按比例放大）。描边全程匀速线性，时长由轨迹在 viewBox 中的折线总长按 `clamp(长度 / 1200 × 1000, 400, 1600)` 毫秒计算；系统开启“减少动态效果”时禁用动画并直接显示完整轨迹。

## 扩展

扩展动作插件机制允许在宿主进程内加载第三方动作。

### 目录与生命周期

扩展目录由 `AppPaths.ExtensionsDirectory` 决定：普通模式为 `%AppData%\WuGesture\extensions\<id>\`，便携模式为 `<程序目录>\extensions\<id>\`。切换便携模式时，`PortableMode` 在同一个可回滚事务中迁移 `wugesture.settings.json` 和 `extensions` 目录：两者都复制并校验通过后才移除源，目标已有的其他扩展保留，同名的源扩展覆盖目标；任一步失败会把设置与扩展一起恢复到切换前的位置。宿主在配置加载完成之后、手势与边缘服务启动之前初始化 `ExtensionManager`（`MainForm.InitializeExtensions`），并挂到静态入口 `ExtensionRuntime.Manager`；退出时 `DisposeGestureServices` 先停止手势/边缘服务，再释放管理器（`ExtensionManager.Dispose`）并置空入口。目录不存在时得到空扩展列表，不创建目录、不加载任何程序集。

任务栏隐藏状态持久化：`uiSettings.extensions.taskbarHidden`（默认 `false`＝显示）记录用户对任务栏控制扩展的目标状态。用户通过手势、边缘操作或扩展页手动执行 `wugesture.taskbar-control/hide` 成功后，宿主 `MainForm.OnExtensionActionExecuted`（由 `ExtensionRuntime.ActionExecuted` 通知）把状态写为 `true` 并保存配置；执行 `show` 成功后写为 `false`（前端不读写该字段，保存 `save-rules` 时 `ConfigurationCoordinator` 沿用宿主当前值）。应用启动、扩展加载完成后，`MainForm.ScheduleStartupExtensionActions` 在状态为 `true` 时用后台任务调用 `ExtensionStartupActions.TryApplyStartupTaskbarState` 执行一次 `hide`，不依赖新增 SDK 钩子；扩展未安装、被禁用、未加载或不含该动作时跳过并记录日志，动作失败只记录日志，不阻塞启动也不弹窗。该启动动作只在应用启动流程触发一次，保存配置、重载扩展与单实例唤醒不会重复执行；退出时 `DisposeExtensions` 会在释放管理器前短暂等待该后台任务结束，再执行 `show` 恢复任务栏显示（不改写持久化状态），避免与插件 `Dispose` 并发。禁用或卸载该扩展时（设置页切换、配置保存/重载导致禁用、卸载确认后）也会在执行禁用/卸载前调用 `show` 恢复显示并记录日志。当前无独立开关。

### 加载与校验

加载流程：

1. 扫描扩展目录下的子目录，逐个解析并校验 `extension.json`：`schemaVersion=1`，必填 `id`、`name`、`version`、`entryAssembly`、`entryType`、`apiVersion`、`minHostVersion`、`license`，可选 `author`、`description`、`homepage`、`keywords`；`id` 必须匹配 `^[a-z0-9][a-z0-9.-]{1,63}$` 且与所在文件夹名一致，重复 `id` 只保留排序后的第一个；`keywords` 为可选字符串数组，规范化后最多 8 个。
2. 未在 `uiSettings.extensions.disabled` 中的扩展进入独立的可回收 `AssemblyLoadContext`（`ExtensionLoader`），其中 `WuGesture.Extensibility` 程序集始终回落到默认加载上下文以保证契约类型恒等。
3. 按 `entryType` 查找实现 `IWuGestureExtension` 且有无参构造的类型并调用 `GetActions()`。

加载、实例化与 `GetActions()` 均包裹异常处理，失败只记录日志并释放上下文，不影响其他扩展或宿主。

### 状态与卸载

扩展状态包括 `loaded`、`disabled`、`manifestInvalid`、`apiUnsupported`、`hostTooOld`、`loadFailed`、`entryNotFound`、`initFailed`；启用状态持久化在 `uiSettings.extensions.disabled`（默认空列表表示全部启用，新安装的扩展默认启用）。

禁用、重载或退出时先调用插件实例的 `IDisposable.Dispose()`（`IAsyncDisposable` 同步等待上限 2 秒），再 `Unload()` 加载上下文，不强制 GC。任务栏等会改变系统状态的扩展必须由 `Dispose` 恢复，不依赖用户手动执行动作。

### 配置模型与执行入口

配置模型新增动作类型 `extension`（`GestureConfigContract.ActionTypes.Extension`）：`GestureActionConfig` 携带 `extensionId` 与 `extensionActionId`，运行时映射为 `ExtensionAction` 记录并进入动作库、手势与边缘操作的共享动作链路；扩展缺失、被禁用或加载失败时不清空或删除动作库条目，只在执行时报错。扩展动作名由动作库的 `name` 携带；条目标名为空时自动补全为该扩展动作的 `displayName`（缺失时回退 `扩展: <extensionId>/<actionId>`，两者都缺时 `扩展动作`），未自定义名称的规则与边缘引用按统一三级回退链解析。

执行入口有三条：

- 手势规则和边缘操作命中的动作经由 `ActionExecutor` 的 `ExtensionAction` 分支调用 `ExtensionRuntime.TryExecute`，传入目标窗口与动作发生时的光标坐标。
- 设置页手动执行通过 `invoke-extension-action`（`ExtensionCoordinator.InvokeExtensionAction`）在 UI 线程读取当前光标后投递到线程池，手动上下文固定 `TargetWindow = IntPtr.Zero`、`CursorX/CursorY` 为当前光标坐标，完成后切回 UI 线程回发 `extension-action-result`。

`ExtensionManager` 以单锁串行化加载、状态切换与 `Execute`；`Execute` 抛出的异常被捕获并转换为失败结果与日志，手势/边缘入口再走既有失败提示链路，手动入口用结果消息提示。当前三条入口均不注入 `ShowToast` 回调（始终为 `null`）；该字段已标注 `[Obsolete]` 并保留待 v2，`ExtensionApi.Version` 不变。

### WebView 协议

宿主导出与插件商店消息：

- 入站消息含 `get-extensions`、`set-extension-enabled`、`reload-extensions`、`open-extensions-folder { extensionId? }`、`invoke-extension-action`、`get-extension-catalog`、`install-extension`、`uninstall-extension { extensionId, confirmed }`、`update-extension`。
- 出站消息含 `extensions`（含 `keywords`、`directory`）、`extension-catalog`、`extension-action-result`、`extension-operation-result { operation: "install"|"uninstall"|"update"|"reload", extensionId, success, error, changed? }`（仅 `reload` 带 `changed`）。

设置页扩展按「已安装 / 扩展库」两个页签组织，支持启用/禁用、手动执行、详情查看、安装、更新、重载与二次确认卸载；没有独立的「启动时隐藏任务栏」开关，任务栏目标状态由用户执行隐藏/显示动作后自动持久化（见上文「任务栏隐藏状态持久化」）。工具栏与详情弹窗中的扩展目录路径按钮共用透明无边框样式，保留悬停下划线与键盘焦点环。

### 插件商店

插件商店由 `ExtensionStore` 负责索引拉取、包下载/校验/解压与更新事务：索引来自官方插件仓库最新已发布且含 `catalog.json` 的 Release 资产；下载包限定 `https://github.com/...`，校验 SHA256 与安全解压后校验包内清单的 `id`/`version` 与索引一致；更新按 `AppVersionComparer` 比较版本并备份/回滚，安装/更新成功后自动 `Reload()` 并推送最新列表，失败只推送操作结果。完整契约、字段校验、错误文案与插件侧约定见 `D:\Workspace\WuGesture-Shared\扩展系统协作.md`（本仓库不复制细则）。

### 许可与信任边界

宿主、契约 SDK `src/WuGesture.Extensibility/` 与插件仓库统一采用 AGPL-3.0-only；SDK 程序集随宿主发行包提供（`WuGesture/WuGesture.Extensibility.dll`，不单独发布包），插件仓库通过引用宿主 SDK 工程或发行 ZIP 内的 SDK 程序集编译，不复制宿主内部源码、不引用 `WuGesture.App`。

扩展以完全信任方式在宿主进程内运行，v1 没有进程外隔离或权限声明；扩展页固定提示仅安装可信来源的扩展。当前只开放动作贡献点，不开放触发器、设置页、托盘图标或独立窗口。

## 自动更新

### 检查周期

`UpdateCoordinator` 在进程启动后延迟 2 秒检查一次发行版，之后每 24 小时再自动检查一次（`uiSettings.update.checkForUpdates` 可关闭）。首次检查结束后才开始计算 24 小时周期；每次触发前都会重新读取该设置，关闭时跳过当次检查但仍保留后续周期，运行中重新开启无需重启即可在下一周期生效。检查进行中或正在应用更新时会跳过当次自动触发，不排队补检也不提示；检查失败不会短周期重试，而是等待下一个 24 小时周期；`Dispose()` 会取消并释放定时循环使用的 `CancellationTokenSource`。

### 后台通知

后台自动检查发现新版本且配置窗口隐藏或最小化（无法直接弹窗）时，若 `uiSettings.update.notifyOnUpdateAvailable` 开启（默认开启），会通过系统托盘通知提醒一次：同一版本每个进程只提醒一次，用户已在窗口内看过提示的版本不再重复通知；点击通知会恢复配置窗口、切到“关于&更新”页并弹出更新详情弹窗；未点击时仍保留原有的“打开配置窗口后补发提示”的兜底。

### 下载与校验

检查会查询 Gitee 和 GitHub，按版本号取较高者：两个源都会查询并取最高版本，任一源落后或缺少发行版都不会导致回退安装；开始下载前还会再校验一次更新包版本。

`UpdateService` 负责解析 Release API、挑选 `WuGesture-v<版本>-windows-x64.zip`、下载到 `%LocalAppData%\WuGesture\updates`，并从发行说明里的 `SHA256 (<ZIP 文件名>): <哈希>` 行读取期望哈希校验完整性（不需要额外下载校验文件；缺少哈希、哈希不匹配或校验过程出错都会中止更新并删除已下载的包），然后解压并检查 `WuGesture.exe` 与 `Web\index.html`。

### 替换与重启

真正的替换发生在应用退出之后：宿主把内置的 `apply-update.ps1` 和路径参数交给独立的 PowerShell 进程，由它等待当前进程结束、备份安装目录、移入新版本并重启；安装目录不可写时通过 UAC 启动该脚本。便携模式的安装目录在替换前会把 `wugesture.settings.json` 与 `extensions` 目录一起暂存到 `%LocalAppData%\WuGesture\portable-update-stash\`，新版本就位后校验恢复，失败或异常中断时由脚本回滚或下次启动的 `PortableUpdateStash` 兜底恢复，因此便携设置和已安装扩展不会随旧安装目录的清理丢失。替换成功后的重启会附加 `--updated` 参数，新版本据此强制显示配置窗口，并在 Web 界面完成首次 `get-status` 后发送 `update-completed`，前端提示更新成功并切到“关于&更新”页；失败回滚时沿用原参数、不带 `--updated`。应用内更新只替换完整发行包，不做逐文件差异更新，避免 DLL 与前端资源版本混用。

## WebView2 集成

### 前端构建与加载

前端工程位于 `src/WuGesture.App/Web`。桌面工程会在构建时调用 `pnpm exec vite build --outDir <宿主输出目录>/Web`；Vite 先清空最终输出目录，因此构建结果直接位于宿主的 `Web`，不会覆盖前端源码。普通构建使用 `OutputPath/Web`，`dotnet publish -o` 使用实际 `PublishDir/Web`，再经由 WebView2 虚拟主机 `https://appassets.wugesture.invalid/` 加载。该步骤是增量的：MSBuild 以 `Web` 源码为 `Inputs`、宿主 `Web\index.html` 为 `Outputs`，源文件都不比输出新时整段 `vite build` 会被跳过；Vite 对资源名做哈希，任何真实前端改动都会重写 `index.html`。

### 浏览器 profile 与进程

WebView2 的浏览器 profile 固定在 `%LocalAppData%\WuGesture\WebView2`，不放在安装目录旁边，因此安装到只读目录或清空输出目录都不会影响配置界面。宿主使用显式 `CoreWebView2Environment`，配置窗口隐藏到托盘时释放控件，并在浏览器进程没有自行退出时将其回收；`ready` / `disposed` 日志会带上浏览器进程号，便于确认后台是否真的不再持有 Chromium 进程。需要保留配置界面时，宿主会挂起浏览器：WinForms 的 `WebView2` 包装器没有公开 controller 属性，而父窗口隐藏后不会触发控件的 `OnVisibleChanged`，所以 `WebViewHost` 通过反射读取 SDK 的私有 `_coreWebView2Controller` 字段来切换 `IsVisible`；字段名由 `WebViewHostReflectionGuardTests` 守护，SDK 升级改名时测试会立即失败，运行时找不到字段则退化为隐藏期间保持宿主存活。若 SDK 后续公开 controller，应移除这段反射。

### 窗口、DPI 与状态保存

宿主进程按 Per-Monitor V2 声明 DPI 感知（csproj 的 `ApplicationHighDpiMode`，在 `ApplicationConfiguration.Initialize()` 中生效），运行时修改显示缩放会收到 `WM_DPICHANGED` 并驱动自绘标题栏、最小窗口尺寸和全屏覆盖层重建；如果退回 SystemAware，整个窗口只会被 DWM 位图拉伸，缩放变化后配置窗口和鼠标轨迹覆盖层都会错位。

配置窗口恢复时不使用 `Opacity` 淡入：透明度会让窗口带上 `WS_EX_LAYERED`，而 WebView2 不支持在分层窗口中托管。恢复路径改为先显示普通窗口、用主题色内容面板占位，WebView2 就绪后再置顶；任务栏按钮只在窗口仍隐藏且 WebView2 已释放时补回，因为修改 `ShowInTaskbar` 会重建窗口句柄。

窗口位置尺寸与最大化状态保存在 `wugesture.settings.json` 的 `windowState`，已保存的最大化只在首次真正显示配置窗口（普通启动或后台启动后首次从托盘打开）时应用一次，之后托盘恢复和单实例唤醒不再强制改变窗口状态。只有在当前实例真正显示过配置窗口、且窗口不处于最小化状态时，退出、隐藏到托盘或最小化到任务栏才会写回 `windowState`：提权中转进程、启动失败或始终停留在托盘的实例保留上次真实退出保存的位置与最大化状态，从托盘直接退出也不会用最小化状态覆盖此前保存的布局。

### 前端协作与焦点

前端页面、组件、路由、状态模块与 WebView 消息细节见 [前端项目地图](../src/WuGesture.App/Web/PROJECT_STRUCTURE.md)。桌面端模块和配置契约见 [项目结构](../PROJECT_STRUCTURE.md)。

配置界面启动后，`useStartupFocusGuard` 会在用户交互前抑制 WebView2 对文档首个可聚焦元素的自动聚焦；`BaseDialog` 打开时默认聚焦面板容器本身而非首个按钮，面板自身不绘制焦点环，用户点击或按键后恢复正常焦点显示与悬停提示气泡。
