# UI 后续优化计划

> 创建日期：2026-12-16
> 范围：配置界面（WebView）与宿主自绘浮层的后续 UI 优化，接续 `docs/design/md3-redesign-plan.md`。
> 基线：默认风格「MD3 经典」与可选风格「Expressive 胶囊」「Fluent 轻量」已完成，界面风格注册表与 `--wg-*` 语义变量层已就绪。
> 实施顺序（2026-12-16 调整）：用户确认把第 7 项提前到第 4 项之前，本次一并实现 Fluent 浮层造型；各项编号保持不变，最终顺序为 **1 → 2 → 3 → 7 → 4 → 5 → 6 → 8/9**。**UI 重构部分（第 1、2、3、7、4 项）已全部完成**，第 5 项亮度 Bug 与第 6、11、14 项也已完成；第 9 项便携模式已按确认方案完成（后续调整为单文件 `wugesture.settings.json` 直接放在 exe 根目录、配置与窗口状态合并存储、设置页精简、更新经 `LocalAppData` stash 暂存与启动兜底恢复）；#13 全屏外观编辑器第一期、第二期及 2026-12-17 追加优化（设置页去掉外层外观主题、#12 改为 classic 纵向行间距、Fluent 显式造型支持自定义颜色、OSD 文字/图标缩放）与最终定制（音量/亮度/手势提示三对象完全独立配置、每行「重置」按钮取代自动尺寸开关与全局恢复默认、测试按钮移入编辑器底部并新增手势提示预览消息、缩放范围放宽 25–400% 且渲染侧安全收敛）均已完成；#15 图标风格「默认」选项也已完成（2026-12-17），新增待办清零，所有计划内待办均已完成（仅 #8 与「其它低优先遗留」搁置），见下表与对应小节。
> 实施顺序与决策（2026-12-17 确认）：#14、#10、#9 均已完成；#10 按用户最新确认实现为「未匹配手势时提示弹窗显示方向箭头」（轨迹线保持未匹配松手立即消失、无配置开关）；原 #12「调整 MD3 经典风格下音量/亮度提示的中间空隙」**已并入 #13 全屏外观编辑器**，作为「可调节中间横向间隙」子项，不单独排期，默认 classic 宽度暂不变更。原计划内待办均已清零：**#13** 第一期、第二期与追加优化均已完成并验证（#12 按用户最新澄清重做为 classic 顶部内容行与底部进度条之间的纵向行间距 `classicRowGap`；显式 fluent 不再强制取主题色板并可自定义颜色；`levelOsd` 拆为 `enabled` + `volume`/`brightness` 两套完整卡片配置并与手势提示三对象独立编辑（旧扁平字段一次性迁移到本机配置后已删除兼容代码）；编辑器每行「重置」取代自动尺寸开关与全局恢复默认；测试按钮移入编辑器底部并新增 `preview-gesture-hint`；`textScale`/`iconScale` 放宽到 25–400%、渲染侧收敛到 150%）；计划中泛称的其它「内外边距/元素间距」参数未包含，编辑器已预留扩展位。**#15 已完成（2026-12-17）**：图标风格新增「默认」选项（默认空心、导航/列表选中项实心）并设为 `appearance.iconVariant` 默认值，保留「跟随界面风格（auto）」「线性」「填充」，前后端配置/契约/测试与文档同步，见第 15 节；**新增待办 #16（2026-12-17）**：手势提示弹窗内容上限约 10 → 最大 20，超过 20 时后续加菜单将弹窗内容替换为用户设置的随机数组中的一项（示例短语「你是故意找碴是不是？」「你干嘛~哈哈~哎哟~」），待细化实施，见第 16 节；#8 与「其它低优先遗留」已搁置；各项方案决策见对应小节。

## 优先级总览

| 顺序 | 事项 | 优先级 | 状态 | 说明 |
| --- | --- | --- | --- | --- |
| 1 | 弹窗与选择器浮层主题化 | P1 | 已完成 | 已提交 `4c0d9b2` |
| 2 | 外部音量/亮度 OSD 与手势提示浮层样式与定位 | P1 | 已完成 | 默认跟随界面风格、可自定义外观、全屏拖拽定位；2a（外观/主题/偏移）与 2b（拖拽定位）均已实施 |
| 3 | 内部配置项菜单结构调整 | P1 | 已完成 | 侧栏设置改为「外观&提示」「手势&行为」两个手风琴分组 + 「备份&恢复」「关于&更新」单页入口；更新设置迁入关于&更新，配置与 WebDAV 合并为备份&恢复并做旧路由重定向 |
| 4 | UI 图标风格：增加填充（filled）图标 | P1 | 已完成 | 引入 Fluent UI System Icons（MIT）47 个图标 × Regular/Filled 两套；默认 `auto` 随界面风格联动（default 线性，expressive / fluent 填充），「主题&外观 > 图标风格」可手动切换为线性或填充并持久化（`appearance.iconVariant`），`AppIcon.variant` 可显式覆盖；UI 重构最后一项已完成 |
| 5 | Bug：亮度调节只能调整系统亮度上限内的值 | P2 | 已完成 | 根因是 Gamma 相对压暗 + 固定主屏 + 未校验写入 + 进程内缓存失真；已移除 Gamma，按手势所在屏探测 DDC/CI 读写与内置屏 WMI，回读真实值，不支持时用手势提示样式提示；另在「音量&亮度提示」页新增「亮度调节检测」卡片，见第 5 节 |
| 6 | Bug：CustomSelect 下拉按 Esc 会冒泡关闭父弹窗 | P2 | 已完成 | 下拉展开时 Esc 只关闭下拉自身并阻止继续冒泡，外层弹窗不受影响；下拉关闭后按 Esc 仍可关闭父弹窗，见第 6 节 |
| 7 | Fluent 界面风格（静态 Fluent + Fluent 浮层造型；真 Mica 可选） | P2 | 已完成 | 已提前到第 4 项之前实施：静态 Fluent 风格 + Fluent 浮层造型；真 Mica 保留为可选后续，见第 7 节 |
| 8 | 界面密度选项（宽松 / 默认 / 紧凑） | 非优先 | 搁置 | 用户 2026-12-17 确认搁置，不排期；原技术方向保留备查，见第 8 节 |
| 9 | 便携模式 | P2 | 已完成 | 单文件 `wugesture.settings.json`（配置 + 窗口状态）直接放在 `<exeDir>\`，按该文件存在判定（迁移标记优先）；设置页仅保留「启用便携模式」开关与可点击的当前配置目录路径；旧 `gestures.json` 简单改名、旧 `window-state.json` 不迁移；便携模式支持应用内更新，更新期间把配置暂存到 `%LocalAppData%\WuGesture\portable-update-stash\`，替换前后与回滚/启动早期兜底恢复；互斥/事件与 WebView2 profile 按配置目录派生；已实施并验证，见第 9 节 |
| 10 | 未匹配手势时提示弹窗显示方向箭头（原：保留轨迹开关） | P2 | 已完成 | 轨迹线保持未匹配松手立即消失、无配置开关；绘制中（普通方向手势，含粘滞修饰）未匹配任何规则时提示弹窗只显示方向箭头（↑ ↗ → ↘ ↓ ↙ ← ↖，随方向变化更新，同方向不重复重绘，不高亮轨迹），命中规则后恢复规则名 + 手势路径；未匹配松手提示与轨迹同一帧立即消失，命中规则提示仍按原逻辑停留/淡出；手势提示总开关关闭时不显示，录制态不显示，边缘/滚动/OSD 不受影响；已实施并验证，见第 10 节 |
| 11 | Bug：启动时显示配置窗口出现闪烁 | P2 | 已完成 | 修复 `Application.Run` 首帧过早显示主窗口：启动时拦截首次显示并保持窗口隐藏，等 WebView 页面 `ui-ready`（超时兜底）后复用托盘恢复路径显示窗口，背景启动不变；新增 `StartupWindowPolicy` 单测，见第 11 节 |
| 12 | 调整 MD3 经典风格下音量/亮度提示的中间空隙 | P2 | 已完成（并入 #13，第二期按澄清重做） | 用户澄清为 classic 顶部内容行（图标+标签+读数）与底部进度条行之间的纵向行间距：`levelOsd.classicRowGap`（默认 24 DIP，范围 0–48，按卡片高度动态收敛并保留底边距，仅 classic 含 follow→classic 生效；原横向 `classicMiddleGap` 已移除）；默认 classic 宽度仍为 260 DIP，见第 12 节 |
| 13 | 浮层外观与尺寸自定义：全屏外观编辑器（原：浮层尺寸自定义） | P2 | 已完成（含 2026-12-17 追加优化与最终定制） | 全屏模态覆盖层，**音量提示 / 亮度提示 / 手势提示三者完全独立编辑**：`levelOsd` 保留 `enabled`，拆分为 `volume` / `brightness` 两套完整卡片配置（各自 accentColor/offset/外观/内容/缩放），`gestureHint` 独立；设置页仅保留启用、双预览、定位偏移与「自定义外观…」入口（无外层外观主题/测试按钮）；编辑器以每行「重置」按钮取代自动尺寸开关与全局恢复默认，手动改宽高自动转手动尺寸；底部含测试音量/亮度/手势提示三个按钮（新增 `preview-gesture-hint`）与取消/保存；`textScale`/`iconScale` 范围 25–400%（渲染/预览实际生效收敛到 25–150%，expressive 圆形再按空间收敛）；用户本机旧配置已一次性备份迁移，代码不保留旧字段兼容分支；详见第 12、13 节 |
| 14 | 启动动画图标居中问题 | P2 | 已完成 | 启动窗口固定在目标屏物理 `Bounds` 中心并按目标屏 DPI 缩放，不受主窗口位置/尺寸与工作区影响；抽取 `BootSplashPlacement` 纯计算并补单测，见第 14 节 |
| 15 | 图标风格新增「默认」选项（默认空心、选中实心） | P2 | 已完成 | 新增 `default`「默认」并设为 `appearance.iconVariant` 默认值：未选中/普通图标空心线性，导航/列表当前选中项实心填充；保留「跟随界面风格（auto）」「线性」「填充」；`AppIcon` 新增 `selected`，覆盖侧栏导航与选择器/选项选中项，前后端配置/契约/测试同步，见第 15 节 |
| 16 | 手势提示弹窗内容上限提高与超长随机内容替换 | P2 | 待办 | 弹窗内容上限约 10 → 最大 20；超过 20 时后续加菜单/配置项，将弹窗内容替换为用户设置的随机数组中的一项（示例短语见第 16 节）；实施前需确认“10”的限制来源与随机菜单细节，见第 16 节 |

## 1. 弹窗与选择器浮层主题化（P1）

- 背景：此前通用层已经统一输入框、按钮与弹窗圆角/间距，但弹窗内部仍是旧 MD3 的 1px 边框与装饰线，且 Expressive 下几乎没有专属调整。
- 方案（已确认）：
  - 默认「MD3 经典」：弹窗去 1px 边框（`--wg-dialog-border-width: 0`），保留 28px 圆角 + level3 阴影；内部区块用 `surface-container` / `surface-container-low` 色块（16px 圆角、无描边）替代边框与分隔线。
  - Expressive 胶囊：弹窗圆角 32px，内边距/间距略放大；内部区块 16px 圆角，选项/列表行按 16px 圆角磁贴处理。
  - 列表/选项行：默认风格无分割线、连续行、hover 实色；Expressive 为磁贴行；选中/禁用/键盘高亮状态需可辨。
  - 输入框/下拉/开关保留描边与 40/8 规格；按钮保持无边框、hover 淡色。
  - 覆盖范围：ConfirmDialog、HelpDialog、QuickSearchDialog、UpdateDialog、WelcomeDialog、GestureRuleDialog 及 rule-dialog 字段、ActionDialog / ActionCreateDialog / ActionPickerDialog / ActionUsageDialog、EdgeActionDialog、ScopeCreateDialog、ProgramPickerDialog、PickerShell、AppGlobalDialogs，以及 CustomSelect 下拉、HoverBubble 等浮层。
- 约束：不改业务逻辑、焦点陷阱、键盘操作与文案；不碰 C#。

## 2. 外部音量/亮度 OSD 与手势提示浮层样式与定位（P1）

- 对象：宿主 C# 自绘浮层 `Overlay/LevelOsdRenderer.cs`（音量/亮度条）与 `Overlay/GestureHintRenderer.cs`（手势提示），设置入口为「设置 > 外观&提示 > 音量&亮度提示」「设置 > 外观&提示 > 手势提示」。
- 外观方案（已确认方向）：
  - 默认**跟随界面风格**：切换界面风格时浮层自动跟随。三套已实现的对应关系：MD3 经典 → 横向 tonal 卡（圆角 20、细进度条、图标 + 标签 + 右侧读数；手势提示为 16px 圆角纯文字卡）；Expressive 胶囊 → 圆润卡（圆角 32、圆形图标底 + 大号读数 + 粗进度条；手势提示为 32px 圆角卡 + 手势路径徽章）；Fluent 轻量 → 紧凑横排卡（圆角 8、2–3px 细强调色进度条、低对比表面；手势提示为 8px 圆角轻量卡，路径为标题后的次级色小字），见第 7 节。
  - **允许手动自定义**：OSD 与手势提示默认跟随界面风格，但用户可在各自设置中手动覆盖外观主题（跟随界面风格 / MD3 经典 / Expressive 胶囊 / Fluent 轻量 / 极简胶囊）并自定义颜色，便于只取主题的某一部分。Fluent 造型（含显式选择）与跟随主题一样优先取用界面主题色板，无主题色板时回退自定义颜色。
  - 方案三「极简胶囊」保留为可单独选择的自定义外观样式，不参与默认跟随。
  - 所有造型无描边、用主题表面色；保留现有时长、淡出、宽高、开关等行为与配置项。
- 定位方案（亮度和音量 OSD 与手势提示统一）：
  - 去掉九宫格/位置枚举（OSD 现有 `position` 枚举与手势提示 `bottomOffsetPercent` 均移除）；每个浮层位置改为以屏幕工作区中心为原点的 `offsetX / offsetY`（默认 0,0 = 居中）。
  - **亮度 OSD、音量 OSD、手势提示三者位置各自独立可自定义**（各自 X/Y + 「居中重置」）。
  - 支持「在屏幕中定位」全屏拖拽预览：复用现有透明覆盖层/手势绘制层（`MouseTrailForm` + `LayeredOverlaySurface`），在真实桌面上显示浮层预览并按住拖动，实时回写 X/Y，松手保存，Esc/完成退出；拖动限制在工作区内，非定位模式保持点击穿透。
  - 旧配置处理（用户决定）：不做旧位置换算，旧 `position`/`offsetX`/`offsetY`/`bottomOffsetPercent` 读到后直接丢弃、不写回，旧配置偏移默认 0（居中）；仅保留旧默认圆角（0 跟随预设）与旧 OSD 尺寸自动判定。
  - 配色来源：默认自动跟随主题色板（Web 端把浅/深关键颜色随 `appearance` 持久化给宿主，C# 据此绘制，深浅色自动切换）；自定义外观主题时可覆盖颜色。
- 与界面密度无关，不受密度档位影响。
- 实施拆分：2a 配置/模型、渲染样式与主题跟随、设置页外观与 X/Y（已完成）；2b 全屏拖拽定位交互与预览消息（已完成）。
- 2b 实施说明（2026-12-16）：设置页在音量/亮度/手势提示的偏移卡片提供「在屏幕中定位」，经 `start-overlay-positioning` / `stop-overlay-positioning` 启动和结束；宿主复用 `MouseTrailForm` + `LevelOsdRenderer` / `GestureHintRenderer` 的预览绘制，只让预览卡片接收鼠标（其余区域保持点击穿透），拖动限制在屏幕工作区并夹紧 ±2000，实时通过 `overlay-positioning`（`started/moved/ended/canceled`）回传偏移，松手由宿主 `ConfigurationCoordinator.SaveCurrent()` 落盘，Esc/右键/点击预览外/捕获丢失取消并还原；定位期间临时安装输入钩子，结束即卸载。

## 3. 内部配置项菜单结构调整（P1，已完成）

原现状（主侧栏）：
- 顶部固定：全局 / 动作库 / 排除项
- 作用域：分类（搜索 + 添加）、程序（搜索 + 添加）
- 边缘操作：触发角 / 摩擦边 / 边缘滚动 / 边缘点击
- 设置：外观 / 配置 / 轨迹线 / 手势提示 / 音量·亮度提示 / 手势灵敏度 / 应用行为 / 侧栏 / 更新 / WebDAV（10 项平铺）
- 关于

原问题：设置 10 项全部平铺偏长；「配置」命名不够明确；外观类项目分散在 5 个页面；行为、数据、更新混在一起。

最终方案（2026-12-16 已确认并实施，采用分组折叠思路）：
- 顶部固定（全局 / 动作库 / 排除项）、作用域分组（分类、程序）和边缘操作分组（触发角 / 摩擦边 / 边缘滚动 / 边缘点击）保持不变。
- 原平铺 10 项的「设置」分组替换为两个同级折叠分组（沿用现有 `sidebar-group` 视觉与 aria，默认折叠，路由落入组内时自动展开并高亮当前子项与分组标题；手风琴模式，展开一个分组时自动收起另一个）：
  1. **外观&提示**（图标 `sparkle`）：主题&外观（`/settings/theme`，原「外观」改名）、侧栏（`/settings/sidebar`）、轨迹线（`/settings/mouse-trail`）、手势提示（`/settings/gesture-hint`）、音量&亮度提示（`/settings/level-osd`，原「音量/亮度提示」改名）。
  2. **手势&行为**（图标 `gauge`）：手势灵敏度（`/settings/sensitivity`）、应用行为（`/settings/app-behavior`）。
- 设置区末尾依次为 **备份&恢复**（图标 `cloud`，`/settings/backup`，原「配置」+「WebDAV」合并）与 **关于&更新**（`/about`，原有文案保持不变）两个单页入口；折叠侧栏时 hover 提示同步新名称。
- 命名统一（`&` 只用于菜单/分组/页面标题/小节标题，正文说明句子不变）：手势提示卡片标题「底部提示窗」→「手势提示」；`SECTION_TITLES` 中 `mouse-trail`「鼠标轨迹」→「轨迹线」、`level-osd`「音量/亮度提示」→「音量&亮度提示」；主题页标题「外观」→「主题&外观」；关于页标题「关于」→「关于&更新」（`description` 保持「版本、更新源与应用信息」）；`ConfigManagement` 小节标题「备份与迁移」→「备份&迁移」（「恢复默认」不变）。
- 更新设置迁入「关于&更新」页：`UpdateSettings.vue` 的更新源与启动时自动检查控件改为可编辑，页面接入 `useUiSettingsDraft` 与配置持久化，保存语义与设置页一致；`AboutUpdatePanel` 删除只读的更新源/自动检查展示行与「更新源和自动检查可以在“设置 > 更新”中修改。」提示，保留版本号、检查更新按钮与状态/进度展示；删除侧栏「更新」入口与 `/settings/update` 路由，改为重定向到 `/about`。
- 「备份&恢复」单页合并：`/settings/backup` 在同一页展示本地备份（导出、导入、恢复默认）与 WebDAV 备份（地址、路径、账号、密码、测试连接、保存到 WebDAV、从 WebDAV 恢复），保留全部现有行为与确认弹窗，草稿 flush/discard 语义不变；旧 `/settings/config`、`/settings/webdav` 重定向到 `/settings/backup`；`/settings` 默认重定向仍为 `mouse-trail`。
- 同步更新侧栏/路由说明、结构文档（根 `PROJECT_STRUCTURE.md`、Web 子项目 `PROJECT_STRUCTURE.md`）、README 及相关测试（新增侧栏分组与设置路由重定向测试）。

## 4. UI 图标风格：增加填充（filled）图标（P1，已完成，UI 重构最后一项）

- 最终方案（2026-12-16 已确认并实施）：
  - **图标库**：Fluent UI System Icons（Microsoft，MIT License，24px 网格，Regular 线性 + Filled 填充成对）。资源位于 `src/WuGesture.App/Web/src/assets/fluent/regular/` 与 `filled/`，按图标键名各 47 个 SVG（实际键数为 47 个，覆盖 `appIcons.js` 原有全部键）；只把 Fluent 固定填充色替换为 `fill="currentColor"`，其余路径保持原样；同目录附 `LICENSE.md`（MIT 原文）与 `NOTICE.md`（来源、改动说明与完整图标对照/近似替换表）。旧 `assets/actions`、`category`、`gesture`、`navigation`、`window` 目录已删除，不再混用 Lucide 资源；OSD 的 C# 内嵌图标不受影响。
  - **覆盖范围**：全部 47 个图标键，每个键同时提供 `line` 与 `filled` 两套组件，注册表 `icons/appIcons.js` 导出 `appIcons[name] = { line, filled }`、`APP_ICON_NAMES`、`FALLBACK_APP_ICON`、`ICON_VARIANTS` 与 `getAppIcon(name, variant)`。
  - **切换方式（随界面风格联动 + 可手动切换）**：外观设置新增 `appearance.iconVariant`（默认 `auto`；`auto` 跟随界面风格，`line` 强制线性，`filled` 强制填充），在「设置 > 主题&外观 > 图标风格」提供「跟随界面风格（当前：线性/填充）」「线性」「填充」选项；`auto` 时 MD3 经典（`default`）→ Regular 线性，Expressive 胶囊（`expressive`）与 Fluent 轻量（`fluent`）→ Filled 填充，未知风格回落线性；手动选择 `line` / `filled` 后切换界面风格不改变图标变体，选回 `auto` 恢复联动。`theme/iconVariant.ts` 维护 `currentUiStyle` 与手动偏好响应式状态并导出纯函数 `resolveIconVariant(uiStyle, explicitVariant, preference)`，优先级为显式 `AppIcon variant` > 手动偏好（`line` / `filled`）> 按 `uiStyle` 映射（`auto`），另有 `UI_STYLE_ICON_VARIANTS` 映射表；`theme/applyUiStyle.ts` 在 `applyUiStyle` / `applyCachedUiStyle` 时只同步当前界面风格（不清除手动偏好），`useAppearanceTheme.ts` 监听 `appearance.iconVariant` 并在宿主配置到达时强制同步，`main.js` 首屏通过 `localStorage`（`wugesture.icon-variant.v1`）恢复上次手动偏好，`AppIcon` 读取响应式结果自动切换。
  - **配置链路**：`AppearanceUiSettings.IconVariant`（默认 `"auto"`）、`GestureConfigContract.IconVariants`（`Auto` / `Line` / `Filled`）、`GestureConfigNormalizer` 宽松归一化（去空白、忽略大小写，非法/空值回落 `auto`）、`WebViewRulesPayloadFactory` 的 appearance payload 下发 `iconVariant`；前端 `DEFAULT_UI_SETTINGS.appearance.iconVariant: 'auto'`、`utils/normalizers/appearance.js` 白名单归一化，契约快照 `uiContract.snapshot.json` 同步 `enums.iconVariants` 与 `uiDefaults.appearance.iconVariant`；「主题&外观」页切换后立即同步响应式偏好并经现有 `saveAppearance` 流程持久化。
  - **显式覆盖**：`AppIcon.vue` 新增 `variant` prop（`'auto' | 'line' | 'filled'`，默认 `'auto'`），显式传入 `line` / `filled` 时优先级最高（高于手动偏好与风格联动）；保留 `name`、`size`（默认 20）与 `aria-hidden="true"` 现有行为，未知图标名仍回退 `circle-dashed`（两套均存在）。全部现有调用点零改动自动跟随（`IconActionButton`、侧栏、设置分组、分类图标、主题预览等）；同时清理侧栏早期为描边图标写的 `fill: none; stroke: currentColor` 覆盖与列表方向箭头的 `stroke-width` 加粗（Fluent 为填充路径，避免额外 1px 描边与失效令牌 `--wg-list-arrow-stroke-width`）。
  - **近似/语义替代项**（Fluent 无同名图标，详见 `NOTICE.md` 对照表）：`browser` → Window、`media` → Video、`crosshair` → Target、`app-window` → Apps、`circle-dashed` → Circle Hint、`corner-down-right` → Arrow Turn Right、`message-square` → Comment、`mouse` → Cursor、`panel-left` → Panel Left Contract、`spline` → Flow（两端节点 + 曲线轨迹）、`reset` → Arrow Counterclockwise、`test` → Play Circle、`refresh-cw` → Arrow Clockwise、`monitor` → Desktop、`close-alt` 与 `close` 同用 Dismiss。
  - **测试**：`icons/appIcons.test.ts`（47 键齐全、两套组件有效、未知名称/变体回退、两套 SVG 文件存在且为 24px 网格/仅 currentColor）、`theme/iconVariant.test.ts`（风格映射、`auto` 跟随、手动 `line` / `filled` 覆盖、切换界面风格保持手动选择、切回 `auto` 恢复联动、显式覆盖最高优先级、未知风格与非法偏好回落、首屏偏好缓存、`applyUiStyle`/`applyCachedUiStyle` 切换后响应式解析变化）、`components/ui/AppIcon.test.ts`（Vue SSR 渲染断言风格联动、手动偏好覆盖与风格切换保持、显式 `variant` 仍优先、回退、尺寸与 `aria-hidden`）、前端 `gestureEditorNormalizers.test.js` / `gestureEditorPayloads.test.js`（`iconVariant` 白名单归一化与 payload 保留）、`uiContract.test.js` 与后端 `UiContractConsistencyTests` / `GestureConfigNormalizerTests` / `WebViewRulesPayloadFactoryTests` / `GestureConfigStoreTests`（枚举与默认值快照、非法值回落 `auto`、载荷字段与配置往返）。
  - **文档与许可**：`README.md` 致谢改为 Fluent UI System Icons（MIT）；`assets/fluent/LICENSE.md` 与 `NOTICE.md` 记录来源和许可；根/Web `PROJECT_STRUCTURE.md` 同步图标目录、映射、变体解析与测试说明。
- 约束保持：现有 16/20/24 三档尺寸、对齐与可访问性不变；不改图标语义与按钮行为；不改 C#。

## 5. Bug：亮度调节受系统亮度上限限制（P2，已完成）

- 用户原话记录：
  > 我调整亮度的时候，只能够调整自己的值，而不能够调整系统的总亮度，例如系统亮度为80,我不管怎么调节，0-100,都只能在系统设定的80亮度里面调节。只有我手动调节了系统亮度为100,我才能真正设置0-100的亮度，你懂我意思吗，应该是能够直接调节系统亮度，而不是在系统设置的亮度下调节。
- 根因（2026-12-16 定位）：
  - 旧 `BrightnessController` 在 DDC/CI 初始化失败时回退 Gamma 软件调光（缩放 gamma ramp），只是相对压暗当前画面内容，无法突破显存/系统设定的 80 亮度，表现为只能在系统亮度上限内变暗；且 Gamma 与系统亮度滑条完全脱节。
  - DDC/CI 探测固定 `MonitorFromPoint((0,0), MONITOR_DEFAULTTONEAREST)`，永远只看主屏，多屏/外接屏被忽略；物理显示器句柄长期缓存且未正确释放。
  - WMI `WmiSetBrightness` 未检查 `ReturnValue` 也未回读校验，写入失败或未生效仍被当成成功；DDC 只做读探测，没验证写通道，只读显示器被误判为可用。
  - 能力探测结果在进程内永久缓存为单一全局 bool，插拔显示器或显示设置变化后不失效。
  - 队列以 `cachedBrightness` 作为增量基准，用户用系统滑条/快捷键改亮度后缓存失真；OSD 显示的是期望值而非真实回读值。
- 最终方案（已确认并实施，2026-12-16）：
  - **彻底移除 Gamma 软件调光**：删除 `gammaAvailable`、`originalGammaRamp`、`lastGammaBrightness`、`TryInitGamma`、`ApplyGamma`、`RestoreOriginalGamma` 及 `GetDeviceGammaRamp`/`SetDeviceGammaRamp` 等 P/Invoke；系统亮度不可用时不再降级到任何软件调光。
  - **按手势所在屏幕判定通道**：`ActionDispatcher.Dispatch` 把手势路径末端坐标传给 `ActionExecutor.Execute(..., location)`；边缘动作等没有显式坐标的亮度动作在入队瞬间（UI 线程）用 `GetCursorPos`（失败回退 `Cursor.Position`）捕获，队列保存最新锚点。后台串行队列用 `MonitorFromPoint(anchor, MONITOR_DEFAULTTONEAREST)` 得到目标 `HMONITOR`，再经 `GetMonitorInfoW` 取得设备名（`\\.\DISPLAYn`）、`EnumDisplayDevicesW`（`flags=EDD_GET_DEVICE_INTERFACE_NAME`）取得设备接口路径（如 `\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{GUID}`）；不在后台线程重新取鼠标位置。
  - **DDC/CI 读写自检**：枚举目标 `HMONITOR` 的物理显示器，先 `GetMonitorBrightness` 读 min/cur/max，再 `SetMonitorBrightness` 写回当前值（不产生可见跳变）并回读验证；只有读成功、范围有效、写入成功且回读通过才选 DDC/CI。写入时按探测器给出的 min/max 把 0–100 映射为设备原始值，写后回读真实值并按回读值显示 OSD。每次枚举结束后都调用 `DestroyPhysicalMonitors` 释放句柄。
  - **内置屏 WMI 回退**：DDC 不可写时，只有目标屏设备接口路径与 WMI `WmiMonitorBrightness` / `WmiMonitorBrightnessMethods` 的 `InstanceName`（同一物理实例）匹配才选 WMI，避免把外接屏误判成内置屏；身份匹配使用 `EnumDisplayDevicesW` 的 `flags=EDD_GET_DEVICE_INTERFACE_NAME` 设备接口路径，规范化时去掉 `\\?\` 前缀、把 `#` 换成 `\`、去掉末尾 `{GUID}` 段，两侧再去掉末尾 `_N` 实例后缀（保留 `UID256` 等设备段），大小写不敏感并要求规范化后严格相等，旧 PnP 设备 ID（`MONITOR\...\{GUID}\0003`）与 WMI `InstanceName` 不匹配（2026-12-16 修复回归）；写入调用 `WmiSetBrightness` 后检查 `InvokeMethod` 返回的 `ReturnValue`：非 0 视为失败，无 `ReturnValue`（`null`，部分系统/驱动不返回）时不视为失败、以回读值为准，并回读 `WmiMonitorBrightness.CurrentBrightness` 与期望值对比，显式非 0 或回读不匹配即视为写入失败。**写入后允许短暂回读延迟（2026-12-16 修复）**：部分机器 `WmiSetBrightness` 已生效但 `WmiMonitorBrightness.CurrentBrightness` 会滞后一两步返回旧值，原先写完立即只读一次会把成功写入误判为失败并弹「当前显示器不支持系统亮度调节」；现在写入后在约 500ms 上限内每 35ms 轮询回读（最多 15 次），直到回读在容差内匹配期望值即成功，显式非 0 的 `ReturnValue` 立即失败不重试，回读始终不匹配（含停在旧值/中间值）或持续读取失败才在重试耗尽后判失败并记录重试次数与最后一次回读；DDC 写入后同样做轻量回读轮询（约 200ms 上限、每 30ms、最多 7 次，沿用 DDC 回读容差）。诊断的 WMI 写回当前值自检因期望值即当前值，无需额外轮询。
  - **不支持时的手势提示**：DDC/WMI 都不可用或写入失败时判定该屏不支持系统亮度调节——不修改系统亮度、不弹新的亮度 OSD，也不更新任何“假亮度”。控制器返回未应用结果，队列经 `LevelOsdOverlay.ShowBrightnessUnsupported(anchor)` 投递到 UI 线程，由 `MainForm` 调用 `MouseTrailForm.ShowGestureHint(BrightnessChannelPolicy.UnsupportedMessage, anchor, autoHide: true)`，复用现有手势提示外观/主题/圆角并在动作手势点附近显示「当前显示器不支持系统亮度调节」；即使手势提示开关关闭，此失败提示也照常显示一次，避免静默失败。
  - **缓存与真实值**：去掉 `BrightnessAdjustmentQueue.cachedBrightness`，每次调节由 `BrightnessController.Adjust` 读取目标屏真实当前值再叠加队列合并后的增量并回读；能力缓存 `MonitorCapabilityCache` 按目标屏身份键（`HMONITOR|设备名|DeviceID`）记录，`MainForm` 收到 `SystemEvents.DisplaySettingsChanged` 时调用 `BrightnessController.InvalidateCache()` 只递增代数标记失效（不直接操作 UI），目标屏变化即命中不同缓存键；缓存字典只在串行工作循环访问。日志记录 `brightness-channel-probed` 与失败原因便于排查。
- 改动文件：`BrightnessController.cs`（重写）、`BrightnessChannelPolicy.cs`（新增纯逻辑）、`MonitorCapabilityCache.cs`（新增）、`BrightnessAdjustmentQueue.cs`、`ActionExecutor.cs`、`ActionDispatcher.cs`、`LevelOsdOverlay.cs`、`MainForm.cs`、`tests/WuGesture.App.Tests/GestureEngine/BrightnessChannelPolicyTests.cs`（新增）。
- 测试：`BrightnessChannelPolicyTests` 覆盖 DDC 只读不可写不选 DDC、DDC 可读写优先选 DDC、写后回读失败不选 DDC、内置屏 WMI 写入成功/失败判定（`ReturnValue` 为 0 或 null 时以回读值为准、显式非 0 仍失败、回读不匹配失败）、外接屏无 DDC 不误用 WMI、两者不可用返回不支持、DDC 百分比/原始值映射与回读容差、增量基于真实当前值并夹紧 0–100、显示器实例身份匹配（真实 `\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{GUID}` 与 `DISPLAY\LEN9053\5&13f44d0d&1&UID256_0` 匹配、LEN/AUO/DEL 多厂商多屏格式与 `_0`/`_1` 后缀夹具匹配、外接屏不同 UID/接口路径不匹配、旧 PnP 设备 ID 与畸形空值不匹配）以及 `MonitorCapabilityCache` 按屏身份与失效重探；另覆盖写入后回读轮询判定（首次回读为旧值/中间值后跟上期望值才成功、显式非 0 `ReturnValue` 立即失败不重试、`null` 沿用回读判定、回读始终不匹配或持续读取失败达上限才失败、轮询上限落在超时范围内，以及 DDC 轻量重试与容差）。
- 人工验证建议：
  - 内置屏（笔记本）：把系统亮度调到 80，用手势增加/减少亮度应直接驱动系统亮度到 100/更低，系统亮度滑条同步；OSD 显示回读真实值。
  - 外接屏（DDC/CI 支持）：在副屏上执行亮度手势只调节副屏；用显示器 OSD 或系统滑条改亮度后，手势增量应以新的真实亮度为基准。
  - 不支持的屏（无 DDC 的外接屏/虚拟显示）：不出现新的亮度 OSD，在手势点附近显示一次「当前显示器不支持系统亮度调节」，即使关闭手势提示开关也应显示。
  - 插拔显示器或修改显示设置后再次执行亮度手势，应按新拓扑重新探测。
- 亮度调节检测按钮（2026-12-16 补充，已完成）：
  - 位置：设置 →「音量&亮度提示」页底部新增「亮度调节检测」卡片（`Web/src/pages/settings/components/BrightnessDiagnosticCard.vue`，由 `settings/index.vue` 在 `level-osd` 小节渲染），只读状态，不参与 OSD 配置草稿和保存。
  - 检测范围与展示：一次检测覆盖**所有当前连接的活动显示器**，宿主用 `EnumDisplayMonitors` 枚举并用 `GetMonitorInfoW` / `EnumDisplayDevicesW(EDD_GET_DEVICE_INTERFACE_NAME)` 解析，主屏优先、其余保持枚举顺序；每屏展示型号/显示名（`modelId`、WMI `WmiMonitorID` 友好名称与厂商、`deviceName`）、主屏标记、当前亮度（0–100%，不可读显示「不可用」）、可用通道（`WMI` / `DDC/CI` / `不支持`）、状态（正常/不支持）、DDC/CI 自检（可写/只读/不可用）、WMI 实例是否匹配内置屏及写回自检（可写/实例不匹配/读取失败/写入校验失败）和失败原因；无可读结果时显示明确空态/错误提示。
  - 无破坏性自检：DDC/CI 与 WMI 都只做「读当前值 → 写回当前值 → 回读校验」，不改变用户亮度、不写配置；WMI 仅在设备接口路径与 `WmiMonitorBrightness` / `WmiMonitorBrightnessMethods` 实例均匹配时做写回自检，`ReturnValue` 判定沿用显式非 0 失败、`null` 以回读值为准的规则。
  - 卡片固定说明：当前仅支持 WMI（内置屏）与 DDC/CI（外接显示器，需在显示器菜单开启 DDC/CI 并使用支持 DDC/CI 的线材/扩展坞）；Gamma 软件调光已移除，不会用压暗代替亮度。
  - 消息协议：入站 `{ type: "diagnose-brightness" }`，出站成功 `{ type: "brightness-diagnostic", ok: true, displays: [{ deviceName, deviceId, modelId, displayName, isPrimary, isWmiMatched, wmiOutcome, ddcOutcome, channel, currentBrightness, supported, reason }] }`，失败 `{ type: "brightness-diagnostic", ok: false, error }`；`WebViewMessageTypes` / `WEBVIEW_MESSAGE_TYPES` 与 `uiContract.snapshot.json` 同步。
  - 并发与缓存：`MainForm` 用 `Interlocked` 防止重复并发请求，在 `Task.Run` 后台线程探测并切回 UI 线程（`BeginInvokeSafe`）回发结果；`BrightnessController` 用私有 `HardwareSync` 锁串行化 `Adjust` 与 `DiagnoseAll`，诊断不读写调节用的 `MonitorCapabilityCache`，避免与亮度队列并发操作缓存字典或同时改写 DDC/WMI 亮度。
  - 前端状态：`state.brightnessDiagnostics`（`null` 或 `{ ok, error, displays }`）与 `state.brightnessDiagnosing`，经 `diagnoseBrightness()` / `handleBrightnessDiagnostic(message)` 注入 `gestureEditorContext` 与 `useEditorConfigBridge`；结果由 `utils/brightnessDiagnostics.js` 归一化并生成展示文案。
  - 测试：后端 `BrightnessDiagnosticPolicyTests`（通道归纳、失败原因、型号/显示名解析、WMI 名称解码、主屏优先排序）与 `WebViewOutboundPayloadFactoryTests`（成功/失败载荷字段）；前端 `brightnessDiagnostics.test.js`、`useGestureConfigPersistence.test.js`、`useEditorConfigBridge.test.js`、`BrightnessDiagnosticCard.test.ts`（SSR）与契约快照测试。
  - 实机验证建议：本机应显示 `LEN9053` 经 WMI 可调、当前亮度为 0–100%；无 DDC/CI 的外接屏显示「不支持」及 DDC/CI 只读/不可用、WMI 实例不匹配等原因；点击检测前后亮度不变。
- 状态：已完成。

## 6. Bug：CustomSelect 下拉按 Esc 会冒泡关闭父弹窗（P2，已完成）

- 现象：在弹窗内使用 `CustomSelect` 时，下拉菜单打开后按 Esc，会连同外层父弹窗一起关闭。
- 期望：Esc 应只关闭下拉菜单自身一层，不冒泡到父弹窗；下拉关闭后再次按 Esc 才关闭父弹窗。
- 修复（2026-12-16）：
  - 根因：下拉展开时焦点仍留在触发按钮上（弹窗内位于 `BaseDialog` 面板内），`CustomSelect.handleKeydown` 的 Escape 分支只调用 `event.preventDefault()` 并关闭下拉，没有阻止冒泡；事件继续冒泡到 `BaseDialog` 面板的 `@keydown.esc.prevent`，触发 `close` 把父弹窗一起关掉。
  - 方案：抽出纯函数 `components/form/customSelectKeyboard.ts` 的 `consumeEscapeForOpenSelect(event, isOpen)`，只有下拉处于展开状态时才 `preventDefault()` + `stopPropagation()` 并关闭下拉；下拉已关闭时不拦截事件，Esc 照常冒泡给父弹窗。`CustomSelect.vue` 的 Escape 分支改为调用该函数后再 `close()`，其余按键分支（方向键/Home/End/Enter/Space/Tab）行为不变，Tab 仍正常冒泡给弹窗焦点陷阱。不改业务逻辑与文案。
  - 测试：新增 `components/form/customSelectKeyboard.test.ts`（Vitest 纯函数 + 冒泡链路模拟），覆盖「下拉展开时 Esc 关闭下拉、阻止默认行为并停止传播，外层弹窗不关闭」「下拉关闭时 Esc 不拦截，外层弹窗照常关闭」「连续两次 Esc：第一次只关下拉，第二次才关外层弹窗」。
  - 人工验证：打开任一含 `CustomSelect` 的弹窗（如手势规则编辑弹窗中的音量/窗口字段或「应用行为」启动模式），展开下拉后按 Esc 应只收起下拉、弹窗保留；再按 Esc 才关闭弹窗；下拉关闭时直接按 Esc 仍关闭弹窗。

## 7. Fluent 界面风格（已实施：静态 Fluent + Fluent 浮层造型；真 Mica 保留为可选后续）

- 定位：原讨论中选定的第二套新风格（A Expressive 胶囊 + B Fluent）；现已完成静态 Fluent 界面风格与 Fluent 浮层造型，真 Mica（WebView2 透明背景 + DWM backdrop）保留为可选后续，成本较高，本次不做。
- 界面方向：Windows 11 原生感——偏冷中性灰阶、4–8px 小圆角、SettingsCard 式列表行、系统强调色只做点睛、无描边卡片 + 发丝分隔、Segoe UI Variable 字体栈。
- 浮层配套（方案四）：8px 小圆角、低对比/带亚克力感表面、2–3px 细强调色进度条、紧凑横排 OSD；手势提示为 8px 圆角轻量卡片。
- 本次实施内容（2026-12-16）：
  - Web 静态 Fluent：新增 `src/WuGesture.App/Web/src/styles/ui-styles/_fluent.scss`（所有规则限定在 `:root[data-ui-style='fluent']` / `[data-ui-style='fluent']` 钩子内），在 `_index.scss` 补 `@use 'fluent';`，`theme/uiStyles.ts` 注册 `fluent`（label「Fluent 轻量」）；偏冷中性灰阶通过按 `data-theme` 区分的 `--md-sys-color-*` 覆盖实现（浅色 `:root[data-ui-style='fluent']`、深色 `:root[data-theme='dark'][data-ui-style='fluent']`，优先级高于运行时 `#md-scheme`，切换浅/深/自定义色盘时 Fluent 仍成立；强调色继续来自当前色板），并覆盖 `--wg-card-*` / `--wg-list-*` / `--wg-row-*` / `--wg-keycap-*` / `--wg-sidebar-*` / `--wg-field-*` / `--wg-dialog-*` / `--wg-tooltip-*` / `--wg-edge-card-*` 语义变量为 4–8px 小圆角、无描边卡片 + 发丝分隔列表行；主题&外观页预览同步 Fluent 外观。
  - 浮层 Fluent：配置枚举 `GestureConfigContract.OverlayAppearanceThemes.Fluent = "fluent"`（前后端归一化、契约快照与设置页选项同步）；`OverlayCardStyle` 新增 `Fluent`，`follow` 时 `uiStyle == "fluent"` 映射到 Fluent；`OverlayMetrics` 新增 OSD 预设 300×56 / 圆角 8、手势提示预设高 48 / 圆角 8；`LevelOsdRenderer.DrawFluent` 实现紧凑横排（左侧图标、中间标签 + 2–3 DIP 细进度条、右侧读数，保留「静音」与 0 进度条语义）；`GestureHintRenderer.DrawFluent` 实现 8px 圆角轻量单行卡片（路径作为次级色小字附在标题后，关闭「显示手势路径」时只显示标题，不画徽章/图标）；Fluent 造型（follow+fluent 或显式 fluent）有主题色板时取用 palette（表面在 surface 与 surface-container-high 间取中间调，强调色 primary/tertiary），无 palette 时回退自定义颜色。
  - Web 设置预览：`overlayAppearance.js` 新增 `fluent` 主题/预设/映射/预览换算，`useUiSettingsDraft.js` 与 `LevelOsdSettings.vue` / `GestureHintSettings.vue` 支持 Fluent 几何、配色与预览模板（显式 fluent 与跟随 fluent 一致）；既有三种造型保持原样。
  - 测试：前端补充 `uiStyles.test.ts`、`overlayAppearance.test.js`、`overlayPalette.test.ts`、`gestureEditorNormalizers.test.js`，并在 `uiStyles.test.ts` 增加 Fluent 冷中性灰阶对比度（正文 ≥7:1 / 次要文字 ≥4.5:1）与偏冷断言；后端新增 `OverlayFluentTests` 并扩展 `GestureHintRendererTests`、`GestureConfigNormalizerTests`。
- 不在本次范围：真 Mica、原生窗口/C# 窗体外壳改造、填充图标库（见第 4 节）。
- 排序：原为 P2 / 未排期；2026-12-16 用户确认提前到第 4 项之前实施，最终顺序为 1 → 2 → 3 → 7 → 4 → 5 → 6 → 8/9（第 4 项填充图标随后已完成，UI 重构部分全部落地）。

## 8. 界面密度选项（非优先，搁置）

- 需求：增加页面紧凑程度配置，例如 宽松 / 默认（标准） / 紧凑。
- 结论：可行、中等工作量，但优先级最低；**2026-12-17 用户确认搁置，不排期**，原技术方向保留备查。
- 技术方向（初步，待实施时细化）：
  - 作为与配色、界面风格正交的维度：`uiSettings.appearance.density` = `comfortable | standard | compact`（默认 `standard` = 当前观感），写入 `html[data-density]` 并缓存首屏；配置链路沿用 `uiStyle` 的前后端宽松校验模式。
  - 三档只缩放尺寸与间距，不缩放字号；用组合选择器覆盖 `--wg-*` / `--md-sys-size-*` 语义变量，组件不写分支；避免 `zoom` / 整体缩放。
  - 覆盖范围：列表行高（默认 56 / Expressive 60 为基准）、控件高度、输入高度、卡片与弹窗内边距、页面壳留白、侧栏项高度、主要间距；需逐页核对残留字面量。
  - 设置页增加「界面密度」选项（宽松 / 标准 / 紧凑）。
- 验收：2 风格 × 3 密度 × 浅/深色 下关键页面与弹窗无溢出、无错位、可读性不降。

## 9. 便携模式（P2，已完成）

- 名称：便携模式（用户口述为“变形模式”）。
- 最终方案（2026-12-17 连续确认后的收口）：
  - **根目录单文件**：便携模式唯一配置文件为 `<exeDir>\wugesture.settings.json`（`ConfigStorageContract.ConfigFileName`，`GestureConfigStore` 与 `WindowStateStore` 共用），不再有 `<exeDir>\data\` 子目录；普通模式仍为 `%AppData%\WuGesture\wugesture.settings.json`。原 `gestures.json` 与 `window-state.json` 不再使用。
  - **文件结构**：配置保持原顶层 schema；窗口位置/大小/最大化保存在同一文件顶层 `windowState` 对象（`{ "bounds": { "x", "y", "width", "height" }, "maximized": false }`）；文件不存在、`windowState` 缺失/损坏或尺寸不可用时使用 `WindowStateStore` 现有默认值语义。旧 `window-state.json` 不迁移（忽略）；若新文件不存在而同目录存在旧 `gestures.json` 则做一次简单改名。
  - **判定**：启动最早期（`AppLogger.Initialize()`、路径解析/便携判定与读取配置之前）检查 exe 根目录是否存在 `wugesture.settings.json`；存在即按便携模式运行。`%LocalAppData%\WuGesture\portable-mode.pending` 切换标记仍优先于文件存在性判断，避免迁移失败/回滚误判。基于 exe 所在目录而非进程工作目录。
  - **切换**：设置页切换 → 写切换标记 → 重启应用 → 新进程等待旧进程退出后，在初始化任何路径前只搬这一个文件（普通 ↔ exe 根目录）：复制、逐字节校验、删除源文件；启用时若源文件缺失则写入默认配置以确保根目录文件存在；失败按内存快照回滚并提示；保留程序目录只读检测与标记清理。
  - **设置页精简**：`PortableModeSettings.vue` 只保留「启用便携模式」开关（保留确认弹窗与重启流程）和下方一行可点击的当前配置目录路径（普通模式 `%AppData%\WuGesture`，便携模式 exe 根目录），点击发送 `open-data-folder` 用资源管理器打开目录；删除多余说明、状态段落、独立「打开数据目录/程序目录」按钮；移除不再使用的 `open-program-folder` 消息与 `status.programDirectory` 字段（前后端、契约快照与测试同步）。
  - **应用内更新（方案 A）**：便携与普通模式走同一套更新流程，不再禁用更新。`apply-update.ps1` 在旧进程退出后、移动安装目录前，把 `<InstallDir>\wugesture.settings.json` 暂存到固定缓存 `%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json`（复制并校验，处理残留 stash）；安装目录移至 `.old-*` 备份并换入新版本、校验 `WuGesture.exe` 后、启动前，移除更新包意外携带的根目录配置文件并从 stash 复制回 `<InstallDir>\wugesture.settings.json`、校验一致；启动成功后删除 stash 与备份。普通模式（旧安装目录无该文件）不创建 stash，并清理残留 stash。失败回滚 `Restore-PreviousVersion` 恢复旧目录后同样从 stash 恢复并校验配置再启动旧版本，成功后删除 stash；恢复失败保留 stash 供下次恢复。异常中断时由程序启动最早期（日志/便携判定/迁移标记之前）执行 `PortableUpdateStash.RecoverAtStartup()`：目标不存在则从 stash 复制并校验，已存在则保留现有文件，之后尽力清理 stash；失败只记录日志、保留 stash、不阻塞启动。
  - **并行实例与 WebView2**：`AppIdentity` 互斥体与四个命名事件普通模式保持 `Local\WuGesture.*` 原名，便携模式追加 `.<配置目录 key>`，同一目录仍严格单实例、不同配置目录可并行；`WebViewHostContract.ResolveUserDataFolder()` 普通为 `%LocalAppData%\WuGesture\WebView2`，便携为 `%LocalAppData%\WuGesture\WebView2-<key>`。
  - **打包**：`scripts/publish-app.ps1` 发布后清除输出目录残留的 `wugesture.settings.json`；`scripts/verify-package.ps1` 禁止发行包出现 `WuGesture/wugesture.settings.json`（不保留过时的 `data` 逻辑）。
  - 日志、诊断、WebView2 profile、更新缓存、待启动标记、更新暂存 stash 均留在 `%LocalAppData%\WuGesture`。
  - 旧 `docs/review-findings.md` R-29 的“暂不实现便携模式”结论已被覆盖。
- 实现：
  - **路径与统一存储**：`Application/AppPaths.cs` 统一承载 `LocalAppDataRoot` / `RoamingAppDataRoot` / `ProgramDirectory`、`PortableSettingsFilePath`（`<exeDir>\wugesture.settings.json`）、`ConfigDataDirectory`（便携取 `ProgramDirectory`，否则 `%AppData%\WuGesture`）、`GetSettingsFilePath()`、`PortableSwitchMarkerPath`、`PortableUpdateStashDirectory` / `PortableUpdateStashFilePath`（`%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json`）与 `GetDataDirectoryKey()`（规范化配置目录路径的 SHA-256 前 8 字节转 16 位小写十六进制）；提供 `ConfigureForTests` / `ResetForTests`。`IsPortable` 先读切换标记再回退根目录配置文件存在性。`ConfigStorageContract`：`ConfigFileName = "wugesture.settings.json"`、`LegacyConfigFileName = "gestures.json"`、`WindowStatePropertyName = "windowState"`（无 `WindowStateFileName`、无 `data` 常量）。`Configuration/SettingsFileStore.cs` 用进程级锁串行化后台配置写盘与 UI 线程窗口状态写入的 read-modify-write：`WriteConfig` 保留已有顶层 `windowState`，`WriteWindowState` 只替换 `windowState` 并保留配置及未知顶层字段；写入走同目录临时文件 + `File.Replace`/覆盖移动原子替换；任一入口在新文件缺失且同目录有旧 `gestures.json` 时做一次简单改名（旧 `window-state.json` 忽略）。`GestureConfigStore` / `WindowStateStore` 共用 `AppPaths.GetSettingsFilePath()`；`ConfigurationCoordinator.BuildExportDocument` 导出移除顶层 `windowState`，导入只替换配置并保留本地窗口状态。
  - **迁移与重启**：`Application/PortableMode.cs` 在 `Program.Main` 中于日志/互斥体/配置读取之前执行 `InitializeAtStartup()`：启用时把 `%AppData%\WuGesture\wugesture.settings.json` 复制到 exe 根目录并校验后删除源文件（源目录变空则删除；源缺失写默认配置），关闭时反向复制回 `%AppData%\WuGesture`；失败按单文件内存快照回滚并清除标记，`Program` 记录 `switch-failed` 并弹窗提示。`ApplicationRestart.cs` 与 `--restart-relaunch <pid>` 等待旧进程退出后迁移并强制显示配置窗口，不经过 `apply-update.ps1`。`PortableMode.TryRequestSwitch` 通过 exe 目录临时探针拒绝只读目录，`CanWriteProgramDirectory`、`MainForm` 切换消息与确认弹窗保持。
  - **更新与启动兜底**：`Application/PortableUpdateStash.cs` 实现启动最早期 stash 恢复并接入 `Program.Main`（在 `PortableMode.InitializeAtStartup()` 与任何 `AppPaths.IsPortable` 判定之前执行）；`UpdateService.StartApply` 向 `apply-update.ps1` 传入 `-StashPath`（脚本同时有默认路径兜底）。`apply-update.ps1` 使用 `Test-FilesMatch`（存在性/长度/SHA-256）校验暂存与恢复，保留 `Write-UpdateLog` 记录，兼容 Windows 5.1 解析器。
  - **WebView 消息与设置页**：入站 `open-data-folder`（打开当前配置目录）与 `set-portable-mode`（`{ enabled }`）；`status` 载荷含 `isPortable` / `dataDirectory`（移除 `programDirectory`）。`PortableModeSettings.vue` 精简为开关 + 可点击路径；`useGesturePortableMode.js` 暴露 `openDataFolder` / `setPortableMode`；`gestureEditorOptions.js`、`uiContract.snapshot.json`、`editorState.js`、`useEditorConfigBridge.js` 与测试同步移除 `open-program-folder` / `programDirectory`。
  - **测试**：`Application/PortableModeTests.cs`（根目录单文件路径、固定/派生实例名与 profile、标记优先、启用/关闭迁移、源缺失写默认配置、失败回滚、可写检测、重启参数）；`Application/PortableUpdateStashTests.cs`（stash 恢复到根目录并清理、已存在保留现有、无 stash、失败保留 stash 不阻塞）；`UpdateCoordinatorPortableTests.cs`（便携与普通共用正常更新流程）；`Configuration/SettingsFileStoreTests.cs`（配置与窗口状态互不覆盖、未知字段保留、缺失/损坏默认、旧 `gestures.json` 改名、旧 `window-state.json` 忽略、并发写入、导出/导入不破坏窗口状态）；扩展 `WebViewOutboundPayloadFactoryTests`（`status` 字段）与 `GestureConfigStoreTests`/`ConfigurationCoordinatorTests`；前端 `useGesturePortableMode.test.js`、`useGestureUpdater.test.js`、`PortableModeSettings.test.ts`、`useEditorConfigBridge.test.js`、`gestureEditorContext.test.js`、`uiContract.test.js`。
  - **验证（2026-12-17，根目录单文件 + stash 调整后重跑）**：`dotnet build WuGesture.slnx -c Debug` 成功（0 警告 0 错误）；`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build` 763 项全部通过；`dotnet format WuGesture.slnx --verify-no-changes` 通过；前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 37 个测试文件、712 项通过（8 项既有跳过）；`apply-update.ps1` 及发布脚本使用 Windows 5.1 解析器语法校验通过，并在临时目录实际验证 `apply-update.ps1` 失败回滚路径可恢复 stash 配置。
- 状态：已完成（2026-12-17）。

## 10. 未匹配手势时提示弹窗显示方向箭头（P2，已完成）

- 名称：未匹配手势时提示弹窗显示方向箭头（原「未匹配手势时保留轨迹（开关）」方案已被用户最新确认覆盖，不再保留旧规则与开关）。
- 现状：绘制手势结束松手时若未匹配到任何手势规则，轨迹线立即清除；此前未匹配时不显示任何方向反馈。
- 确认规则（2026-12-17 用户最新确认，覆盖旧 #10 规则）：
  - **轨迹线恢复原状**：未匹配松手后轨迹线立即消失，不保留、不淡出；不新增配置开关。
  - 绘制过程中（普通方向手势，含粘滞鼠标键修饰），当前路径**没有匹配到任何动作/规则**时，手势提示弹窗展示用户绘制的轨迹方向箭头（8 个方向：↑ ↗ → ↘ ↓ ↙ ← ↖，复用 `OverlayMetrics.ToDirectionSymbols`）。
  - 一旦匹配到动作，继续走原逻辑（规则名 + 手势路径），该部分不变。
  - 未匹配弹窗不触发轨迹高亮（轨迹保持非激活色）；由「匹配到规则」变为「未匹配」时切换为箭头内容并取消高亮，反之切回规则提示并恢复高亮。
  - 方向变化时更新弹窗内容（例如 `↑` → `↑→`）；同一方向不重复重绘。
  - 手势提示总开关 `GestureHint.Enabled` 关闭时不显示任何弹窗（沿用现有判断）。
  - 未匹配松手后提示弹窗**立即消失**（不等待显示/淡出时长、无过渡），轨迹线也立即消失；匹配成功的提示仍按原逻辑停留/淡出。
  - 录制态不显示未匹配弹窗；边缘操作、滚动提示、音量/亮度 OSD 不受影响。
- 实现（2026-12-17）：
  - 预览状态：`GestureSession` 新增 `PreviewDirectionPattern`、`HasPreview`、`TryBeginDirectionPreview`。方向序列与当前方向预览一致且未处于规则预览时不重复触发；规则预览与方向预览互切时各自成为新预览；`ClearPreview` / `Cancel` 同时清除两类预览。`GestureRecognizedEventArgs` 新增 `IsUnmatchedDirectionPreview` 标记，`GestureSessionFeedback.PostDirectionPreview` 通过既有 `PreviewMatched` 通道发布方向预览。`GestureTrackingController.RaisePreviewMatch` 在 `rule is null` 且方向序列非空时发布方向预览（方向为空时沿用 `ClearPreview`），命中规则时保持原 `TryBeginPreview` + `PostPreview`；录制态与滚轮分支沿用原有流程（滚轮未匹配会先清除方向预览）。
  - 展示：`GestureFeedbackCoordinator.OnPreviewMatched` 遇到 `IsUnmatchedDirectionPreview` 时清空 `currentPreviewHintName`、取消轨迹高亮（`SetHighlighted(false)`），并按 `GestureHint.Enabled` 调用 `MouseTrailForm.ShowDirectionGestureHint`（内容取 `OverlayMetrics.ToDirectionSymbols(e.Pattern)`，只显示方向箭头）；命中规则分支保持原有轨迹高亮和规则名 + 手势路径提示。
  - 渲染：`GestureHintRenderer` 新增 `ShowDirectionSymbols` / `IsDirectionSymbolsHint`：方向箭头作为提示主体，复用 `ResolveBoundsCore` 与 Classic / Expressive / Fluent / Minimal 四种造型的字号、颜色、宽度与布局计算；主体使用 `Segoe UI Symbol` 字体保证箭头可见，不显示规则名、不走“已触发”回退、不绘制右侧手势路径徽章/文字、不自动隐藏。
  - 立即清除：`MouseTrailForm.EndPath` 检测到当前提示为 `IsDirectionSymbolsHint` 时，把提示与轨迹脏矩形合并后立即调用 `hintRenderer.Clear()`（停止提示计时并恢复透明度）并重置轨迹，在同一帧重绘清除；其他提示（边缘点击、滚动、滚轮命中）保持原有自动隐藏逻辑，匹配成功走 `CompletePathWithHint` 的停留/淡出不变。
  - 回退：完整移除旧 #10 的 `mouseTrail.keepUnmatchedTrail` 配置链路（C# 模型/默认值/归一化、payload、`uiContract.snapshot.json`、前端默认值/Normalizer/设置页开关与相关测试），移除 `PreserveTrailOnRelease` 进度字段、`MouseTrailRenderer.Opacity` / `SetOpacity` 与 `MouseTrailForm` 轨迹淡出状态；相关文件还原到 `44ca48f`。
  - 测试：新增/扩展 `GestureTrackingControllerTests`（未匹配移动发布方向预览与同方向去重、方向变化更新、粘滞修饰在方向/规则预览间切换、命中规则仍走原规则预览、录制态不发布、滚轮未匹配清除方向预览、未匹配松手发布最终进度且不执行动作）、`GestureSessionTests`（方向预览与规则预览互切、去重与清理）、`GestureHintRendererTests`（方向箭头预览标识与不自动隐藏、四种造型箭头可见且不越界、`Clear()` 立即清除并停止计时、正常 `autoHide: true` 提示仍按配置计时）。
  - 验证（2026-12-17）：`dotnet build WuGesture.slnx -c Debug` 构建成功；`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build` 731 项全部通过；前端未改动（保持 `44ca48f` 状态），`pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 34 个测试文件、701 项通过（8 项既有跳过）。
- 配置链路：无新增配置字段（旧 `keepUnmatchedTrail` 已彻底移除）。
- 状态：已完成。

## 11. Bug：启动时显示配置窗口出现闪烁（P2，已完成）

- 现象：应用启动时若勾选「启动时显示配置窗口」（`showConfigWindowOnLaunch`），主窗口在配置界面尚未加载完成时就出现，产生窗口闪烁/白屏。
- 期望：与从托盘打开窗口一致——配置界面加载完成后再显示窗口，不闪烁。
- 根因：普通启动/更新重启时 `Application.Run(form)` 会在 `Load` 之前/返回时把窗体设为可见并调用原生 `ShowWindow`；旧实现在 `OnLoad` 里才用启动动画遮住窗体（`HideWindowBehindStartupAnimation`），随后再排一次 `BeginInvoke` 隐藏，但首次显示已经发生，DWM 会先合成一帧空白的白色/主题色窗口，表现为闪烁/白屏。启动画面与 `ui-ready` 等待逻辑本身没有问题。
- 修复（2026-12-16）：
  - 新增纯逻辑 `Application/StartupWindowPolicy.cs`：`ShouldHideConfigWindowOnLaunch`（保留开机自启/关闭显示/更新重启的原有判定）、`ShouldWaitForWebUiBeforeReveal`（需要显示配置窗口的启动必须等 UI 就绪）、`ShouldSuppressShow`（就绪前拦截显示请求）。
  - `MainForm` 的 `waitForWebUiBeforeReveal` 为 true 时重写 `SetVisibleCore`：拦截 `Application.Run` 的首次显示，只创建隐藏句柄并通过 `BeginInvoke` 启动初始化；`OnLoad` 与启动初始化共用一次性入口，避免重复初始化。
  - 启动初始化保留 `BootSplashForm` 启动动画、`EnsureWebViewAsync`（WebView2 首次导航 + 等待 `ui-ready`）与 8 秒 `WebUiReadyTimeout` 超时兜底；`RevealConfigurationWindow` 放行并 `Show()` 窗口，与托盘恢复走同一条“就绪后再显示”路径；超时或无 `ui-ready` 时仍会显示，不会永久隐藏。
  - 未勾选「启动时显示配置窗口」或开机自启的后台启动保持原有 `HideStartupWindow` 托盘行为不变；移除失效的 `HideWindowBehindStartupAnimation`。
  - 新增后端单测 `tests/WuGesture.App.Tests/Application/StartupWindowPolicyTests.cs`，覆盖后台启动/更新重启判定、等待 UI 就绪判定与显示拦截放行逻辑。
- 状态：已完成。

## 12. 调整 MD3 经典风格下音量/亮度提示的中间空隙（P2，已完成，并入 #13；第二期后按澄清重做为纵向行间距）

- 需求（用户原话整理）：MD3 经典风格（classic 造型）下音量/亮度提示中间的间隙偏大，希望可调小、更紧凑。
- 决策（2026-12-17）：用户确认**不单独实施**，改为并入第 13 项全屏外观编辑器；默认 classic 宽度保持 260 DIP 不变（原方案 A「260 → 220 DIP」不再执行）。
- **2026-12-17 澄清重做**：用户明确原需求不是「标签与读数之间的横向间隙」，而是 **classic 音量/亮度 OSD 顶部内容行（图标+标签+读数）与底部进度条行之间的纵向行距/留白**。先前的 `classicMiddleGap` 横向收拢字段/逻辑已整体移除，不保留旧字段；改为 `classicRowGap`。
- 最终字段：`uiSettings.levelOsd.classicRowGap`（C# `LevelOsdUiSettings.ClassicRowGap`，int，单位 DIP）
  - 默认值 **24**：还原改动前 classic 布局（顶行 rowTop 16u、行高 52u → 占 16–68u；进度条高 4u、trackBottom 24u → 占 92–96u；顶部行与进度条之间正好 24u，底部留白 24u，卡片高 120u）；不调整时与旧观感完全一致。
  - 取值范围 **0–48**；按卡片高度/u 动态收敛：`实际行距 = min(clamp(classicRowGap, 0, 48), max(0, 卡片高度/u - 80))`，其中 80 = 顶行 top 16 + 行高 52 + 进度条高 4 + 底部最小留白 8；进度条 top = (16 + 52 + 实际行距) × u，保证进度条下方至少保留 8u、不重叠、不溢出卡片，小卡片自动收敛。默认预设 260×120 时实际可用上限为 40u（48 会被收敛到 40）。
  - 生效范围：仅 `classic` 造型（`appearanceTheme = follow` 且界面风格解析为 classic 时同样生效）；`expressive` / `fluent` / `minimal` 完全忽略该字段。
- C# 贯通：`Configuration/GestureUiSettings.cs`（`ClassicRowGap` 默认 24）、`DefaultGestureConfig.cs`、`GestureConfigNormalizer.cs`（夹紧 0–48）、`OverlayMetrics.cs`（`ClassicRowGapMin/Max/Default=0/48/24`、`ClassicRowTop=16`、`ClassicRowHeight=52`、`ClassicTrackHeight=4`、`ClassicBottomMinMargin=8`）、`Overlay/LevelOsdRenderer.cs`（`ComputeClassicRowGap(bounds, unit, classicRowGap)` 计算实际行距，`DrawClassic` 将进度条绘制在顶行下方按行距定位；`NormalizeSettings` 保留并夹紧字段）；payload 自动序列化无需改动。`UiContractConsistencyTests` 增加 `levelOsdClassicRowGap` 边界校验；新增 `tests/WuGesture.App.Tests/Overlay/LevelOsdClassicRowGapTests.cs` 覆盖默认布局、夹紧/短卡片收敛、classic 像素随行距变化、其它造型忽略。
- 前端贯通：`constants/gestureEditorUiDefaults.js`（`classicRowGap: 24`）、`gestureEditorLimits.js` 与 `uiContract.snapshot.json`（`levelOsdClassicRowGap` 0–48、默认 `classicRowGap: 24`）、`normalizers/levelOsd.js` 夹紧；`utils/overlayAppearance.js` 的 `LEVEL_OSD_CLASSIC_ROW_GAP` 与 `computeLevelOsdPreviewMetrics`（第 5 参 `classicRowGap`，返回 `trackTop`/`trackBottom`，与宿主同一收敛公式）；`utils/overlayPreview.js` 输出 `--osd-track-top`；`LevelOsdPreview.vue` classic 进度条改用 `top: var(--osd-track-top)`；`utils/overlayAppearanceEditor.js` 将 `classicRowGap` 纳入当前对象恢复默认并新增 `supportsClassicRowGap`（仅音量&亮度 OSD 且解析造型为 classic，含 follow→classic）；编辑器「布局」卡滑块标签「行间距」（`0–48 DIP`，说明「顶部行与进度条之间，默认 24」）。
- 测试与验证（2026-12-17 最终）：前端扩展 `gestureEditorNormalizers.test.js`、`overlayAppearance.test.js`、`overlayPreview.test.js`、`overlayAppearanceEditor.test.js`、`useOverlayAppearanceEditor.test.js`、`OverlayAppearanceEditor.test.ts`；后端见 `LevelOsdClassicRowGapTests` 与 `UiContractConsistencyTests`。前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 43 文件 742 项通过（8 跳过）；`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误，`dotnet format --verify-no-changes` 通过，后端测试 773 项全部通过。
- 状态：已完成（最终为纵向行间距 `classicRowGap`；原横向 `classicMiddleGap` 已移除）。

## 13. 浮层外观与尺寸自定义：全屏外观编辑器（P2，已完成）

- 原想法（用户提出）：希望允许用户自己拖拽设置音量/亮度 OSD 与手势提示的宽高；曾考虑复用现有全屏定位页面（`MouseTrailForm` + `OverlayPositioning` 会话）拖拽浮层四边/四角改尺寸，或改为“点击某个元素，弹出面板调节”。
- 结论（2026-12-16 用户确认，方案 A）：在 **WebView 内新增一个全屏外观编辑器页面/模态**，把目前散落在设置页的杂乱外观参数收进该编辑器。它**不是**桌面真实覆盖层，不改 C# 宿主浮层会话（`OverlayPositioning` 等保持现状）。
  - 设置页保留精简入口：音量&亮度提示设置页与手势提示设置页各设一个「自定义外观…」入口，两者共用同一个编辑器组件；入口决定初始编辑对象（OSD 或手势提示），编辑器内可切换编辑对象与造型。
  - 编辑器结构：全屏页面覆盖配置界面，中央/一侧为当前浮层（音量/亮度 OSD 与手势提示）按真实比例缩小的实时预览；另一侧按组展示参数卡——「布局」（尺寸/宽高/圆角/内外边距/间距）、「颜色」（背景、文字、轨道、强调色、透明度）、「内容」（字体字号、显示手势路径等）；切换造型（classic / expressive / minimal / fluent 与手势提示）时仅显示对应造型支持的参数组；底部「恢复默认 / 取消 / 保存」。
- 分期：
  - 第一期：仅使用现有配置字段（尺寸、圆角、颜色、透明度、字号、位置等），纯 Web 改动，不碰 C#。
  - 第二期（最终范围）：落地并入的原 #12 子项，按用户澄清最终实现为 classic 纵向行间距 `levelOsd.classicRowGap`（详见第 12 节）；原计划泛称的其它「内外边距 / 元素间距」参数未包含，编辑器已预留扩展位。
- 备选/已评估但不采用：
  - 四边拖拽改尺寸（复用 `start-overlay-positioning` / `overlay-positioning` 会话与 `MouseTrailForm` + `OverlayPositioning`）：记为备选、暂不采用，成本中等偏高（宿主渲染/命中测试/光标/DPI/持久化）。
  - 竞品/替代方案“点击预览元素弹出属性检查器面板”：已评估为成本高，暂不推荐。
- 实施前确认（2026-12-17 已确认）：
  - **形态决策（2026-12-17 用户确认按推荐）**：采用**全屏模态覆盖层**——在 `App.vue` 根部用 fixed 全屏覆盖层盖住整个窗口（含侧栏），不新增路由；理由是流程型一次编辑无需深链接/后退，避免侧栏/外壳/返回键与路由守卫的适配成本。不涉及 C#。
  - 实施需自理：层级 z-index 压过侧栏与全局弹窗；焦点陷阱；Esc 关闭（复用 `CustomSelect` 的 Esc 冒泡处理方式）；进入前设置页 `useUiSettingsDraft` 草稿的 flush/discard；关闭即丢弃编辑器草稿。
  - **入口与共享（2026-12-17 确认）**：音量&亮度提示设置页、手势提示设置页各设一个入口，共用一个全屏编辑器组件；入口带初始编辑对象，编辑器内可切换编辑对象/造型，只显示当前造型支持的参数组。
  - **恢复默认（2026-12-17 确认）**：放在全屏编辑器内，按钮标红（危险操作样式），仅重置当前编辑对象自身参数（不影响另一个对象；跨造型/全部重置不纳入）。
  - **窄屏布局（2026-12-17 确认）**：不整体缩小 UI；仅浮层预览等比缩放。宽屏左右分栏（左侧约 40% 预览、右侧约 60% 参数卡、底部操作栏固定）；窄屏（约 960–1024px 以下）预览压缩到顶部固定区域、参数卡单列滚动，参数卡内部双列到单列响应式；断点与现有窄屏约定保持一致。
- 承接子项（原 #12，最终语义）：新增 classic 纵向行间距参数，允许调节 classic 造型音量/亮度提示顶部内容行（图标+标签+读数）与底部进度条行之间的垂直空隙/留白；需完整配置字段链路并限制在 0–48 DIP、按卡片高度收敛，详见第 12 节。
- 第一期实施记录（2026-12-17，纯 Web，仅现有配置字段）：
  - **架构**：新增共享全屏模态覆盖层 `src/WuGesture.App/Web/src/components/overlay/OverlayAppearanceEditor.vue`，挂载在 `App.vue` 根部（`position: fixed; inset: 0; z-index: 1000`，压过侧栏 30、全局弹窗 20、快速搜索 999 与 Toast 60），不新增路由、不改 C# 宿主浮层会话与 `OverlayPositioning`；路由变化时随其它全局弹层一起关闭并丢弃草稿。编辑器状态放在 `editorState.overlayAppearanceEditorOpen` / `overlayAppearanceEditorTarget`，由 `gestureEditorContext` 提供 `openOverlayAppearanceEditor(target)` / `closeOverlayAppearanceEditor()`。草稿与预览状态在 `composables/useOverlayAppearanceEditor.js`，纯逻辑（对象/重置字段/造型支持度）在 `utils/overlayAppearanceEditor.js`，Esc 拦截纯函数在 `utils/overlayEditorKeyboard.ts`，预览样式与等比缩放换算在 `utils/overlayPreview.js`（从 `useUiSettingsDraft` 抽出共用，设置页预览与编辑器预览同一套逻辑）。
  - **入口与设置页精简**：`LevelOsdSettings.vue` 与 `GestureHintSettings.vue` 各新增「自定义外观…」入口（`customize` 事件），由 `settings/index.vue` 先 `flushPersistDraft()` + `discardPendingPersist()` 再打开编辑器（保证设置页未提交草稿落盘且不吞掉编辑器保存结果）。设置页保留：启用开关、实时预览、自定义入口、屏幕位置偏移/全屏定位（第一期的「外观主题」选择已在 2026-12-17 追加优化中移除，统一收进编辑器）；OSD 页保留测试音量/亮度提示按钮；手势提示页保留 `showGesturePath` 预览展示。搬入编辑器的参数：OSD 颜色（背景/文字/进度条底色/音量强调色/亮度强调色；追加优化后仅 follow 显示色板说明，显式 Fluent 也显示自定义颜色）、背景透明度、显示/淡出时长、自动尺寸/宽高/圆角；手势提示颜色（字体/背景；追加优化后仅 follow 显示色板说明）、背景透明度、显示/淡出时长、字体大小、自动宽度/宽度/高度/圆角、显示手势路径（极简胶囊隐藏该开关）。预览模板抽为 `components/overlay/LevelOsdPreview.vue` 与 `GestureHintPreview.vue`，设置页与编辑器共用。
  - **编辑器交互**：两个入口共用同一编辑器，顶部可切换编辑对象（音量&亮度提示 / 手势提示）与造型（跟随界面风格 / MD3 经典 / Expressive 胶囊 / Fluent 轻量 / 极简胶囊），只显示当前造型支持的参数组；左侧/右侧实时预览按 `buildLevelOsdPreviewStyle` / `buildGestureHintPreviewStyle` 随草稿变化，并用 `computeOverlayPreviewScale` 按预览视口等比缩放（仅缩放预览内容，不缩放 UI）。宽屏左右分栏（`minmax(0,2fr) / minmax(0,3fr)` 约 40/60，底部操作栏固定）；960px 以下预览压缩到顶部固定 220px 区域、参数卡单列滚动、卡内字段双列转单列。
  - **恢复默认 / 保存 / 取消 / Esc / 焦点**：底部操作区「恢复默认」使用 `danger` 危险按钮，点击弹出沿用 `ConfirmDialog` 的确认框；确认后仅重置当前编辑对象的外观/内容字段（`OVERLAY_EDITOR_RESET_FIELDS`），不影响另一个对象、启用状态及屏幕位置偏移，且仍需点击保存才落盘。「保存」通过现有 `editor.saveUiSettings` 链路合并写回两个浮层配置块并关闭；「取消」/关闭按钮/Esc 丢弃编辑器本地草稿并关闭；确认弹窗打开时 Esc 交给确认弹窗自行关闭，不关闭编辑器。Esc 在文档捕获阶段用 `consumeOverlayEditorEscape` `preventDefault` + `stopPropagation` 独占；焦点陷阱在编辑器范围内循环 Tab（确认弹窗打开时交给 `BaseDialog`），打开时记录并聚焦首个可聚焦元素，关闭时归还焦点。
  - **新增/修改文件**：新增 `components/overlay/OverlayAppearanceEditor.vue`、`LevelOsdPreview.vue`、`GestureHintPreview.vue`、`composables/useOverlayAppearanceEditor.js`、`utils/overlayAppearanceEditor.js`、`utils/overlayPreview.js`、`utils/overlayEditorKeyboard.ts`；修改 `App.vue`、`gestureEditor/context/editorState.js`、`gestureEditor/context/gestureEditorContext.js`（及 facade 键测试）、`pages/settings/index.vue`、`pages/settings/components/LevelOsdSettings.vue`、`GestureHintSettings.vue`、`pages/settings/composables/useUiSettingsDraft.js`。
  - **测试与验证（2026-12-17）**：新增 `utils/overlayAppearanceEditor.test.js`、`utils/overlayPreview.test.js`、`utils/overlayEditorKeyboard.test.ts`、`composables/useOverlayAppearanceEditor.test.js`、`components/overlay/OverlayAppearanceEditor.test.ts`（SSR + 源码断言层级/断点）、`pages/settings/components/OverlaySettingsPages.test.ts`（SSR 验证设置页精简与入口）；覆盖两个入口同一编辑器、初始对象、切换对象/造型、参数实时影响预览、恢复默认仅重置当前对象（含确认流程）、保存/取消/关闭丢弃草稿、Esc 拦截与确认弹窗例外、窄屏布局类。前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 43 个测试文件 737 项通过（8 项既有跳过）；`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误，`dotnet format WuGesture.slnx --verify-no-changes` 通过，后端测试 763 项全部通过（后端无代码改动）。
- 第二期实施记录（2026-12-17，并入的 #12，最终为纵向行间距）：
  - **第二期最终范围**：按用户澄清仅落地「classic OSD 纵向行间距」子项 `levelOsd.classicRowGap`（默认 24、范围 0–48，仅 classic 含 follow→classic 生效），详见第 12 节；上一轮短暂实现的横向 `classicMiddleGap` 已整体移除、不保留旧字段；计划中泛称的其它「内外边距/元素间距」参数未实现，编辑器仍通过「对象 × 造型 → 支持参数组/字段清单」预留后续扩展位。
- **2026-12-17 追加优化（四项，已确认并完成）**：
  1. **设置页隐藏外层「外观主题」**：`LevelOsdSettings.vue` 与 `GestureHintSettings.vue` 移除「外观主题」`CustomSelect` 及对应的导入/文案/计算属性（`OVERLAY_APPEARANCE_THEMES`、`isFollowOverlayTheme`、`followsTheme` 等），设置页只保留启用开关、实时预览、定位偏移/全屏定位与「自定义外观…」入口；造型切换统一收敛到全屏外观编辑器，编辑器内切换后仍实时影响预览与参数显隐（`OverlaySettingsPages.test.ts` SSR 断言设置页不再含 `外观主题`/`custom-select` 且保留入口、定位与测试按钮）。
  2. **#12 重做为纵向行间距 `classicRowGap`**：移除上一轮新增的 `classicMiddleGap` 及横向读数收拢逻辑/样式变量/测试，替换为 `levelOsd.classicRowGap`（C# `ClassicRowGap`，默认 24、范围 0–48，按卡片高度动态收敛并保留 8u 底边距；仅 classic 含 follow→classic 生效）。C# `OverlayMetrics` 新增 `ClassicRowGap*` 与 `ClassicRowTop/RowHeight/TrackHeight/BottomMinMargin`，`LevelOsdRenderer.ComputeClassicRowGap`/`DrawClassic` 将进度条定位在顶行下方按行距确定；前端 `LEVEL_OSD_CLASSIC_ROW_GAP`、`computeLevelOsdPreviewMetrics(style,width,height,cornerRadius,classicRowGap,textScale,iconScale)` 同步输出 `trackTop`/`trackBottom`，`overlayPreview.js` 输出 `--osd-track-top`，`LevelOsdPreview.vue` classic 进度条改用 `top`；编辑器「布局」卡滑块标签「行间距」（仅 OSD+classic 显示，纳入恢复默认）。详见第 12 节。
  3. **Fluent 显式造型支持自定义颜色**：仅 `follow`（跟随界面风格）使用界面主题色板；显式 `fluent` 与 classic/expressive/minimal 一样使用用户自定义颜色字段并在编辑器「颜色」组显示控件。C# `Overlay/OverlayThemePalette.cs` 的 `ResolveLevelOsdColors` / `ResolveGestureHintColors` 去掉「显式 fluent 强制 palette」条件，保留 `follow` 且解析为 Fluent 时的色板表面/轨道派生，显式 fluent 自定义分支包含 `Surface/OnSurface/OnSurfaceVariant/Track/Accent/AccentContainer/OnAccentContainer/BadgeContainer/OnBadgeContainer` 全部角色；前端 `overlayPreview.js` 的 `usesPalette = follow`，显式 fluent 背景/轨道/文字/强调色走自定义字段；`overlayAppearanceEditor.js::resolveOverlayEditorSupport` 改为 `usesPaletteColors = followsTheme`、`supportsCustomColors = !followsTheme`，编辑器提示文案改为「跟随界面风格：颜色随当前界面配色与浅/深色自动切换…」/「当前使用自定义颜色…」，不再出现「Fluent 造型取用界面色板」。
  4. **OSD 文字/图标大小缩放**：手势提示 `fontSize` 已在编辑器「内容」卡可调（保持）；为音量/亮度 OSD 新增 `levelOsd.textScale` 与 `levelOsd.iconScale`（C# `TextScale`/`IconScale`，int 百分比，默认 **100**，初版范围 70–140，后在最终定制放宽为 **25–400**），作为相对各造型预设尺寸的缩放系数：`textScale` 缩放标签/读数文字（classic/expressive/fluent/minimal 全部生效），`iconScale` 缩放 classic/fluent/minimal 图标与 expressive 圆形及内部图标；四种造型默认观感不变。安全收敛：classic/fluent/minimal 在文字放大时同步扩宽读数预留区（`readingWidth = base × max(1, textScale)`），缩小时保持原预留宽度；expressive 圆形图标按可用纵向空间收敛并下移读数、读数限制在进度条上方；C# 与前端预览使用同一公式。契约/默认/limits/归一化（C# `GestureConfigNormalizer`、前端 `normalizers/levelOsd.js`）、`UiContractConsistencyTests`、编辑器「布局」卡新增「文字大小」「图标大小」滑块（仅 OSD 显示；初版 `70–140%`，最终定制改为 `25–400%`）、恢复默认纳入 `textScale`/`iconScale` 全部贯通。
  - **本轮新增/修改文件**：C# `Configuration/GestureUiSettings.cs`、`DefaultGestureConfig.cs`、`GestureConfigNormalizer.cs`、`Overlay/OverlayMetrics.cs`、`Overlay/OverlayThemePalette.cs`、`Overlay/LevelOsdRenderer.cs`；测试新增 `tests/WuGesture.App.Tests/Overlay/LevelOsdClassicRowGapTests.cs`（替代并删除旧 `LevelOsdClassicMiddleGapTests.cs`），更新 `Overlay/OverlayFluentTests.cs`、`Contracts/UiContractConsistencyTests.cs`。前端 `constants/gestureEditorUiDefaults.js`、`gestureEditorLimits.js`、`uiContract.snapshot.json`、`utils/normalizers/levelOsd.js`、`utils/overlayAppearance.js`、`utils/overlayPreview.js`、`utils/overlayAppearanceEditor.js`、`components/overlay/LevelOsdPreview.vue`、`components/overlay/OverlayAppearanceEditor.vue`、`pages/settings/components/LevelOsdSettings.vue`、`GestureHintSettings.vue`；测试更新 `gestureEditorNormalizers.test.js`、`overlayAppearance.test.js`、`overlayPreview.test.js`、`overlayAppearanceEditor.test.js`、`useOverlayAppearanceEditor.test.js`、`OverlayAppearanceEditor.test.ts`、`OverlaySettingsPages.test.ts`。
  - **测试与验证（2026-12-17 追加优化后）**：前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 43 个测试文件 742 项通过（8 项既有跳过）；`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误，`dotnet format WuGesture.slnx --verify-no-changes` 通过，后端测试 773 项全部通过。覆盖：classic 行间距默认 24/边界收敛/短卡片不溢出/其它造型忽略、四造型文字与图标缩放像素变化及安全边界、显式 fluent 自定义颜色（OSD/提示全部色角色）与 follow+fluent 色板、设置页移除外观主题、编辑器显隐/重置/实时预览、契约快照边界与默认值。
- **2026-12-17 最终定制（用户确认，四项，已完成）**：
  1. **三对象完全独立编辑与配置拆分**：`uiSettings.levelOsd` 改为 `{ enabled, volume, brightness }`——`enabled` 为设置页「显示音量/亮度提示」总开关；`volume` / `brightness` 各为完整卡片 `LevelOsdCardUiSettings`（字段：`displayDurationMs`、`fadeDurationMs`、`backgroundColor`、`backgroundOpacity`、`textColor`、`trackColor`、`accentColor`、`width`、`height`、`cornerRadius`、`autoSize`、`appearanceTheme`、`classicRowGap`、`textScale`、`iconScale`、`offsetX`、`offsetY`；默认强调色音量 `#64C8FF` / 亮度 `#FFC828`，其余默认值同旧共享默认），旧的 `volumeColor`/`brightnessColor`/`volumeOffsetX`/`brightnessOffsetX`/扁平字段全部移除；`gestureHint` 保持独立。编辑器顶部改为三项：`音量提示`、`亮度提示`、`手势提示`，各自预览与参数互不影响；OSD 设置页入口初始选音量提示，手势提示页入口初始选手势提示，编辑器内可切换三项。C# `LevelOsdRenderer`/`OverlayThemePalette.ResolveLevelOsdColors`/`OverlayPositioningTargets`/`MainForm`/`GestureConfigNormalizer`/`DefaultGestureConfig`/`GestureUiSettings` 与前端默认值/limits/normalizer/预览/设置页/编辑器/契约快照全部按卡片读取。**不保留旧字段迁移兼容分支**；对用户本机配置 `C:/Users/illusionary/AppData/Roaming/WuGesture/wugesture.settings.json` 做了一次性迁移：先备份为同目录 `wugesture.settings.json.bak-20261217-122828`，解析旧 `levelOsd` 后把共享字段复制到 `volume`/`brightness`（强调色与偏移分别取旧音量/亮度字段），保留 `enabled` 及文件其它全部内容，临时文件原子替换写回并二次解析 + 逐项校验通过；最终代码中已确认无旧 `levelOsd` 扁平字段读取/迁移逻辑。
  2. **每行「重置」取代自动尺寸与全局恢复默认**：编辑器移除全局「恢复默认」按钮与「自动尺寸」开关；布局卡顶部提供当前编辑对象的「重置」按钮（`data-editor-reset`），经 `ConfirmDialog` 确认后仅重置当前对象的外观/内容参数（恢复默认颜色、造型、宽高与 `autoSize=true`、行间距、文字/图标缩放等），不影响另外两个对象、总开关与位置偏移。手动拖动宽/高滑块时自动把当前卡片 `autoSize` 置为 `false` 使用自定义尺寸；`autoSize` 仍保留在配置中供预设尺寸逻辑使用，但编辑器不直接暴露开关。
  3. **测试按钮移入编辑器底部 + `preview-gesture-hint`**：`LevelOsdSettings.vue` 移除「测试音量提示 / 测试亮度提示」footer 按钮；全屏编辑器底部左侧新增三个测试按钮（`测试音量提示`、`测试亮度提示`、`测试手势提示`），右侧保留「取消」「保存」。音量/亮度复用 `preview-level-osd` 消息；手势提示新增 WebView 入站消息 `preview-gesture-hint`（`WebViewMessageTypes.PreviewGestureHint`、`MainForm.PreviewGestureHint`、契约快照、前端 `WEBVIEW_MESSAGE_TYPES.previewGestureHint`、`useGestureConfigPersistence.previewGestureHint`、context facade 暴露），后端用当前已保存/生效配置调用 `MouseTrailForm.ShowGestureHint("示例手势", Cursor.Position, autoHide: true, "↗")` 弹出真实手势提示。
  4. **缩放范围 25–400% 与渲染保护**：`levelOsd.<card>.textScale` / `iconScale` 契约范围与滑块改为 **25–400**（默认 100），C# `OverlayMetrics.LevelOsd*ScaleMin/Max=25/400`、`GestureConfigNormalizer` 与前端 limits/normalizer/编辑器滑块同步。渲染/预览侧增加保护：`OverlayMetrics.LevelOsdRenderScaleMax = 150`，C# `ResolveRenderScaleFactor` 与前端 `LEVEL_OSD_SCALE.renderMax = 150` 将实际生效缩放收敛到 25–150%，超出部分不再继续放大（配置值与滑块仍完整保留 25–400）；classic/fluent/minimal 文字放大时同步扩宽读数预留区；expressive 圆形图标按纵向可用空间与卡片宽度双重收敛并下移读数、读数限制在进度条上方，保证极端值不溢出/不崩溃/不严重重叠。
  - **本轮修改文件**：C# `Configuration/GestureUiSettings.cs`、`DefaultGestureConfig.cs`、`GestureConfigNormalizer.cs`、`Overlay/LevelOsdRenderer.cs`、`Overlay/OverlayMetrics.cs`、`Overlay/OverlayThemePalette.cs`、`Overlay/OverlayPositioning.cs`、`Overlay/MouseTrailForm.cs`、`Application/MainForm.cs`、`Application/WebViewMessageTypes.cs`；测试 `Overlay/LevelOsdClassicRowGapTests.cs`、`Overlay/OverlayFluentTests.cs`、`Configuration/GestureConfigNormalizerTests.cs`、`Contracts/UiContractConsistencyTests.cs`，新增 `Overlay/OverlayRenderingCollection.cs` 串行化共享 GDI 图标的渲染测试避免并发 GraphicsPath 冲突。前端 `constants/gestureEditorUiDefaults.js`、`gestureEditorLimits.js`、`uiContract.snapshot.json`、`gestureEditorOptions.js`、`utils/normalizers/levelOsd.js`、`utils/normalizers/overlay.js`、`utils/overlayAppearance.js`、`utils/overlayPreview.js`、`utils/overlayAppearanceEditor.js`、`composables/useOverlayAppearanceEditor.js`、`components/overlay/LevelOsdPreview.vue`、`OverlayAppearanceEditor.vue`、`pages/settings/components/LevelOsdSettings.vue`、`pages/settings/index.vue`、`pages/settings/composables/useUiSettingsDraft.js`、`gestureEditor/modules/useGestureConfigPersistence.js`、`gestureEditor/context/gestureEditorContext.js` 及对应测试/契约快照。
  - **测试与验证（最终）**：前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 43 个测试文件 742 项通过（8 项既有跳过）；`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误，`dotnet format WuGesture.slnx --verify-no-changes` 通过，后端测试 773 项全部通过。覆盖：新 schema 默认值/独立夹紧/无旧字段兼容、三对象编辑器切换/预览/保存/取消/重置仅当前项、每行重置与手动宽高转自定义尺寸、底部三个测试按钮及 `preview-gesture-hint` 消息与契约、classic 行间距、Fluent 显式自定义颜色、四造型缩放 25–400% 与 150% 渲染上限安全收敛。
- 状态：已完成（第一期 + 第二期 + 2026-12-17 追加优化与最终定制；所有计划内待办均已完成，#8 与「其它低优先遗留」保持搁置）。

## 14. 启动动画图标居中问题（P2，已完成）

- 现象：应用启动时的启动动画/启动画面图标不在屏幕正中心。
- 期望（用户确认方向）：启动图标固定显示在**屏幕正中心**（不随窗口位置/尺寸/内容布局偏移）。
- 方案（2026-12-17 用户确认）：图标落在启动窗口所在屏幕的物理 `Bounds` 中心（主屏 `Screen.PrimaryScreen.Bounds`，或多屏时启动窗口当前所在屏的 `Bounds` 中心），不随主窗口位置/尺寸/内容布局偏移，也不受任务栏 `WorkingArea` 影响；DPI 取目标屏。
- 根因：
  - 旧 `BootSplashForm.UpdatePlacement()` 以 `ownerForm.Bounds`（最小化时退化为 `screen.WorkingArea`）为锚点再 `Clamp` 到工作区，图标因此跟随主窗口位置/尺寸并被任务栏工作区推开。
  - 旧 `dipScale` 取 `ownerForm.DeviceDpi`，窗口尺寸与绘制缩放未按目标屏 DPI 换算。
- 实现（2026-12-17）：
  - 新增纯计算 `src/WuGesture.App/Application/BootSplashPlacement.cs`（`WuGesture.App`）：输入目标屏物理 `Rectangle bounds` 与 DPI，输出窗口尺寸与左上角位置；边长 = `round((LogoSizeDip + 2*PaddingDip) * dpi / 96)`（212 DIP，`MidpointRounding.AwayFromZero`，非正 DPI 回退 96），左上角以 `bounds` 中心向下取整定位，不夹紧到 `WorkingArea`，支持负坐标副屏；`LogoSizeDip` / `PaddingDip` 常量迁入此处由窗体共享。
  - `BootSplashForm.cs` 构造与逐帧渲染都重新解析目标屏（优先 `Screen.FromControl(ownerForm)`，主窗口已释放/未创建句柄/取屏失败时回退 `Screen.PrimaryScreen`）及该屏 DPI（优先 `GetDpiForWindow(ownerForm.Handle)`，回退 `GetDpiForMonitor` + `MonitorFromPoint`，再回退 96），经 `BootSplashPlacement.Calculate` 设置位置和尺寸；显示器/DPI 变化时重建画布并同步 `dipScale`，再交给原有 `UpdateLayeredWindow` 绘制；不再读取 `ownerForm.Bounds` / `WorkingArea`，也不再 `Clamp`，动画与淡出逻辑不变。
  - 新增 `tests/WuGesture.App.Tests/Application/BootSplashPlacementTests.cs`：覆盖 96 DPI 居中、忽略任务栏 `WorkingArea`、负坐标副屏（左/上/左上）、DPI 108/120/144/192 缩放后仍居中与半点取整、多种屏幕尺寸、小于窗口的屏幕不夹紧、非正 DPI 回退 96。
- 验证：`dotnet build WuGesture.slnx -c Debug` 构建成功；`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build --filter BootSplash` 33 项全部通过（含既有 `BootSplashAnimationTests` 与新增 `BootSplashPlacementTests`）；App 测试全量 716 项全部通过。
- 状态：已完成。

## 15. 图标风格新增「默认」选项：默认空心、选中实心（P2，已完成）

- 需求（2026-12-17 用户提出）：在图标风格中新增一个「默认」选项——**默认状态（未选中）图标为空心（线性 outline），选中/激活后自动变为实心（filled solid）**；原有的两个手动选项「线性」「填充」保持不变。
- 确认决策（2026-12-17）：
  - 选项列表保留现有 `auto`「跟随界面风格」、`line`「线性」、`filled`「填充」，在前面新增 `default`「默认」，共四项；`default` 作为 `appearance.iconVariant` 的新默认值（旧配置已有的 `auto` / `line` / `filled` 继续有效，不写迁移）。
  - 语义：`default` 下普通/未选中图标为 `line`，带选中/激活状态的导航/列表当前项使用 `filled`；用户手动选择 `line` / `filled` 时全局强制对应变体；`auto` 继续按界面风格映射（MD3 经典→line，Expressive/Fluent→filled）。
  - 选中态覆盖范围：**导航 / 列表**（侧栏固定导航、分类/应用/边缘/设置分组与子项、关于/备份链接当前页，以及选择器与设置页中有明确选中态的图标项）；无选中语义的装饰/操作图标保持空心线性。
- 实现记录（2026-12-17）：
  - **变体解析（`theme/iconVariant.ts`）**：`IconVariantPreference` 扩展为 `'default' | 'auto' | 'line' | 'filled'`，`DEFAULT_ICON_VARIANT_PREFERENCE = 'default'`；`normalizeIconVariantPreference` 白名单四值、空白/大小写宽松、非法回落 `default`；`resolveIconVariant(uiStyle, explicitVariant, preference, selected)` 与 `resolveCurrentIconVariant(explicitVariant, selected)` 新增选中态参数；优先级为显式 `AppIcon variant`（`line`/`filled`）> 手动偏好 `line`/`filled` > `default`（`selected ? 'filled' : 'line'`）> `auto` 按界面风格映射。首屏缓存 `wugesture.icon-variant.v1` 可缓存 `default`/`auto`/`line`/`filled`，无缓存或非法缓存回落 `default`；`useAppearanceTheme` 监听 `appearance.iconVariant` 并照常同步。
  - **`AppIcon.vue`**：新增 `selected?: boolean` prop（默认 `false`），通过 `resolveCurrentIconVariant(props.variant, props.selected)` 解析并保持响应式；显式 `variant` 仍最高优先级，`auto` 忽略 `selected`。
  - **导航/列表调用点覆盖**：新增 `components/sidebar/sidebarSelection.js`（`isSidebarLinkActive` 按 `router.resolve` 与当前路径精确比较）并在以下调用点传入 `selected`：`SidebarFixedNavigation` 当前固定导航项（全局/动作库/排除项）；`SidebarSettingsSection` 当前激活分组标题与当前设置子项；`SidebarCategorySection` 当前分类分组标题与当前分类项（按路由参数匹配）；`SidebarApplicationSection` 当前程序分组标题（程序条目本身使用应用图标 `img`/首字回退，无 `AppIcon`）；`SidebarEdgeSection` 当前边缘分组标题与当前子项；`SidebarAboutLink`、`SidebarBackupLink` 当前页。列表/选择器与选项：`ProgramPickerDialog`、`ActionPickerDialog`、`CustomSelect` 的选中项对勾图标，`PalettePresetGrid` 当前色板对勾，以及主题&外观页明暗模式单选按钮内的 `monitor/sun/moon` 图标。手势规则方向箭头、按钮操作图标、弹窗装饰图标等无选中语义的图标保持不变；排除项/动作库/手势列表行内没有使用 `AppIcon` 的行图标，未涉及。
  - **设置页（`pages/settings/theme/index.vue`）**：选项顺序改为「默认」「跟随界面风格」「线性」「填充」；`auto` 仍显示 `（当前：线性/填充）`；卡片说明补充「默认」空心/选中实心语义与导航/列表范围；底部「当前实际生效」在 `default` 下显示「默认（未选中空心，选中/激活后实心）」，`auto` 显示当前映射，`line`/`filled` 显示对应名称。
  - **配置与契约**：C# `GestureConfigContract.IconVariants` 新增 `Default = "default"`，`AppearanceUiSettings.IconVariant` 默认改为 `Default`，`GestureConfigNormalizer.NormalizeAppearanceIconVariant` 允许 `default`/`auto`/`line`/`filled`、非法/空值回落 `default`，`WebViewRulesPayloadFactory` 按字段下发无需改动；前端 `DEFAULT_UI_SETTINGS.appearance.iconVariant = 'default'`、`ICON_VARIANT_PREFERENCES = ['default', 'auto', 'line', 'filled']`、`normalizers/appearance.js` 白名单同步，`uiContract.snapshot.json` 的 `enums.iconVariants` 与 `uiDefaults.appearance.iconVariant` 更新为 `default`。
  - **测试**：前端更新 `theme/iconVariant.test.ts`（四值归一化与 `default` 回落、`default` 空心/选中实心、`auto` 风格映射忽略选中态、手动覆盖、显式优先、缓存 `default`/旧 `auto`/非法清理、界面风格切换响应式）、`components/ui/AppIcon.test.ts`（默认空心、`selected` 实心、显式 `variant` 优先、`auto` 忽略选中态、手动覆盖与切换偏好）、`utils/gestureEditorNormalizers.test.js`（白名单含 `default`、默认/非法回落 `default`），新增 `components/sidebar/sidebarSelection.test.js`（当前路径/命名路由参数匹配），并确认 `gestureEditorPayloads.test.js`、`uiContract.test.js` 通过；后端更新 `GestureConfigNormalizerTests`（默认 `Default`、接受 `default`/`auto`/`line`/`filled`、非法与 null 回落 `Default`）、`GestureConfigStoreTests`（旧配置缺省 `Default`、已保存 `filled` 保留）、`WebViewRulesPayloadFactoryTests`（默认下发 `default`、配置值透传），`UiContractConsistencyTests` 契约枚举/默认值随快照通过。
  - **验证（2026-12-17）**：前端 `pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 44 个测试文件 749 项通过（8 项既有跳过）；`dotnet build WuGesture.slnx -c Debug` 0 警告 0 错误，`dotnet test tests/WuGesture.App.Tests/WuGesture.App.Tests.csproj -c Debug --no-build` 775 项全部通过，`dotnet format WuGesture.slnx --verify-no-changes` 通过。
- 状态：已完成（2026-12-17）。

## 16. 手势提示弹窗内容上限提高与超长随机内容替换（P2，待办）

- 需求（2026-12-17 用户提出）：
  1. **内容上限约 10 → 最大 20**：目前手势提示（内容）弹窗大约只能记录/显示约 10 个字符大小的内容，改为最大 20 个字符。实施时需先定位当前“约 10”限制的实际来源（动作名称输入框/归一化截断，或弹窗宽度/字号导致的省略显示），按实际来源调整或放宽到 20。
  2. **超过 20 时的随机内容替换（后续菜单/配置项）**：当内容超过 20 个字符时，准备增加一个菜单/配置项，把弹窗内容替换为用户设置的随机数组中的一项。用户目前想到的示例短语：
     - `你是故意找碴是不是？`
     - `你干嘛~哈哈~哎哟~`
- 待细化（实施前确认）：
  - 菜单/配置入口位置（设置页、手势提示外观相关页或其他菜单）与交互；随机数组的编辑方式、条数/长度限制、为空或全部非法时的回退。
  - 触发判定：超过 20 是基于原始动作名称还是最终显示文本；`showGesturePath`、未匹配方向箭头预览（`ShowDirectionSymbols`）、边缘/滚动/轮播等提示是否也参与替换，还是仅手势动作名称提示。
  - 随机抽取时机与持久化（每次显示重新随机 / 每次手势随机一次）、是否影响后续录制/识别回传的原始动作名称。
  - 配置链路：新增字段及前后端模型/归一化/契约快照/导出导入/测试同步；如涉及弹窗渲染宽度或省略规则同步调整 C# `GestureHintRenderer` 与前端预览。
- 状态：待办（2026-12-17 新增，待实施）。

## 其它低优先遗留（2026-12-17 搁置）

- 以下条目暂搁置，不排期。
- Expressive 窄屏（<960px）命令列并入第二行的折行结构未做。
- `EdgeActionSection` 仍无空态。
- 侧栏页脚帮助入口仍为文字 `?`，图标库暂无合适图标。
- 设置页少量装饰性预览尺寸（色板 22px、预览圆点 14px）未纳入规格 token。
