# Web 项目结构

这是 `src\WuGesture.App\Web` 的项目地图。修改 Web 前端页面、路由、组件、样式、构建配置或 WebView 消息时，先阅读并按需同步更新这里。

## 概览

这是 WuGesture 的 Vite + Vue 3 前端工程，由桌面宿主通过 WebView2 加载。它负责规则编辑、分类和程序管理、边缘操作配置，以及轨迹线和提示窗外观设置。

## 根目录

```text
src\WuGesture.App\Web
├─ index.html
├─ package.json
├─ pnpm-lock.yaml
├─ pnpm-workspace.yaml
├─ tsconfig.json
├─ uno.config.js
├─ vite.config.js
├─ PROJECT_STRUCTURE.md
├─ node_modules
└─ src
```

根目录重要文件：

- `index.html`：Vite 入口 HTML，页面标题为 `WuGesture`，只保留铺满窗口的 `#app` 和主题背景色。Vue 挂载前的空窗期改由宿主的透明启动动画窗口负责（`Application\BootSplashForm.cs`）；动画期间主窗口是隐藏的，所以页面是在后台加载和绘制，等 `ui-ready` 到来后宿主才显示窗口并淡出动画，页面内不再有骨架或旋转弧，因此不会出现“动画停在半路”的问题。
- `package.json`：前端工程依赖与脚本；`format` 和 `format:check` 使用本地 Prettier 按仓库根目录的 `.prettierrc.json` 格式化或校验前端源码，`test` 使用 Vitest 运行前端单元测试，`typecheck` 先用 `vue-tsc --noEmit` 检查 `.ts` / `.d.ts` / `.vue`，再用 `vue-tsc -p tsconfig.checkjs.json --noEmit` 检查 `src\constants` 与 `src\utils` 的 `.js`。
- `pnpm-lock.yaml`：锁定依赖树。
- `pnpm-workspace.yaml`：工作区配置，并放行 `@parcel/watcher` 的本地构建脚本，避免非交互环境下依赖安装中断。
- `tsconfig.json`：TypeScript / Vue 类型检查配置；`allowJs: true` 且 `checkJs: false`，只检查 `src` 下的 `.ts`、`.d.ts` 和 `.vue`，这正是 `pnpm typecheck` 的第一份配置，存量 `.js` 由第二份配置单独覆盖。`@/*` 指向 `src/*`，`@resources/*` 指向桌面宿主的 `Resources/*`。原 `jsconfig.json` 已被该文件取代。
- `tsconfig.checkjs.json`：分阶段开启的 JS 类型检查配置，继承 `tsconfig.json`，第一阶段的 `include` 只包含 `src\constants` 与 `src\utils` 的 `.js`（`checkJs: true`，并关闭 `noImplicitAny` 以避免存量代码大量隐式 any 报错）；`pnpm typecheck` 会依次运行两份配置，后续可把 `gestureEditor` 等目录加入 `include`。
- `uno.config.js`：UnoCSS 配置；颜色统一映射到 `--md-sys-color-*` 语义令牌，shortcut 里不再出现写死的 rgba 色值。`shortcuts` 只保留 `section-head`，`page-stack` / `section-title` / `section-actions` 的权威定义在 `styles\_components.scss`，Uno 不再生成同名 shortcut，避免两套规则按加载顺序竞争级联。
- `vite.config.js`：Vite 构建配置，包含 `vite-svg-loader`、UnoCSS Vite 插件，以及 `@` 到 `src`、`@resources` 到桌面宿主 `Resources` 目录的路径别名。`vite-svg-loader` 的 SVGO 配置覆盖了 `removeViewBox`，保证 24×24 图标（Fluent Regular / Filled 两套）在按 CSS 缩放到 16px 等尺寸时仍能等比缩放。`test.server.deps.inline` 把 `@material/material-color-utilities` 交给 Vite 解析，规避 0.4.0 包内无扩展名相对导入在 Node ESM 下无法加载的问题。`rawSourcePlugin` 提供 `virtual:raw-source?path=<相对路径>&raw` 虚拟模块，按源码文本返回仓库文件，供对比度测试读取 `_color.scss` 的真实令牌（`.scss` 直接 `?raw` 导入会被 CSS 管线接管并返回空字符串）。
- `PROJECT_STRUCTURE.md`：当前 Web 子项目地图。
- `node_modules`：本地依赖目录，不纳入源码维护。

## Source Structure

```text
src
├─ main.js
├─ App.vue
├─ env.d.ts
├─ router
├─ styles.scss
├─ styles
├─ theme
├─ types
├─ assets
├─ components
├─ composables
├─ constants
├─ gestureEditor
├─ icons
├─ utils
└─ pages
```

- `src\main.js`：Vue 应用入口，加载全局样式与插件并挂载应用；挂载前调用 `applyCachedScheme()`、`applyCachedUiStyle()` 和 `applyCachedIconVariant()` 用上次生成的色板、界面风格与图标风格偏好覆盖静态基线，避免首屏闪回默认蓝、默认风格或图标变体。路由定义集中在 `router` 目录。
- `src\router\index.js`：创建 hash 路由实例。
- `src\router\routes\index.js`：组合基础页面、作用域、边缘操作和设置路由模块；页面组件和嵌套路由承载组件均通过动态 `import()` 懒加载。
- `src\router\routes\scopeRoutes.js`：分类和程序动态子路由。
- `src\router\routes\edgeRoutes.js`：触发角、摩擦边、边缘滚动和边缘点击子路由。
- `src\router\routes\settingsRoutes.js`：各设置项子路由；`settings/backup` 为合并后的「备份&恢复」页，旧 `settings/config`、`settings/webdav` 重定向到该页，旧 `settings/update` 重定向到 `/about`。
- `src\env.d.ts`：Vite 客户端类型引用与 `*.svg`、`*.svg?component` 模块声明；后续 TypeScript 文件可直接导入 SVG，无需重复声明。
- `src\App.vue`：侧栏/页面工作区、路由切换过渡和全局弹窗挂载（另在根部挂载全屏模态外观编辑器 `components\overlay\OverlayAppearanceEditor.vue`，开关与初始编辑对象来自 `editor.state.overlayAppearanceEditorOpen` / `overlayAppearanceEditorTarget`，覆盖整个窗口含侧栏，不新增路由）；窗口标题栏由桌面宿主在 WebView 上方自绘（不进入前端页面），分类/程序侧栏操作和主题状态由组合式函数协调。全局弹窗统一挂载在 `components\app\AppGlobalDialogs.vue`，实例（`quickSearch`、`sidebarScope`、`useWelcomeFlow`、`useExistingProgramPicker`）仍由 `App.vue` 创建后按 props/事件传入，避免重复调用组合式函数导致状态分裂。首次启动引导由 `useWelcomeFlow` 负责：只在 `state.hostConfigLoaded` 为 true 且 `uiSettings.onboarding.welcomeCompleted` 为 false 时自动弹出，每个会话最多一次；帮助弹窗由侧栏底部「?」打开。全局弹窗不会随页面卸载，因此 `App.vue` 在路由路径变化时统一关闭应用选择器（含嵌套的已有程序选择器）、手势规则编辑器、快速搜索、帮助弹窗和分类/程序新增弹窗，避免切换页面后残留；分类/程序的重命名弹窗不随路由变化关闭（双击侧栏条目本身可能顺带触发一次导航，关闭会让刚打开的弹窗一闪而过），只由弹窗自己的取消/确认关闭；删除手势后触发的“是否从动作库删除”确认框也会随路由切换关闭；欢迎引导和更新弹窗属于全局流程，不受路由切换影响；恢复默认设置的确认弹窗属于设置页，随页面卸载自动关闭。`App.vue` 在配置和初始路由都就绪后由 `useUiReadyNotification` 调用 `editor.notifyUiReady()` 向宿主发送 `ui-ready`：正常情况下等浏览器真的画出两帧再发，宿主重建 WebView2 时窗口藏在启动动画下面、动画帧可能被节流，所以另有 200 ms 兜底定时器保证一定会发出去。根容器 `.app-shell` 通过 `utils/windowChrome.js` 的 `resolveAppShellClasses(editor.state.uiSettings, editor.state.isWindowMaximized)` 绑定 `app-shell--frameless`（仅标记隐藏标题栏）与 `app-shell--content-rounded`（仅非最大化）：左侧边栏始终贴左/贴顶/贴底、直角、不内缩、不参与圆角，只有右侧主内容容器 `.app-shell__content` 做四角 8px 圆角（随自身纵向滚动容器裁切，外层 `.app-shell` 底色 `--wg-sidebar-surface` 让圆角与留白可见），3px 留白只留在应用最右侧（`.app-shell--content-rounded { padding-right: 3px }`）；该效果在标题栏显示与隐藏两种模式下都生效，最大化时移除内容圆角与留白贴满屏幕。
- `src\icons\appIcons.js`：界面图标的唯一显式注册表，每个图标键映射 `{ line, filled }` 两套 Vue 组件（47 个键，两套资源均来自 Fluent UI System Icons，见 `assets\fluent\NOTICE.md`）。导出只读的 `appIcons`、`APP_ICON_NAMES`、`FALLBACK_APP_ICON`（`circle-dashed`）、`ICON_VARIANTS` 和 `getAppIcon(name, variant)`（未知图标名回退 `circle-dashed`，未知变体回退线性）；供 `AppIcon` 按名称与变体查找。`appIcons.test.ts` 校验 47 个键齐全、`line` / `filled` 组件均有效、未知名称与变体回退，并用 `?raw` glob 校验 `assets\fluent\regular` 与 `assets\fluent\filled` 两套 SVG 文件存在、非空、`viewBox="0 0 24 24"`、仅使用 `currentColor`。
- `src\styles.scss`：全局样式入口，只负责按顺序 `@use` 令牌层、基础样式、共用组件类、界面风格层和 Toast 覆盖；新增样式不要直接追加到这个文件。
- `src\styles\tokens\`：MD3 设计令牌与列表/布局语义令牌层，按 `_color`、`_typescale`、`_shape`、`_spacing`、`_control`、`_elevation`、`_motion`、`_state`、`_aliases`、`_list`、`_layout` 拆分，并由 `_index.scss` 按此顺序统一 `@use`（`_control` 与 `_list`、`_layout` 位于基础令牌与旧别名之间/之后）。`_color` 的浅色/深色角色值由 `@material/material-color-utilities` 0.4.0 以 seed `#529EF1` / Tonal Spot 生成，作为首屏兜底；运行时由 `<style id="md-scheme">` 覆盖。`_motion` 提供 standard / emphasized 两族缓动和 short / medium / long 三档时长（官方 MD3 emphasized 为多段三点曲线，CSS 规范标注 N/A 并以 standard 回退，故 `--md-sys-motion-easing-emphasized` 保持与 standard 相同数值并在注释说明，不自行换算近似值），并在 `prefers-reduced-motion: reduce` 下把三档时长归零，因此组件过渡必须引用令牌而不是写死毫秒。`_spacing.scss` 的 `--md-sys-size-*` 统一为桌面密度 -1 的控件高度尺度：按钮 md 40 / sm 32、图标按钮页面级 40 / 行内 36 / 紧凑 32、单行输入标准 40（`--md-sys-size-field-height`，另保留 `--md-sys-size-field-height-lg: 48px` 仅作显式大号表单字段，组件里不再散写 36/42/48）；`_control.scss` 在其上提供通用控件语义变量：`--wg-control-height-*`、`--wg-icon-size-sm/md/lg`（16/20/24 三档图标）、`--wg-icon-button-size-*`、`--wg-button-*`、`--wg-field-*`（40 高、8 圆角、`outlineVariant` 描边、`surfaceContainerHighest` 底、hover 6% 提亮、focus 主色描边 + 1px 内嵌环、`control-field` mixin）、`--wg-checkbox-*` / `--wg-switch-*`、`--wg-dialog-*`（无描边 28 圆角、24 内边距、`surfaceContainerHigh` 面板、`calc(100vh - 48px)` 最大高度、head/body/footer 间距、遮罩）、`--wg-dialog-block-*`（弹窗内部色块：`surfaceContainer` / `surfaceContainerLow`、16 圆角、上下/左右留白与分组间距）、`--wg-dialog-option-*`（弹窗/选择器选项行：默认连续行无分割线、实色 `surfaceContainerHighest` hover、`secondaryContainer` 选中/键盘高亮）、`--wg-tooltip-*` 与 `--wg-scrollbar-*`；圆角只映射到 `--md-sys-shape-corner-*`（输入/行内控件 small 8、卡片 large 16、弹窗 extra-large 28、按钮/胶囊 full、徽章/键帽 extra-small 4）。`_aliases.scss` 把 旧变量映射到新令牌，保证存量组件零改动。`_list.scss` 定义 `--wg-list-*`、`--wg-list-cell-*`、`--wg-row-*`（通用行高/内边距/图标/标题副标题/选中态/缺失角标）、`--wg-sortable-*`（可排序分类行的把手、圆形序号、上移下移按钮）、`--wg-keycap-*` 列表语义变量。默认「MD3 经典」基线为零装饰线：列表容器/表头/表体表面透明、`--wg-list-border-width: 0px`、`--wg-list-border-color: transparent`、`--wg-list-radius: 0px`，表头保留 12/16 次要色文字与列对齐，行底部分割线透明；行 `--wg-list-row-hover-surface` / `--wg-list-row-focus-surface` 统一为整行实色 `surface-container-high`（与卡片 `surface-container` 形成一阶），仅选中行（`data-row-state="selected"`）沿用 `--wg-list-row-overlay-color` 与 `--wg-list-row-hover-opacity` 叠加薄状态层；内联名称输入 `--wg-list-inline-field-hover-surface: transparent`（避免与行悬停叠灰块）、聚焦底 `surface-container-highest` + 2px primary 底边；`--wg-row-action-opacity` 为常显操作（默认 1），新增 `--wg-row-action-danger-opacity: 0` 给删除类危险操作默认透明占位；手势方向箭头取图标 16 档（`--wg-list-arrow-size: var(--wg-icon-size-sm)`；Fluent 箭头为填充路径，不再需要旧 `--wg-list-arrow-stroke-width` 描边加粗）；行内操作 `--wg-row-action-size` 等同 `IconActionButton` 行内 36 档（图标 20，不再单独覆盖 18）；列表行前置图标统一为 32 无底色块容器（`--wg-row-icon-size: 32px`、`--wg-row-icon-surface: transparent`、`--wg-row-icon-radius` 保留，图片取 `.app-icon` 的 `--wg-icon-size-lg` 24）；可排序分类行只保留拖动手柄与圆形序号令牌（`--wg-sortable-action-*` 与 `--wg-list-usage-button-*` 已随文字按钮、自绘引用按钮移除）；空态 `--wg-list-empty-border-width: 0px`、无描边、`surface-container-low` 纯色块（inline 透明）；键帽 `--wg-keycap-border-width: 0px` 去描边、底色 `surface-container-highest`、主/次文字均降为 `on-surface-variant`；并保留列宽、行高、表头与单元格尺寸/圆角/内边距、`--wg-list-inline-field-font-*` 字号/行高/字重、EmptyState 组件的 panel/compact/inline 空态尺寸与排版变量，以及表格式行与通用行共用的 `list-row-state-layer` mixin（默认非选中行 hover 整行实色、选中行只叠加状态层）。`_layout.scss` 定义 `--wg-focus-ring-*`、`--wg-icon-action-button-*`（通用图标操作按钮 36px/20px 图标，另提供 compact 32 与 page 40 尺寸及对应图标 16/24 档 `--wg-icon-action-button-icon-size-compact` / `-page`）、`--wg-card-*`（区块卡片 `.section-card`：16px 圆角 `--wg-card-radius`、`surface-container` 底色 `--wg-card-surface`、无描边）、`--wg-shell-*`（页面壳四边统一 24 内边距 `--wg-shell-padding-block-start` / `-inline` / `-block-end`、窄窗口收敛值 `--wg-shell-padding-compact: 16`、页头与内容间距 24 `--wg-shell-gap`、56 高页面头、标题 headline-small（24/32）、描述 body-medium（14/20）次要色、split/single/edge 列模板）、`--wg-sidebar-*`（侧栏 `surface-container-low` 表面、右侧分隔线透明并靠色阶与页面/卡片区分、保留 `--wg-sidebar-border-width: 1px` 供搜索框内嵌描边、48 一级项与 20 图标、40 子项、24 无底色子项图标（`--wg-sidebar-child-icon-surface: transparent`、颜色 `currentColor` 跟随激活胶囊）与 SVG 20、32 紧凑工具区「新增」/子项删除按钮与显隐透明度、32 紧凑搜索框（`--wg-control-height-sm`）、40 页脚按钮、20 页脚图标、32 品牌图标 `--wg-sidebar-brand-icon-size` 与 `?` 文字帮助入口）以及 `--wg-edge-*`（边缘卡片内边距/圆角/表面（`--wg-edge-card-border-width: 0px` 无描边，可点击磁贴 hover 走状态层淡色）/600 字重数值、12 状态点与 4px 光环、两列卡片网格，以及屏幕示意图热区按钮几何尺寸 `--wg-edge-map-*`：触发角 44 / 窄屏 40、摩擦边 84×30、滚轮 36、边缘点击 28×26、示意图图标 16）。两层的颜色与圆角只引用现有 `--md-sys-*` 令牌，没有对应令牌的像素尺寸直接作为语义变量默认值，不新增颜色字面量；CSS 变量不能用于媒体查询，720 / 920 / 1180px 断点仍保留在组件媒体查询里。后续「界面风格」通过 `[data-ui-style]` 覆盖这些语义变量，组件不直接写死列表/布局尺寸与颜色；当前不删除旧令牌。
- `src\styles\ui-styles\`：界面风格令牌包目录，`_index.scss` 统一 `@use` 各风格文件（`default` / `expressive` / `fluent`）并写明约定，当前包含基线 `_default.scss`（不覆盖任何令牌，因此 `data-ui-style="default"` 无视觉变化）、第一套风格 `_expressive.scss`（id `expressive`，全部规则限定在 `:root[data-ui-style='expressive']` 下）与第二套风格 `_fluent.scss`（id `fluent`，Windows 11 原生感静态 Fluent：浅色 `:root[data-ui-style='fluent']` 与深色 `:root[data-theme='dark'][data-ui-style='fluent']` 分块覆盖 `--md-sys-color-*` 为偏冷中性灰阶表面/文字/发丝描边，强调色 `primary`/`tertiary` 仍来自当前色板并用于 `secondary-container` 等容器混色；覆盖 `--wg-card-*` / `--wg-list-*` / `--wg-row-*` / `--wg-keycap-*` / `--wg-sidebar-*` / `--wg-field-*` / `--wg-dialog-*` / `--wg-tooltip-*` / `--wg-edge-card-*` 为 4–8px 小圆角、无描边 8px 圆角区块卡 + 发丝分隔 SettingsCard 式列表行、4px 圆角键帽与输入框、8px 圆角弹窗与侧栏激活淡染；不覆盖组件 scoped 类，仅用全局 `.section-card` / `.list-stack` 与 `data-list-*` / `data-empty-state` 钩子；不含真 Mica）。`_expressive.scss`：覆盖 `--wg-list-*` / `--wg-row-*` / `--wg-keycap-*` / `--wg-list-empty-*` / `--wg-shell-*` / `--wg-sidebar-*` / `--wg-edge-*` 等语义变量，实现 24px 去描边区块卡（`surface-container-low`）、透明列表容器与隐藏表头、60 高 / 16px 圆角 / 8px 间距的行磁贴（`surface-container`，hover 升 `surface-container-high`）、15px/600 名称主列与次级命令列、彩色手势徽章（鼠标键 `secondary-container` 胶囊、方向 `primary-container` 26px 圆徽章、滚轮 `tertiary-container` 胶囊，键盘键帽保持 `.keycap` 并保留 1px 描边与次级色）、危险操作后置显隐（`--wg-row-action-opacity: 0` + 行 hover/focus-within 显示）、28px 圆角 tint 底纯色空态（`--wg-list-empty-border-width: 0px`）、primary-container 侧栏激活胶囊与四边 32 的页面壳留白；弹窗覆盖 `--wg-dialog-*` 为 32px 圆角（`--wg-expressive-radius-dialog`）、28px 内边距与底栏间距、更宽松的 head/body/block 留白，弹窗/选择器选项行改 60 高 16px 圆角磁贴（`surfaceContainer` 底、8px 间距、hover `surfaceContainerHighest`、选中 `secondaryContainer`），下拉浮层改 16px 圆角 + `surfaceContainerHighest` 表面与 16px 圆角磁贴项，提示气泡改 12px 圆角；`--wg-sortable-action-*` 与 `--wg-list-usage-button-*` 的覆盖已随文字排序按钮、自绘引用按钮改为共用控件而移除；使用全局类 `.section-card` / `.list-stack` 与 `data-*` 钩子 `data-list-table` / `data-list-head` / `data-list-stack` / `data-list-row` / `data-list-command` / `data-row-state` / `data-row-action` / `data-gesture-part` / `data-empty-state`，不覆盖组件内部 scoped 类。约定：每个风格一个 `_<id>.scss`，文件名即 `theme/uiStyles.ts` 注册表 id；只在 `:root[data-ui-style='<id>']` 下覆盖 `--wg-*` 语义变量（必要时少量 `--md-sys-*`），或用 `[data-ui-style='<id>'] [data-list-row]` / `[data-row-action]` / `[data-empty-state]` 等 `data-*` 钩子补充，不得覆盖组件内部 class；被覆盖的 `--wg-*` 必须已在 `:root` 基线有值；风格专用变量使用 `--wg-<style>-*` 前缀（如 `--wg-expressive-radius-card` / `--wg-expressive-radius-tile` / `--wg-expressive-radius-dialog` / `--wg-expressive-focus-tint`）。新增纯令牌风格只需三步：新建 `_<id>.scss`、在 `_index.scss` 加 `@use '<id>'`、在 `theme/uiStyles.ts` 注册一项；组件和 C# 白名单均无需改动（若需要新的视觉钩子则给节点补 `data-*` 属性，默认风格下无选择器命中）。
- `src\styles\_base.scss`：reset、`:focus-visible` 焦点环、细滚动条、原生输入框/滑块/取色器样式。全局焦点环引用 `--wg-focus-ring-width` / `--wg-focus-ring-color` / `--wg-focus-ring-offset`，细滚动条引用 `--wg-scrollbar-size` / `--wg-scrollbar-thumb-color` / `--wg-scrollbar-thumb-hover-color`；原生文本输入（text / url / password / number）与取色器共用 `_control.scss` 的 `control-field` mixin：40 高、8 圆角、`outlineVariant` 描边、`surfaceContainerHighest` 底、hover 提亮、focus 主色描边 + 1px 内嵌环，渐变、滑块与 swatch 仍保留各自原生特例。
- `src\styles\_components.scss`：存量页面共用的容器与辅助类，`page-stack` / `section-title` / `section-actions` 是这些类名的唯一权威定义。`.section-card` 为无描边 Filled Card（16 圆角、`surface-container`、无阴影），描边/圆角/底色引用 `--wg-card-border-*` / `--wg-card-radius` / `--wg-card-surface`；`.list-stack` 引用 `--wg-list-border-*` / `--wg-list-radius` / `--wg-list-surface`（默认零描边透明）；`.page-stack` 与相邻卡片使用 16 间距。`.section-title` 统一分组标题（title-medium）；新增 `.section-heading`（标题 + 摘要的基线对齐换行容器）与 `.section-summary`（次要色 label-medium/400 小号计数摘要，`.section-title + .section-summary::before` 自动补「·」分隔），供 `RulesSection` 与 `EdgeActionSection` 共用；`.section-actions` 合并了原 Uno shortcut 的 `flex-wrap: wrap` 与 `justify-content: flex-end`，并保留 `align-items: center` 与 8px 间距，计算样式与合并前一致。`.keycap` 与 `.inline-name-field` 的高度、内边距、圆角、描边宽度及表面/聚焦色改用 `--wg-keycap-*`（含 `--wg-keycap-border-width`）与 `--wg-list-inline-field-*` 列表语义变量（定义在 `tokens/_list.scss`；名称字号/行高/字重也分别取 `--wg-list-inline-field-font-size` / `-line-height` / `-font-weight`，默认值与原先的 body-medium / label-large 一致）。`.inline-name-field` 是列表内可编辑名称输入框的统一视觉（透明底、悬停保持透明只显示行 hover 实色、聚焦时淡底 + 底部 2px 主色下划线），手势规则表和动作库共用，组件只保留列宽差异。已删除确认无引用的旧文字按钮类（`.primary-button` / `.secondary-button` / `.danger-button` / `.ghost-button`）、`.surface-card`、旧 `.icon-button` / `.icon-button--danger`（`dev\md3` 预览页改用 `IconActionButton` 的 `tone="danger"`）和旧全局 `.empty-state*`（空态改由 `EmptyState` 组件承载）。`[data-row-action]` 定义行内图标操作约定：把外层触发节点的 `--wg-icon-action-button-size` 指到 `--wg-row-action-size`，固定不收缩并取 `--wg-row-action-opacity`（默认 `1` 常显，风格可改为 `0` 后置显示）；删除类危险操作附加 `data-row-action="danger"`，取 `--wg-row-action-danger-opacity`（默认 `0` 透明占位，保留布局与可聚焦），在行 hover / focus-within 或按钮 hover / focus-within / focus-visible 时显示，非危险的高频操作（如引用计数）不挂该值；行状态稳定钩子为 `data-list-row` 与 `data-row-state="selected"`（当前仅排除项使用），列表容器/表头/隐藏表头与命令列的补充钩子为 `data-list-stack` / `data-list-table` / `data-list-head` / `data-list-command`，手势徽章片段用 `data-gesture-part="trigger|modifier|direction|wheel|text"`；这里不写具体外观，仍由各列表与风格层引用现有语义变量应用。`.app-icon` 统一为 24（`--wg-icon-size-lg`），供列表行 32 无底色块容器与侧栏程序图标使用（`.app-icon--small` 保留映射 20 `--wg-icon-size-md` 备用）；`.scope-input` 复用 `control-field` mixin（40 高、8 圆角、`outlineVariant` 描边、`surfaceContainerHighest` 底、hover 提亮、focus 主色描边 + 1px 内嵌环）；`.modal-panel` / `.modal-panel__head` / `.modal-panel__actions` 与 `BaseDialog` 共用 `--wg-dialog-*` 弹窗令牌（无描边 28 圆角、24 内边距、head/body/footer 间距；内部区块与选项行分别走 `--wg-dialog-block-*` / `--wg-dialog-option-*`）。
- `src\styles\_toast.scss`：把 `vue-toastification` 统一成 MD3 Snackbar：`inverseSurface` 背景、4 圆角、48 最小高度，各类型只给图标着色。图标使用 `success-container` / `warning-container` / `error-container` 而不是 `success` / `warning` / `error` 本体色，因为 Snackbar 背景是 `inverseSurface`（浅色主题为深底、深色主题为浅底），本体色在两种模式下只有约 1.3–2.0:1，容器色可稳定保持 7:1 以上。
- `src\theme\tokens.ts`：颜色角色、Typescale、形状、间距和动效的类型契约，以及 `colorVar()` 等引用工具；新增令牌时必须与 SCSS 同步。
- `src\theme\palettes.ts`：8 套预设 seed 色板（蓝/青/绿/紫/粉/橙/红/灰）与默认色 `#529EF1`；保存色值而非索引。
- `src\theme\scheme.ts`：MD3 配色引擎，封装 `@material/material-color-utilities`，以 seed + 变体生成浅/深两套完整角色色板；负责颜色/枚举归一化、Windows 强调色可用性判断与回退，以及标题栏 `surface-container-low` / `onSurface` 派生（底色取 `surface-container-low` 与侧边栏默认表面 `--wg-sidebar-surface` 同色，文字取 `on-surface`）。`scheme.test.ts` 覆盖确定性、变体和标题栏派生；`contrast.test.ts` 用 WCAG 2.1 公式对 8 套预设 × 浅/深色的正文（≥4.5）、图形（≥3）、装饰（≥1.5）配对做矩阵断言，并对浅色 `outline-variant` / `surface-container` 的 1.46–1.47 已知差距做双向校验；同时通过 `virtual:raw-source` 读取 `_color.scss` 里固定的 `success` / `warning` 扩展角色，断言 `on-*` 配对、关于页状态文字和 Snackbar 图标（`success-container` 等）的对比度。
- `src\theme\applyScheme.ts`：把生成的色板注入 `<style id="md-scheme">`（同时写入 `:root` 与 `[data-theme='dark']`），用 `localStorage` 缓存首屏色板和明暗模式（两个独立键），挂载前先套用上次模式；之后只切换 `data-theme` 完成明暗模式切换。`applyScheme(input, { cache: false })` 供取色器逐帧预览使用，只替换样式文本、不写缓存；`setThemeMode` 在 `data-theme` 已经是目标值时直接返回，避免拖动时重复写属性和缓存。
- `src\theme\uiStyles.ts`：界面风格注册表。导出 `DEFAULT_UI_STYLE = 'default'`、`UiStyleDefinition`（`id` / `label` / `description` / `base` / `stylesheet`）、只读 `UI_STYLES`、`normalizeUiStyle(value)`（trim、小写 kebab-case、长度上限 32，未注册或非法值回落 `default`）、`canonicalUiStyleId` 和 `isUiStyleId`。当前注册基线 `default`（label「MD3 经典」，`base: true`）、第一套风格 `expressive`（label「Expressive 胶囊」，stylesheet `_expressive.scss`）与第二套风格 `fluent`（label「Fluent 轻量」，stylesheet `_fluent.scss`，不标 `base`），不放没有样式实现的占位项；新增风格的步骤与约束写在文件头注释。`uiStyles.test.ts` 校验注册表 id 唯一且包含 `default`、id 规范、`expressive` / `fluent` 注册与对应 `_expressive.scss` / `_fluent.scss`、`normalizeUiStyle('fluent')` 以及注册表与 `styles/ui-styles/_index.scss` 的 `@use` 同步，并解析 `_fluent.scss` 的浅/深令牌校验冷中性表面上的正文（≥7:1）与次要文字（≥4.5:1）对比度及灰阶偏冷倾向。
- `src\theme\overlayPalette.ts`：宿主自绘浮层（OSD/手势提示）跟随界面主题时使用的浅/深角色色板来源，角色键与 C# `OverlayPaletteColorsUiSettings` 一致；`overlayPalette.test.ts` 覆盖键集合与从色板派生。
- `src\theme\applyUiStyle.ts`：把风格 id 写入 `document.documentElement.dataset.uiStyle`，同步 `theme\iconVariant.ts` 的当前风格状态（供 `AppIcon` 响应式切换线性/填充图标；只同步风格，不改动图标风格偏好），并把最近使用的 id 缓存到 `localStorage`（`wugesture.ui-style.v1`）；`applyUiStyle` 默认同时写缓存（`cache: false` 可关闭），`applyCachedUiStyle` 在挂载前读取——宿主注入的 `data-ui-style` 优先于本地缓存（与 `data-theme` 同策略），非法缓存回落 `default` 并清理。`applyUiStyle.test.ts` 用轻量全局 stub 覆盖 DOM 写入、缓存读写和非法值回落。
- `src\theme\iconVariant.ts`：图标变体（`line` 线性 / `filled` 填充）解析与图标风格偏好状态。偏好 `IconVariantPreference` 为 `default` 默认 / `auto` 跟随界面风格 / `line` / `filled`，默认偏好 `default`；`UI_STYLE_ICON_VARIANTS` 登记 `auto` 时界面风格到默认变体的映射（`default` → `line`，`expressive` / `fluent` → `filled`，未知风格回落 `line`）；`resolveIconVariant(uiStyle, explicitVariant, preference, selected)` 优先级为显式传入 `line` / `filled` > 手动偏好（`line` / `filled`）> `default`（`selected` 为真时 `filled`，否则 `line`）> 跟随界面风格（`auto`）；`resolveCurrentIconVariant(explicitVariant, selected)` 使用响应式风格与偏好解析；`normalizeIconVariantPreference` 把空白/大小写宽松归一化、非法值回落 `default`；`currentUiStyle` / `setActiveUiStyle` 保存当前生效风格，`currentIconVariantPreference` / `setActiveIconVariantPreference` 保存偏好（切换界面风格不会覆盖它），`currentIconVariant` 与 `resolveCurrentIconVariant` 按两者解析；`applyIconVariantPreference` 默认写入首屏缓存（`wugesture.icon-variant.v1`，`cache: false` 可关闭），`applyCachedIconVariant` 在挂载前恢复缓存偏好（无缓存或非法回落 `default`）。`iconVariant.test.ts` 覆盖四值归一化、`default` 未选中线性/选中实心、`auto` 风格映射（忽略选中态）、手动 `line` / `filled` 覆盖、切换界面风格保持手动选择、切回 `auto` / `default` 恢复语义、显式覆盖最高优先级、未知风格与非法偏好回落、缓存读写与清理，以及 `applyUiStyle` / `applyCachedUiStyle` 切换风格后的响应式解析变化。
- `src\types\ui.ts`：基础控件的共享类型契约（`SelectOption`、`SelectOptionValue`、`ButtonVariant`、`IconButtonVariant`、`ButtonSize`、`ChipVariant`）。

## MD3 Base Controls

阶段 2 起基础控件独立成套，新代码优先使用组件而不是全局 class：

- `src\components\ui\AppButton.vue`：MD3 按钮，`variant` 支持 `filled` / `tonal` / `outlined` / `text` / `danger`，`size` 支持 `md`（`--wg-button-height-md` = 40）/ `sm`（`--wg-button-height-sm` = 32），内边距/最小宽度/间距与 `full` 圆角均走 `--wg-button-*` 令牌，`leading` 插槽放 20px 图标（`--wg-button-icon-size` / `--wg-icon-size-md`，与文字保持 8px 间距），并统一使用 `--wg-focus-ring-*` 焦点环和状态层。按钮统一无描边：`outlined` 保留变体名兼容调用方，视觉为透明底 + 主色文字，与 `text` 一致仅 hover / focus-visible / pressed 通过状态层叠加 `currentColor` 淡色（8% / 10% / 10%），禁用态不显示悬停叠层。列表页与页头的新增主操作统一为 `filled` + `leading` 的 `add` 图标 + 文案的 `md` 按钮（与 40 高 `SearchField` 对齐），文案按页语义为「添加手势」「添加动作」「添加排除项」「添加程序」。
- `src\components\ui\AppChip.vue`：高 32、8 圆角、无描边的 Chip，默认 `surfaceContainerHigh` 底、`onSurfaceVariant` 文字，选中态为 `secondaryContainer` / `onSecondaryContainer`，hover 通过 `currentColor` 状态层叠加淡色；支持 `selected` / `disabled` / `removable`（`remove` 事件）。
- `src\components\ui\AppDivider.vue`：1px `outlineVariant` 分割线，支持 `inset` / `vertical`。
- `src\components\ui\IconActionButton.vue`：尺寸走 `--wg-icon-button-*` 三档：默认 `size="inline"` 为行内 36×36（`--wg-icon-action-button-size`），`size="compact"` 为紧凑 32（侧栏/紧凑场景，`--wg-icon-action-button-size-compact`），`size="page"` 为页面级 40（`--wg-icon-action-button-size-page`）；图标随档位取 16/20/24 三档（行内 20 `--wg-icon-action-button-icon-size`、紧凑 16 `--wg-icon-action-button-icon-size-compact`、页面级 24 `--wg-icon-action-button-icon-size-page`）。`icon` / `label` / `tone` / `color` / `showTooltip` / `variant` / `size`；`variant` 支持 `standard`（默认，透明）、`filled`（primary 容器）和 `tonal`（`surfaceContainerHighest`）；`inheritAttrs: false`，class、style、`data-*` 落到外层触发节点（`HoverBubble` 根 `span.hover-bubble-trigger`，即页面里的 grid/flex item），`disabled`、`@click`、`aria-*` 等其余属性仍落到内部 `<button>`，保证布局类生效且按钮语义与 tooltip 不变；原 `&.icon-button` / `&.icon-button--danger` 残留已确认无引用并删除。页面/区段级“添加”改用带文字与 `add` 图标的 `AppButton`，`IconActionButton` 保留给行内/侧栏/弹窗图标操作：侧栏“新增”保持 `standard`，表单内联“添加”仍可用 `tonal`；旧的 `.primary-button` / `.secondary-button` 等全局类已删除。
- `src\components\ui\EmptyState.vue`：通用空态面板，`variant` 支持 `panel`（表格/列表内嵌大面板：无描边纯色块、146 最小高度、12 外边距、24×16 内边距、居中标题与说明）、`compact`（卡片内紧凑纯色块：无描边、60 最小高度、`surfaceContainerLow` 底；仅说明时上下 12 内边距，带标题时 20）和 `inline`（排除项这类行内左对齐小号文本、无描边透明底）；支持 `title` / `description` props 或默认插槽，以及可选 `action` 插槽，不内置图标或装饰；尺寸/颜色/排版/边框宽度（`--wg-list-empty-border-width: 0px`，默认与 expressive 均无虚线/描边）全部取 `--wg-list-empty-*`，根节点输出 `data-empty-state="<variant>"` 供风格层覆盖。手势规则表（`panel`）、动作库（`compact`）、排除项（`inline`）、分类页与程序页的关联程序/关联分类（`compact`）均已改用该组件；`EdgeActionSection` 仍无空态，列为遗留。
- `src\components\ui\HoverBubble.vue`：MD3 plain tooltip，`inverseSurface` + 圆角与内边距走 `--wg-tooltip-radius` / `--wg-tooltip-padding`（默认 4 圆角、5×8 内边距，Expressive 为 12 圆角、6×12 内边距）、无描边无箭头，延迟 500ms，`pointerenter` 与键盘 `focus-visible` 都会显示；根节点固定为 `.hover-bubble-trigger`。
- `src\components\form\BaseInput.vue`：单行文本输入（高 40 `--wg-field-height`、8 圆角、1px `outlineVariant` 描边、`surfaceContainerHighest` 底，hover 提亮，focus 主色描边 + 1px 内嵌环），通过 `control-field` mixin 与 `.scope-input` / 原生输入 / `CustomSelect` 保持同一套外观；仍是单根 `<input>`，`type=color/range` 交回全局原生样式。原 Filled Text Field（48 高、底部下划线）已统一为 40 高字段样式。
- `src\components\form\CustomSelect.vue`：Exposed Dropdown，触发器与单行输入同高 40、8 圆角、1px `outlineVariant` 描边，聚焦/展开态主色描边 + 1px 内嵌环；菜单与选项走 `--wg-field-menu-*` / `--wg-field-option-radius`：默认无描边、8 圆角、`surfaceContainer` 底、上下 8px 内边距、选项连续行且 hover 为实色 `surfaceContainerHigh`；选中项 `secondaryContainer` / `onSecondaryContainer` + 20px 勾选；Expressive 覆盖为 16px 圆角、`surfaceContainerHighest` 底、四边 8px 内边距 + 2px 项间距与 16px 圆角磁贴项。项高 40（`--wg-field-option-height`）；保留 `modelValue` / `value` 双入口、键盘导航和 Teleport。Esc 关闭逻辑抽在 `customSelectKeyboard.ts` 的 `consumeEscapeForOpenSelect`：下拉展开时关闭下拉并 `preventDefault` + `stopPropagation`，不再冒泡触发 `BaseDialog` 的 `@keydown.esc` 关闭父弹窗；下拉已关闭时不拦截 Esc，仍可正常关闭父弹窗。
- `src\components\form\ToggleCheckbox.vue`：MD3 Switch（整行最小高度 56、轨道 52×32、滑块 24/16 均取 `--wg-switch-*` 令牌），整行可点、Switch 在行尾，hover 与焦点环使用 `--wg-control-hover-surface` / `--wg-focus-ring-*`，保留 `label` / `note` 与 `change` 事件。
- `src\components\form\BaseRange.vue`：原生 range 包装，保留 `--range-progress` 契约与 `$attrs` 透传（`disabled` 由此生效）；新增 `defaultValue` prop：传入时外层包 `span.base-range-field` 并在滑轨按 `(默认值-min)/(max-min)` 百分比位置绘制 2×10px 圆角默认值刻度（`data-range-default` / `data-range-default-progress` / `data-range-default-marker`），未传时保持单 `<input>`；`BaseRange.test.ts` 覆盖默认值比例、0 默认值、无默认值时原行为与 attrs 透传。
- `src\components\form\AppCheckbox.vue`：18×18 MD3 复选框（尺寸/圆角/勾选图标取 `--wg-checkbox-*` 与 `--wg-icon-size-sm`），支持 `indeterminate`，焦点环使用 `--wg-focus-ring-*`。
- 阶段 2–3 重写的组件统一为 `<script setup lang="ts">`（含 `AppShell`、`AppSidebar`、`GestureRuleList`）；存量 `.js` 逻辑层未迁移。

## Assets

路径：

```text
src\assets
```

图标统一使用 Fluent UI System Icons（Microsoft，MIT License，24px 网格，Regular 线性 + Filled 填充成对），按变体分两套目录：

- `fluent\regular\`：47 个 Fluent Regular 线性图标，对应图标键 `<键名>.svg`，MD3 经典（`default`）等使用线性的风格取这一套，也是「图标风格：线性」、默认偏好 `default` 的未选中态与 `auto` 下 `default` 风格使用的资源。
- `fluent\filled\`：47 个 Fluent Filled 填充图标，同名 `<键名>.svg`，Expressive 胶囊与 Fluent 轻量风格取这一套，也是「图标风格：填充」、默认偏好 `default` 的选中/激活态与 `auto` 下 `expressive` / `fluent` 风格使用的资源。
- `fluent\LICENSE.md`：Fluent UI System Icons 的 MIT 许可原文；`fluent\NOTICE.md`：来源仓库、本地改动说明与 47 个图标键到 Fluent 图标的完整对照（含近似替换项，如 `browser` → Window、`media` → Video、`crosshair` → Target、`app-window` → Apps、`ban` → Prohibited、`circle-dashed` → Circle Hint、`corner-down-right` → Arrow Turn Right、`message-square` → Comment、`mouse` → Cursor、`spline` → Flow 等）。

这些 SVG 只由 `icons\appIcons.js` 通过 `vite-svg-loader` 作为 Vue 组件导入，旧的 `actions\` / `category\` / `gesture\` / `navigation\` / `window\` 目录已删除。图标键名沿用原小写 kebab-case 名称；SVG 保留 24×24 `viewBox` 与 Fluent 路径数据，仅把固定填充色替换为 `fill="currentColor"`，颜色由父容器 `color` 控制，父容器不要再强制 `fill` / `stroke`（侧栏早期为描边图标写的 `fill: none; stroke: currentColor` 已移除）。`AppIcon` 默认 `size=20`、`variant='auto'`、`selected=false`（跟随外观设置 `appearance.iconVariant`：默认 `default` 未选中线性、`selected` 选中/激活态为实心，`auto` 随界面风格联动，手动 `line` / `filled` 时固定对应变体；显式 `variant` 优先级最高）；通用图标按 `--wg-icon-size-sm/md/lg` 三档 16/20/24 取尺寸（规则列表方向箭头取 16 档，Fluent 箭头为填充路径无需再设 `stroke-width`；`IconActionButton` 行内 36→20、紧凑 32→16、页面级 40→24），页面与组件不再散写 14/18 等图标字面量。侧栏每个入口使用语义独立的图标：全局 `globe`、排除项 `ban`、分类 `folder`、程序 `app-window`、边缘操作 `frame`（触发角 `corner-down-right`、摩擦边 `move-horizontal`、边缘滚动 `mouse`、边缘点击 `crosshair`）、外观&提示 `sparkle`（主题&外观 `sparkle`、侧栏 `panel-left`、轨迹线 `spline`、手势提示 `message-square`、音量&亮度提示 `monitor`）、手势&行为 `gauge`（手势灵敏度 `gauge`、应用行为 `toggle-left`）、备份&恢复 `cloud`、关于&更新 `info`，页脚使用 `sun`/`moon`、`search` 和 `panel-left`。

## Components

路径：

```text
src\components
```

- `sidebar\`：MD3 Navigation Drawer 壳和固定导航、分类、程序、边缘操作、设置折叠分组（`SidebarSettingsSection.vue` 渲染「外观&提示」「手势&行为」两个手风琴分组）、备份&恢复单页入口（`SidebarBackupLink.vue`）、关于&更新及底部区域组件；设置区导航项与分组定义集中在 `settingsNavigation.js`，两个分组默认折叠，路由落入组内时自动展开并高亮当前子项与分组标题，展开一个分组会自动收起另一个；一级项 48 高、full 圆角，默认激活态为 `secondaryContainer` 胶囊（`expressive` 风格通过 `--wg-sidebar-item-active-*` 覆盖为 `primaryContainer` / `onPrimaryContainer` 胶囊），子项 40 高。搜索框与工具区「新增」按钮统一为紧凑档 32（搜索框 32 高、内嵌 1px 描边不占位），子项删除按钮使用 `IconActionButton` `size="compact"`（32、图标 16）并保留默认隐藏、hover / focus / 激活项显示的现状；子项前置图标统一为 24 无底色容器（图片 24、SVG 图标在容器内缩到 20、颜色继承父级并跟随激活胶囊），与列表行「32 无底色块 + 24 图标」同一处理；页脚帮助入口因图标注册表暂无 `help-circle` 等合适图标，继续保留 40×40 的 `?` 文字按钮（tooltip 与打开帮助行为不变）。分类和程序子项支持双击打开重命名弹窗，名称链接带 `title="双击重命名"` 提示；双击不再调用 `selectScope` 额外切换作用域，重命名弹窗也不会被链接点击引起的路由变化关掉，因此点到未选中的条目也能直接改名。
- `layout\`：`AppShell.vue` 页面布局壳（56 高页面头 + 标题/描述 + `actions` 插槽 + 24 内边距内容网格）和 `NestedRouteView.vue` 嵌套路由承载组件；页面通过 `title` / `description` 传入页面头内容，不再自己渲染标题。
- `dialog\`：`BaseDialog.vue`、`ConfirmDialog.vue`、`QuickSearchDialog.vue`、`UpdateDialog.vue`、`WelcomeDialog.vue` 和 `HelpDialog.vue` 等共享对话框；`BaseDialog` 统一为无描边 28 圆角（`--wg-dialog-border-width: 0px`）、24 内边距、`surfaceContainerHigh` 面板 + level3 阴影，圆角/内边距/最大高度/head/body/footer 间距/遮罩均取 `--wg-dialog-*` 令牌（Expressive 覆盖为 32px 圆角、28px 留白与更宽松的 head/body/底栏间距），标题 22/28，默认操作区使用 `AppButton`（取消 `text` 在左、确认 `filled` / `danger` 在右，间距 8），并保留遮罩关闭、可选右上关闭按钮、`showHead`（关闭标题栏，供动作选择器这类只保留搜索行的面板使用）和关闭动画；面板本身不滚动，正文区独立滚动并由底栏固定按钮，保证矮视口（150% DPI / 720p）下操作始终可达。打开时记录并接管焦点（首个可聚焦元素、Tab 循环、嵌套时只有最上层拦截），关闭后把焦点还给触发元素。嵌套弹窗（动作选择器、新建动作弹窗、已有程序选择器）的遮罩统一使用 `--scrim-subtle`，叠在父弹窗遮罩上逐层加深，不再整页全黑；顶层 `QuickSearchDialog` 保留自己的纯黑遮罩。弹窗内部不再使用 1px 描边或分隔线：`HelpDialog` 分区与 `details`、`UpdateDialog` 更新日志、`WelcomeDialog` 插图块改走 `--wg-dialog-block-*`（`surfaceContainer` / `surfaceContainerLow` 色块 + 16 圆角、无描边，帮助分区不再是 `border-bottom` 分隔）、`GestureRuleProgramFields` 程序行/参数列表用同色块（参数输入框保留标准 1px 字段描边）、`GestureRuleCommandFields` 去掉顶部 60% 分隔线改纯留白；`QuickSearchDialog`、`ActionUsageDialog`、`ActionPickerDialog`、`ProgramPickerDialog`、`AppGlobalDialogs` 选项列表与 `BaseDialog` 面板统一走 `--wg-dialog-option-*`（默认连续行、无分割线、实色 `surfaceContainerHighest` hover、`secondaryContainer` / `onSecondaryContainer` 选中与键盘高亮；Expressive 为 60 高 16px 圆角磁贴行 + 8px 间距、`surfaceContainer` 磁贴底），`ActionPickerDialog` 的分组 1px 分隔线已移除改为间距分组；`QuickSearchDialog` 支持方向键在结果间移动、Enter 选中，并用 combobox/listbox 语义播报当前项；自动保存或即时选择类弹层可复用外壳并关闭默认操作区；`UpdateDialog` 展示版本差异、发行说明、下载进度和失败后的重试/发布页入口，下载中禁止遮罩关闭；`WelcomeDialog` 是首次启动的四屏欢迎引导（手势、鼠标键修饰、作用域、反馈），`HelpDialog` 收拢快速上手、手势玩法、规则生效顺序、边缘操作和常见问题（含“侧栏分类和程序条目支持双击改名”的说明），并提供「重新观看引导」和文档外链。
- `form\`：`BaseInput.vue`、`BaseRange.vue`、`CustomSelect.vue`、`SearchField.vue` 和 `ToggleCheckbox.vue` 等共享表单控件；`customSelectKeyboard.ts` 存放 `CustomSelect` 的 Esc 冒泡控制纯函数（`customSelectKeyboard.test.ts` 覆盖）；`BaseInput` / `BaseRange` 统一原生输入控件的 `v-model` 事件、宽度约束和滑块进度填充，`BaseRange` 的 `defaultValue` 会在滑轨标出默认值位置，页面只保留各自的配置约束与保存时机。`SearchField` 是列表标题旁的搜索入口：默认 40×40 只显示搜索图标，悬浮、聚焦或已有内容时展开为 40 高（`--wg-field-height`）胶囊输入框，边框/底色/聚焦态引用 `--wg-field-*`，带清空按钮并支持 `v-model`、Esc 清空失焦。
- `ui\`：`AppIcon.vue`、`HoverBubble.vue` 和 `IconActionButton.vue` 等基础 UI 控件。`AppIcon` 接受 `name`（图标注册表中的键）、`size`（默认 20）和 `variant`（`'auto'` 默认 / `'line'` / `'filled'`）：`auto` 跟随外观设置的图标风格偏好（默认 `appearance.iconVariant: 'auto'` 随界面风格联动：MD3 经典线性，Expressive 胶囊与 Fluent 轻量填充；手动选择 `line` / `filled` 时覆盖联动且不随界面风格切换改变），显式 `line` / `filled` 优先级最高，用于个别场景覆盖，未知图标名回退 `circle-dashed`（线性/填充均存在）；统一输出 `width`/`height` 并默认 `aria-hidden="true"`，装饰性图标不再需要调用方手写属性；通用组件里图标尺寸收敛到 `--wg-icon-size-sm/md/lg` 三档（16/20/24），两套 SVG 源文件保持 24px 网格，尺寸仍可由外层 CSS 覆盖。`AppIcon.test.ts` 通过 Vue SSR 渲染断言默认偏好的空心/选中实心、`auto` 风格切换后的填充变体、显式 `variant` 覆盖、未知图标回退以及尺寸与 `aria-hidden`；侧栏导航与选择器/选项选中项通过 `selected` 关联当前激活状态，其他无选中语义的图标保持默认空心。自定义交互控件保持键盘等价：`CustomSelect` 的焦点固定在触发按钮、选项移出 Tab 序列；`EdgeActionCard` 支持 Enter/Space；主题页与预设色板的 `role="radiogroup"` 使用 roving tabindex + 方向键/Home/End。
- `gesture\`：`GestureRuleDialog.vue`、`GestureRuleList.vue` 以及 `gesture\rule-dialog\fields\` 下的规则字段组件；`GestureRuleDialog.vue` 只负责名称、手势录制和「执行动作」引用，不再内嵌命令类型/快捷键/窗口/音量/亮度/程序参数编辑区，命令统一在动作库页或内嵌新增动作弹窗中编辑；`GestureRuleList.vue` 按 MD3 List 排版（表头 40 高 / 12/16 500、透明无分割线，行 56 高、整行实色 hover，删除按钮默认隐藏），表格列宽、行高、单元格、空态与状态叠层引用 `tokens/_list.scss` 的 `--wg-list-*` 语义变量，行 hover/focus 使用统一 `--wg-list-row-*` 表面变量，空态改用 `EmptyState`（`variant="panel"`，保留 650 最小宽度）；行节点标记 `data-list-row`，表格根节点标记 `data-list-table`、表头标记 `data-list-head`、命令按钮标记 `data-list-command`，手势片段标记 `data-gesture-part="trigger|modifier|direction|wheel|text"`（`default` 不额外着色、保持键帽样式，`expressive` 改为彩色徽章）；删除按钮标记 `data-row-action="danger"`（默认透明占位，行 hover / focus-within 或按钮聚焦时显示），其 `class`/`data-*` 落在 `HoverBubble` 外层触发节点上，由外层 `.gesture-table__actions` grid 项继续右对齐（`.gesture-table__remove` 仅用于把图标 svg 覆盖为 18px）；名称列复用全局 `.inline-name-field`，依次渲染触发键、`+ 修饰键`、方向箭头与「滚轮」上下修饰；方向箭头和滚轮片段的旋转角度统一取自 `utils\gestureDirectionSegments.ts`，避免列表与搜索入口再次出现左右颠倒；内容区窄于 650px（侧栏展开 + 125%/150% DPI）时表格横向滚动，操作列不再被裁掉。`GestureRuleGestureField.vue` 负责方向手势录制，整行是一个和快捷键字段一致的文本式录制控件（左侧图标 + 「点击录制手势 / 录制中... / 右键 ↑ ←」纯文本），另外提供滚轮修饰和触发方式控件。规则字段统一使用 `label-large` 标签、40 高统一输入容器（`--wg-field-height`，8 圆角、1px `outlineVariant` 描边、`surfaceContainerHighest` 底，hover 提亮，focus 主色描边 + 1px 内嵌环；文本式录制控件复用 `control-field` mixin，录制态为 `tertiaryContainer` 底）；`GestureRuleProgramFields` 的程序行与参数列表用 `--wg-dialog-block-*` 色块（`surfaceContainer` + 16 圆角、无描边）分组，`GestureRuleCommandFields` 以留白替代顶部 1px 分隔线。`ActionCommandLabel.vue` 是规则列表与动作库共用的命令列渲染（窗口动作使用键帽，快捷键使用 `HotkeyHint` 键帽，音量/亮度/程序显示命令摘要）。`ActionReferenceField.vue` 是手势和边缘弹窗的「执行动作」入口：显示当前引用或“添加动作”，点击打开 `ActionPickerDialog.vue` 命令面板（搜索聚焦、首项固定“＋ 新建动作”、最近使用/全部动作分组，选择后复制动作命令）；选择“＋ 新建动作”不再解除引用，而是打开 `ActionCreateDialog.vue` 内嵌 `ActionDialog.vue` 完成新增，保存后自动写回当前手势/边缘草稿并选中新动作，取消则原样返回，不需要跳转动作库页。`ActionDialog.vue` 同时供动作库页和这个内嵌入口复用。`ActionPickerDialog.vue` 的最近使用记录保存在浏览器 `localStorage`，只影响展示；搜索、高亮和键盘导航交给 `usePickerList`，弹窗外壳交给 `PickerShell`（隐藏标题栏），组件只保留分组列表与最近使用逻辑；列表项走 `--wg-dialog-option-*`（默认连续行 hover 实色，Expressive 为 16px 圆角磁贴行；选中与键盘高亮 `secondaryContainer` + 勾选）。`HotkeyHint.vue` 负责把原始键名格式化成可读文本或键帽，并用 `HoverBubble` 提供悬停预览；`emptyText` 用于空状态，`disabled` 用于录制中不弹提示。
- `scope\`：`ScopeCreateDialog.vue`、`ScopePriorityNotice.vue`、`ProgramPickerDialog.vue` 和 `ApplicationListItem.vue` 等作用域配置共享组件；`ProgramPickerDialog.vue` 是应用选择弹窗的二级面板，搜索并复用配置里已添加的程序（展示图标、显示名和路径，选择程序动作时缺少路径的条目会禁用），样式与动作选择器一致，搜索/高亮/键盘导航和弹窗外壳分别复用 `usePickerList` 与 `PickerShell`；程序项仅路径文本可点击以打开所在文件夹，并以可选操作区支持分类页的移除按钮；列表项（含高亮/选中/禁用）走 `--wg-dialog-option-*`，修复了原先 hover/highlight 与 `surfaceContainerHigh` 弹窗面板同色而不可辨的问题；根节点标记 `data-list-row`，移除按钮标记 `data-row-action="danger"`（`ApplicationListItem` 与排除项、关联分类排序共用 `list-row-state-layer` 状态层，默认 hover 整行实色）。
- `rules\RulesSection.vue`：规则页右侧复用区块，统一标题、操作区和内容面板；`title` 必填、`summary` 可选（默认空串，兼容现有调用），卡片头用 `.section-heading` + `.section-summary` 呈现小号次要色计数摘要：两者同传时摘要附在标题后（「程序 · 3 个」），只传 `summary` 时作为卡片头标签（与页面标题重复的卡片标题改为只显示「共 N 条手势 / 共 N 个动作 / 共 N 项」，过滤时显示「显示 M / N …」）；卡片头允许换行，窄宽度下 `SearchField` 展开（260px）时自动把操作区换到标题下方，不挤压错位；相邻区块卡片之间的 16px 间距由自身的 `.rules-section + .rules-section` 负责，不再依赖外层页面私有的 `.rules-panel` 类名。
- `overlay\`：全屏外观编辑器与浮层预览共享组件。`OverlayAppearanceEditor.vue` 是全屏模态覆盖层（`z-index: 1000` 压过侧栏与全局弹窗；文档捕获阶段焦点陷阱与 Esc 独占，重置确认弹窗打开时让确认弹窗处理 Esc；宽屏左右分栏约 40/60、底部操作栏固定，960px 以下预览压缩到顶部固定 220px 区域、参数卡单列滚动、卡内字段双列转单列），可在编辑器内切换三个完全独立的编辑对象（音量提示 / 亮度提示 / 手势提示）与造型（跟随界面风格 / MD3 经典 / Expressive 胶囊 / Fluent 轻量 / 极简胶囊），各自预览与参数互不影响，只显示当前造型支持的参数组（仅跟随界面风格显示色板说明，显式 Fluent 与其它造型显示自定义颜色输入；极简胶囊手势提示隐藏「显示手势路径」；手势提示布局卡显示「左右内边距」0–64 DIP（默认 20）与高度百分比 2–25%（默认 5），不再有宽度百分比/自动宽度开关；音量/亮度 OSD 宽度行为手动 `width` 滑块（120–480，默认 210；拖动即置 `autoWidth=false`）并在右侧提供「自适应宽度」按钮（`data-editor-auto-width`，`aria-pressed` 反映 `autoWidth`，点击恢复按造型预设宽度 classic 260 / expressive 240 / fluent 300 / minimal 300），高度行为 `heightPercent` 滑块（50–200，默认 100）并在右侧提供「自适应高度」按钮（`data-editor-auto-height`，点击把 `heightPercent` 重置为 100，`aria-pressed` 在 100% 时为 true），高度备注显示 `预设高度 X px × N% = 实际 Y px（默认 100%）`；手势提示与 OSD 的圆角改为「跟随造型预设」开关 + 自定义圆角滑块（跟随预设时禁用滑块、关闭时允许 0 直角，备注显示预设/自定义值与默认值）；音量/亮度 OSD 在 classic 造型显示「行间距」、所有造型显示「文字大小」「图标大小」25–400%；所有滑杆传入 `:default-value` 在滑轨显示默认值刻度，备注同时标出默认值）；移除全局「恢复默认」与「自动尺寸」开关，在布局卡顶部提供当前对象「重置」按钮（经 `ConfirmDialog` 确认后仅重置当前对象外观/内容参数：OSD 恢复 `autoWidth=true`、`heightPercent=100`，手势提示恢复高度百分比/左右内边距/圆角跟随等，不影响其它对象、总开关与偏移；重置说明文案列出当前对象范围）；已移除底部「取消」「保存」按钮，编辑后经 250ms 防抖自动保存（`flushPendingSave` 在关闭/Esc/切页/卸载时提交最新改动，重置确认后立即应用并保存，重置确认/编辑说明文案改为「确认后立即应用并保存」「修改后自动保存」）；底部左侧仅保留「测试音量提示 / 测试亮度提示 / 测试手势提示」三个按钮（分别走 `previewLevelOsd` 与 `previewGestureHint`）。实时预览复用 `LevelOsdPreview.vue`（单卡片，按 `kind` 显示音量/亮度）与 `GestureHintPreview.vue` 并通过 `computeOverlayPreviewScale` 等比缩放预览内容；预览内容固定 560×360 舞台居中，避免自动缩放抵消高度/字号变化；圆角行 `SettingsField` 设 `as="div"` 以容纳开关+滑块。
- `app\AppGlobalDialogs.vue`：应用根组件挂载的全部全局弹窗（应用选择、已有程序二级面板、待删动作确认、欢迎引导、帮助、手势规则编辑、快速搜索、分类/程序新增与重命名、更新）；只做展示与事件转发，`editor` / `overlay` store 在组件内直接调用，`quickSearch`、欢迎流程和侧栏弹窗实例由 `App.vue` 以 props/事件传入，避免重复调用产生独立实例。
- `picker\PickerShell.vue`：动作选择器与已有程序选择器共用的弹窗外壳，负责 `BaseDialog` 外壳、搜索行（搜索图标、`combobox` 输入框、Esc 提示）、`listbox` 结果容器和可选空状态；搜索行改为标准 40 高 / 8 圆角 / 1px 字段描边 / `surfaceContainerHighest` 底 + 聚焦主色环的输入框外观（与 `QuickSearchDialog` 一致，不再用 `border-bottom` 分隔），`Esc` 提示复用键帽语义 `--wg-keycap-*`（默认无描边、Expressive 保留 1px 键帽描边）；通过 `#results` 插槽渲染各自的列表内容，条目样式留在调用方。`defineExpose` 暴露 `inputEl` / `resultsEl` 给 `usePickerList` 做聚焦和滚动跟随。

页面特有组件不放在这里：边缘页的 `pages\edge\components\` 组件和设置页的 `pages\settings\components\` 组件均只由对应页面使用，保持在页面目录内。

## Composables

路径：

```text
src\composables
```

- `useAppearanceTheme.ts`：配置界面主题入口，监听外观配置并生成/注入色板，跟随系统明暗变化，处理侧栏三态切换（跟随系统 → 浅色 → 深色 → 跟随系统），并在配置加载完成后把标题栏四个颜色字段回写保存；宿主配置到达前不按默认值写入 `data-theme`，避免浅色配置首帧先被深色默认值覆盖。同时监听 `appearance.uiStyle` 并通过 `applyUiStyle` 写入 `data-ui-style` 与缓存，宿主配置到达前不按默认值覆盖首屏缓存，未知值由注册表回落 `default`；另监听 `appearance.iconVariant` 并通过 `applyIconVariantPreference` 同步图标风格偏好（宿主配置到达前不覆盖首屏缓存偏好，配置加载后强制同步一次）。
- `useExistingProgramPicker.js`：应用选择弹窗里“选择已有程序”二级面板的状态与过滤规则（已添加程序的禁用名单、是否展示该入口、禁用文案），复用 context 的 `selectExistingApplication` 写回选择结果。
- `useGestureEditorEventListeners.js`：应用壳注册的事件监听层，订阅手势编辑器通知和导航意图，并分别调用 Toast 与 Vue Router。
- `usePickerList.ts`：动作选择器/已有程序选择器共用的搜索、过滤（可选 `getSearchText`）、高亮索引、方向键环绕并跳过禁用项、回车选中、输入法组词早退和滚动跟随；`optionId` 统一生成 `aria-activedescendant` 与条目 id。纯逻辑，`usePickerList.test.js` 覆盖。
- `useQuickSearch.js`：全局快速搜索的弹层开关、`Ctrl+K` 生命周期与结果直达，协调搜索 store 的 scope 选择、导航层和规则编辑入口。
- `useSidebarOverlay.js`：侧栏收起/展开状态机，管理热区显示、覆盖层挂载与淡入淡出，并把 `uiSettings.sidebar.collapsed` 的收起偏好同步回配置。
- `useSidebarScopeActions.js`：侧栏分类/程序的新建、重命名、删除、应用选择完成后的 scope 选择和导航协调。
- `useOverlayAppearanceEditor.js`：全屏外观编辑器的草稿、预览与实时保存状态：打开时从最新 `uiSettings` 快照复制 `levelOsd` 三卡片与 `gestureHint` 配置块，支持切换对象与造型、实时生成预览样式值（含 classic 行间距、文字/图标缩放、手势提示内边距/高度/圆角跟随）、重置确认状态（仅重置当前对象外观/内容字段，含 `cornerRadiusFollowPreset`/`classicRowGap`/`textScale`/`iconScale`/`horizontalPadding`）；`OVERLAY_EDITOR_SAVE_DEBOUNCE_MS = 250`，深度 watch 草稿修改后 250ms 防抖经 `editor.saveUiSettings(applyOverlayEditorSave(最新快照, draft))` 合并写回并保留其余设置，`flushPendingSave()` 在关闭、下一次打开前、`onScopeDispose` 与组件卸载时立即提交待保存改动且不重复保存；打开初始化/切换对象不触发保存；`confirmReset` 清除计时器、重置当前对象并立即持久化一次；显式 `save()` 立即提交。`useUiSettingsDraft.js` 复用 `utils\overlayPreview.js` 的同类预览样式构建。
- `useUiReadyNotification.js`：首屏 `ui-ready` 上报：等配置到达且初始路由就绪后，用双 `requestAnimationFrame` 通知宿主，隐藏窗口场景由 200 ms 兜底定时器保证发出。
- `useWelcomeFlow.js`：首次启动引导与帮助弹窗状态（每个会话最多自动弹一次、完成时写回 `onboarding.welcomeCompleted`、帮助弹窗重播引导、路由切换时关闭帮助弹窗）。

## Gesture Editor

路径：

```text
src\gestureEditor
```

手势编辑器领域模块集中放在这里；`composables` 只保留 Vue 组合式入口或历史兼容 facade。

- `gestureEditor\context\gestureEditorContext.js`：手势编辑器共享单例上下文，只负责组装各域模块和暴露 facade（按状态、作用域、应用、规则编辑、应用选择、动作库、持久化、更新分组）；不直接依赖 Toast 或 Vue Router，也不包含具体业务流程。
  - `gestureEditor\context\editorState.js`：模块级单例 `editorState`、`activeScope`、`initialized` 与自动保存定时器访问器；所有 `useGestureEditorContext()` 调用方共享同一份状态，不能改成每次调用新建实例。`editorState` 另含亮度调节检测状态 `brightnessDiagnosing`（等待宿主回传中）与 `brightnessDiagnostics`（`null` 或 `{ ok, error, displays }`），以及宿主窗口最大化状态 `isWindowMaximized`（默认 `false`，由 `status` / `window-state` 消息同步，用于切换最右侧 3px 留白 + 右侧主内容容器 8px 圆角与最大化贴满）。
  - `gestureEditor\context\editorIds.js`：规则 id、请求 id 生成和规则身份键构造。
  - `gestureEditor\context\useEditorConfigBridge.js`：宿主消息桥接（`initialize` / `handleMessage` / `replaceConfig` / `notifyUiReady` / `toggleUserPaused`），应用选择、手势录制、更新、配置回执与亮度检测结果通过回调注入；处理 `status` 消息时写入运行状态以及 `state.isPortable` / `state.dataDirectory` / `state.isWindowMaximized`（缺失回退 `false` 与空字符串，最大化同理）；处理 `window-state` 消息时按 `message.maximized` 更新 `state.isWindowMaximized`（`Boolean(message.maximized)`，缺失字段回落 `false`）；处理 `overlay-positioning` 消息，把拖拽回传的偏移实时写回 `state.uiSettings` 对应浮层字段并记录 `state.overlayPositioning`（target/phase/offsetX/offsetY）；处理 `brightness-diagnostic` 消息并转交 `handleBrightnessDiagnostic` 写入 `state.brightnessDiagnostics`。
  - `gestureEditor\context\useEditorApplicationFlow.js`：应用选择流程（打开/关闭选择器、窗口拾取、已有程序选择、选中结果提交到分类/排除项/边缘程序草稿），应用选择器实例由这里创建。
  - `gestureEditor\context\useEditorExclusions.js`：排除项新增/更新/删除与“从动作库删除动作”确认框；新增条目经归一化默认 `disableGestures: true`、`disableEdgeActions: false`，重复添加已有条目只更新名称/显示名/路径/图标、保留用户已选的两个开关。
  - `gestureEditor\context\gestureEditorContext.test.js`：断言多处调用共享同一个 state，并锁定 facade 的键集合（防止无意删键或破坏单例语义）。
- `gestureEditor\events\gestureEditorEventBus.js`：应用内跨层事件总线，当前定义通知和路由跳转意图；发送方不依赖 Toast 或 Vue Router。
- `gestureEditor\stores\useGestureEditorLifecycleStore.js`：应用根组件使用的窄 store，只暴露初始化和运行状态栏字段。
- `gestureEditor\stores\useGestureEditorOverlayStore.js`：应用根组件使用的窄 store，只暴露全局应用选择弹窗和规则编辑弹窗所需状态与动作。
- `gestureEditor\stores\useGestureEdgeActionsStore.js`：边缘操作页使用的窄 store，只暴露边缘动作列表（含动作名称与提示三态）、边缘动作保存、边缘点击感应宽度、边缘点击/滚动全局提示开关、快捷键录制、程序选择入口和边缘操作选项。
- `gestureEditor\stores\useGestureExclusionsStore.js`：排除项页使用的窄 store，只暴露排除项列表、应用图标匹配和排除项增删改入口。
- `gestureEditor\stores\useGestureQuickSearchStore.js`：全局快速搜索使用的窄 store，从现有编辑器状态汇总规则、作用域、程序和排除项。
- `gestureEditor\modules\useGestureEditorApplicationPicker.js`：无业务状态的应用选择器流程，只负责打开选择器、发起窗口/文件选择请求并返回宿主选中的程序信息；分类、排除项和运行程序草稿的回填由 context 分派。
- `gestureEditor\modules\useGestureScopes.js`：分类/程序 scope 选择、新增、重命名、删除和规则查询。
- `gestureEditor\modules\useGestureApplications.js`：应用程序视图数据读取、创建、显示名和有序分类列表更新。
- `gestureEditor\modules\useCategoryApplications.js`：分类与应用程序之间的多对多关联、重排和移除。
- `gestureEditor\modules\useGestureRuleEditor.js`：规则新增/编辑弹窗、规则草稿提交、手势录制和快捷键录制流程；提交时先构造一份归一化后的规则字段，再统一用于新建或覆盖编辑中的规则，避免同一组字段写两遍。规则身份由 `utils/gestureEditorRuleIdentity.js` 统一构造（触发键 + 修饰键集合 + 方向文本 + 滚轮修饰），参与同作用域去重校验，滚轮修饰可选择每格连续执行或松键执行一次。录制结果会同时把 `button` 和 `modifiers` 写入草稿。
- `gestureEditor\modules\useGestureConfigPersistence.js`：规则保存节流、配置重载/重置、本地导入导出、WebDAV 备份恢复、UI 设置保存、OSD 预览、亮度调节检测（`diagnoseBrightness()` 发送 `diagnose-brightness` 并在等待期间忽略重复调用；`handleBrightnessDiagnostic(message)` 结束进行态并把结果交给 `utils/brightnessDiagnostics.js` 归一化；浏览器预览下直接给出失败说明）、全屏拖拽定位（`startOverlayPositioning(target)` / `stopOverlayPositioning()`）和边缘操作保存流程。边缘操作在弹窗关闭时直接提交一次保存（不走 250ms 防抖，避免紧接着隐藏窗口、释放 WebView2 时丢掉修改）；保存成功后继续保持本地边缘动作，只有重载、重置、导入和 WebDAV 恢复才解除保护，防止迟到的 `rules` 快照把刚保存的边缘操作覆盖回默认值。
- `gestureEditor\modules\useGestureEditorNotifications.js`：配置状态消息和通知事件的统一入口；普通自动保存成功只更新内部状态，失败和明确操作结果才发布通知事件。
- `gestureEditor\modules\useGestureEditorNavigation.js`：路由名称和 scope/exclusion 跳转的统一入口，页面与组合式函数只发布路由意图而不直接执行 router 跳转。
- `gestureEditor\modules\useGestureEditorWebViewBridge.js`：WebView 消息发送、静默发送、可用性判断和消息监听入口。
- `gestureEditor\modules\useGestureUpdater.js`：更新检查/下载/取消/重试的前端状态机，处理宿主回传的 `update-*` 消息并驱动全局更新弹窗；收到 `update-completed`（更新后首次启动）时提示更新成功并切换到“关于&更新”页；浏览器预览中会拒绝检查更新。

## Constants

路径：

```text
src\constants
```

- `gestureEditorOptions.js`：手势编辑器使用的契约常量和 UI 选项，包括 scope、触发键、修饰键、滚轮修饰（无/上/下）、触发方式（连续/单次）、动作类型、操作名、边缘触发（触发角/摩擦边/边缘滚动/边缘点击）、边缘点击鼠标键、关闭行为、启动模式（`normal` / `admin` / `skip-uac`）、托盘隐藏后的配置界面释放策略（`immediate` / `5m` / `10m` / `30m` / `custom` / `never` 及对应选项）、更新源、图标风格偏好白名单（`ICON_VARIANT_PREFERENCES`：`default` / `auto` / `line` / `filled`）、WebView 消息类型（含便携模式的 `open-data-folder` / `set-portable-mode` 与窗口最大化状态 `window-state`）、方向符号和选项 label。动作类型选项分层：`ACTION_TYPE_OPTIONS` 只供手势规则使用；边缘操作使用独立基类 `EDGE_ACTION_TYPE_OPTIONS_BASE`，触发角、摩擦边、边缘滚动和边缘点击分别通过 `EDGE_CORNER_ACTION_TYPE_OPTIONS`、`EDGE_FRICTION_ACTION_TYPE_OPTIONS`、`EDGE_SCROLL_ACTION_TYPE_OPTIONS`、`EDGE_CLICK_ACTION_TYPE_OPTIONS` 直接继承基类，因此四类边缘操作都支持快捷键、窗口、音量、亮度和打开文件/程序，后续可各自追加专属动作；弹窗统一通过 `getEdgeActionTypeOptions(triggerType)` 取选项。
- `gestureEditorUiDefaults.js`：UI 设置和边缘操作的前端默认模板；不包含手势、分类或具体程序示例。`appearance` 含 `uiStyle: 'default'`、`iconVariant: 'default'` 与 `hideTitleBar: false`（隐藏自绘标题栏，默认关闭），与 `theme/uiStyles.ts` 注册表默认值、`theme/iconVariant.ts` 默认偏好及 C# `AppearanceUiSettings.UiStyle` / `IconVariant` / `HideTitleBar` 保持一致。`gestureHint` 默认 `horizontalPadding: 20`、`heightPercent: 5`、`cornerRadiusFollowPreset: true`、`cornerRadius: 16`（已移除 `widthPercent` / `autoWidth`）；`levelOsd.volume`/`brightness` 默认 `width: 210`、`autoWidth: true`、`heightPercent: 100`、`cornerRadiusFollowPreset: true`、`cornerRadius: 20`（已移除 `height` / `autoSize`）。
- `gestureEditorBrowserPreviewData.js`：仅供未连接桌面宿主时的浏览器预览使用，提供示例全局/分类规则和程序。
- `gestureEditorLimits.js`：手势编辑器输入限制常量，供表单控件和归一化逻辑共用。手势提示相关：`hintHorizontalPadding`（0–64，fallback 20）、`hintHeightPercent`（2–25）、`hintCornerRadius`（0–80，fallback 16），已移除 `hintWidthPercent`；OSD 卡片 `levelOsdWidth`（120–480，fallback 210）、`levelOsdHeightPercent`（50–200，fallback 100）、`levelOsdCornerRadius`（0–210，fallback 20），已移除 `levelOsdHeight`，与 `uiContract.snapshot.json` 同步。

## Utils

路径：

```text
src\utils
```

- `utils\normalizers\`：按域拆分的归一化工具（`primitives.js` 基础数值/键名/颜色收敛、`enums.js` 枚举回退、`appearance.js` / `sidebar.js` / `mouseTrail.js` / `gestureHint.js` / `levelOsd.js` / `appBehavior.js` / `webDav.js` / `update.js` 各设置块、`overlay.js` 全屏拖拽定位目标/偏移字段映射与夹紧写回、`applications.js` 排除项与进程名归一化（排除项两个开关 `disableGestures ?? true`、`disableEdgeActions ?? false`，缺省禁用手势、不禁用边缘操作，显式 false 保留）、`actions.js` 动作定义与命令字段、`edgeActions.js` 边缘操作（含动作名称、提示三态、边缘点击鼠标键与程序路径/参数）、`scopes.js` 规则 scope/手势文本/快捷键、`uiSettings.js` 聚合复制与 `index.js` 转发）；`utils\gestureEditorNormalizers.js` 只保留为旧路径的转发层，原有 import 无需改动。应用行为的释放策略未知值回退 `immediate`、自定义分钟数夹到 1–1440；外观设置的 `iconVariant` 只接受 `default` / `auto` / `line` / `filled` 白名单（去空白、忽略大小写，未知或空值回落 `default`）；旧 OSD 位置字段（`position`/`offsetX`/`offsetY`）与手势提示 `bottomOffsetPercent` 只用于识别旧配置的尺寸/圆角默认值，不再换算位置，偏移默认居中（0）；`normalizers/gestureHint.js` 与 `normalizers/levelOsd.js` 使用 `overlayAppearance.resolveOverlayCornerRadiusFollowPreset` 解析 `cornerRadiusFollowPreset`：显式布尔值优先，缺省时按旧 0 哨兵或等于默认值（提示 16 / OSD 20）推断为跟随预设；手势提示旧 `bottomOffsetPercent` 搭配的 28 圆角先归 0 再推断；跟随预设且数值 `<=0` 回填默认值，显式关闭时允许 0 直角；`gestureHint` 归一化 `horizontalPadding`（0–64，默认 20）与 `heightPercent`（2–25，默认 5），已移除 `widthPercent`/`autoWidth`；`normalizers/levelOsd.js` 归一化 `autoWidth`（`card.autoWidth ?? card.autoSize ?? true`，兼容旧 `autoSize`，缺省 `true`）与 `heightPercent`（50–200，默认 100），已移除 `height`/`autoSize`（旧 `height` 不再读取）；程序参数归一化（`normalizeProgramArguments`）由这里统一导出，规则视图模型和规则编辑器共用；`normalizers/appearance.js` 新增 `hideTitleBar: Boolean(settings?.hideTitleBar ?? false)`（默认 false、保留用户开启的 true，经 `normalizeObjectKeys` 兼容 PascalCase `HideTitleBar`）；同目录的 `gestureEditorNormalizers.test.js` 用 Vitest 覆盖这些纯函数。
- `brightnessDiagnostics.js`：「亮度调节检测」结果的归一化与展示文案纯函数——`normalizeBrightnessDiagnostics(message)` 把宿主 `brightness-diagnostic` 整理成 `{ ok, error, displays }`（成功逐屏收敛 `channel` / `ddcOutcome` / `wmiOutcome` 枚举与 0–100 `currentBrightness`，缺省或非法回落 `unsupported` / `unusable` / `unmatched` / `null`；失败清空列表并回退错误文案）；另导出标题/副标题（`modelId` 优先，补充 `displayName` 与 `deviceName`）、通道/状态标签、亮度 `%`（不可读显示「不可用」）和 DDC/CI 自检、WMI 实例匹配/写回自检文案；`brightnessDiagnostics.test.js` 覆盖归一化、边界和文案。
- `overlayPreview.js`：浮层预览共享逻辑——`resolveOverlayPreviewPalette`（按外观设置解析主题色板与深浅）、`buildLevelOsdPreviewStyle(card, { uiStyle, palette, kind })`（接收单个音量/亮度卡片配置，宽度 = `card.autoWidth !== false ? preset.width : card.width`（非法值回落预设宽），高度 = `max(1, round(preset.height × heightPercent / 100))`（`heightPercent` 夹 50–200、默认 100，旧 `height` 不再读取）；按 `kind` 选择 follow 色板 primary/tertiary 角色或卡片自定义 `accentColor`；仅 `follow` 取用主题色板，显式 fluent 与其它造型走自定义颜色；按 `classicRowGap` 输出 `--osd-track-top`，并按 `textScale`/`iconScale`（渲染收敛 25–150%）输出字号/读数预留区/图标/圆形变量与 `--preview-offset-x/y`，同时传入 `cornerRadiusFollowPreset` 计算圆角）、`buildGestureHintPreviewStyle`（宽度恒为 `fit-content`；高度按 `heightPercent` 2–25 全区间线性映射到 32–180px（`32 + (p - 2) / 23 × 148`）作为 `--hint-min-height`；圆角按 `cornerRadiusFollowPreset` 解析——跟随预设时 minimal 取预览高度一半、其余取造型预设，自定义时夹到预览高度一半、允许 0 直角；输出 `--hint-padding-x`（`horizontalPadding` 夹到 0–64、默认 20）与字号/透明度/偏移变量，使高度/字号/圆角/内边距调整实时可见）与 `computeOverlayPreviewScale`（按固定 560×360 预览舞台对预览内容等比缩放，下限 0.3；不缩放编辑器 UI）。
- `overlayAppearanceEditor.js`：全屏外观编辑器纯逻辑——编辑对象为三项 `volume` / `brightness` / `gestureHint`（`OVERLAY_EDITOR_TARGETS` / `OVERLAY_EDITOR_TARGET_OPTIONS` 标签「音量提示」「亮度提示」「手势提示」）；`OVERLAY_EDITOR_RESET_FIELDS` 按对象列出重置字段（OSD 卡片含 `accentColor` / `autoWidth` / `heightPercent` / `cornerRadiusFollowPreset` / `cornerRadius` / `classicRowGap` / `textScale` / `iconScale` 等，不含位置偏移，已移除 `height`/`autoSize`；手势提示含 `horizontalPadding`、`heightPercent`、`cornerRadiusFollowPreset`、`cornerRadius` 等，移除旧 `widthPercent`/`autoWidth`，不含偏移）；`createOverlayEditorDraft` 复制三份独立卡片配置，`applyOverlayEditorSave` 合并写回 `levelOsd.volume`/`levelOsd.brightness`（保留 `levelOsd.enabled`）与 `gestureHint`；`resetOverlayEditorTarget` 仅重置当前对象（OSD 恢复 `autoWidth=true`、`heightPercent=100`）；`setOverlayOsdAutoWidth(card, autoWidth = true)` 切换自适应/手动宽度、`setOverlayOsdAutoHeight(card)` 把 `heightPercent` 重置为 100、`resolveOverlayOsdEffectiveHeight(presetHeight, heightPercent)` 计算有效高度 `round(presetHeight × 百分比 / 100)`（夹 50–200）；`getOverlayStyleLabel`；`resolveOverlayEditorSupport` 返回 `style` / `isOsd` / 是否取用主题色板（仅 follow）/ `supportsCustomColors = !followsTheme` / `supportsGesturePath` / `supportsClassicRowGap`（仅音量或亮度 OSD 且解析造型为 classic）与参数组；`overlayAppearanceEditor.test.js` 覆盖。
- `overlayEditorKeyboard.ts`：`consumeOverlayEditorEscape(event, { confirmOpen })` 纯函数，确认弹窗未打开时 `preventDefault` + `stopPropagation` 独占 Esc，确认弹窗打开时不拦截、交给 `BaseDialog` 关闭；`overlayEditorKeyboard.test.ts` 覆盖。
- `overlayAppearance.js`：外部浮层外观主题（`follow`/`classic`/`expressive`/`fluent`/`minimal`）归一化、界面风格到浮层造型的映射（`fluent` → `fluent`，其余未知 → `classic`）、OSD/提示预设尺寸/圆角（Fluent：OSD 300×56 / 圆角 8，手势提示高 48 / 圆角 8）、`resolveOverlayCornerRadiusFollowPreset(followPreset, cornerRadius, defaultCornerRadius)`（显式布尔值优先；缺省时按旧版哨兵推断：非有限值、`<=0` 或等于默认值视为跟随预设）、`LEVEL_OSD_CLASSIC_ROW_GAP`（默认 24、范围 0–48、顶行 16/行高 52/进度条高 4/底部最小留白 8）与 `LEVEL_OSD_SCALE`（min 25、max 400、default 100、renderMax 150），以及按宿主 `LevelOsdRenderer` 实机常量换算 OSD 预览尺寸的 `computeLevelOsdPreviewMetrics`（末尾参数 `cornerRadiusFollowPreset`：跟随预设取造型圆角或 minimal 胶囊，自定义取 `min(cornerRadius, 短边/2)` 允许 0 直角，缺省按旧哨兵推断；含 Fluent 紧凑横排 2–3px 细进度条与 18px 读数；`classicRowGap` 计算 classic 进度条 `trackTop`/`trackBottom` 并按卡片高度收敛，`textScale`/`iconScale` 在预览实际生效范围收敛到 25–150%，缩放四种造型的字号/图标/圆形/读数预留区，expressive 圆形图标放大时按纵向空间与卡片宽度收敛并下移读数，与宿主 `OverlayMetrics`/`LevelOsdRenderer` 同一公式）。
- `gestureEditorRuleIdentity.js`：构造一条手势规则的稳定身份键（作用域、触发键、修饰键集合、方向文本、滚轮修饰），宿主配置合并时复用已有规则 id 和编辑器判重共用同一套归一化规则。
- `gestureEditorFormatters.js`：手势助记符（触发键 + 修饰键 + 方向路径 + 滚轮上/下修饰）、动作展示文案和边缘操作展示文案（触发位置与边缘点击左/中/右键）；快捷键文案通过 `hotkeyFormatter` 的可读键名输出。
- `hotkeyFormatter.ts`：把配置里的原始虚拟键名按宿主下发的 `keyDisplayNames` 转成可读文本；`splitHotkeyKeys` 先按 `+` 拆分再映射，避免 `OemPlus` 映射成 `+` 后再次被拆分；格式化和键帽列表共用 `getHotkeyKeyList` / `formatHotkeyKeysText`，`hotkeyFormatter.test.ts` 覆盖拆分、映射、空输入和未知键回退。
- `gestureDirectionSegments.ts`：规则列表方向箭头和滚轮修饰片段的唯一来源；`GESTURE_DIRECTION_DETAILS` 以 `arrow.svg` 的向上为 0°，记录八个方向与滚轮上/下的旋转角度，`buildGestureSegments` 负责拆分手势文本并追加滚轮片段，`gestureDirectionSegments.test.ts` 覆盖八个方向和滚轮上下。
- `gestureEditorPayloads.js`：把编辑器内存模型转换成 WebView 保存、WebDAV 测试/备份使用的配置 payload；规则同时输出 `pattern`、`wheelModifier` 和 `executeOnWheel`，`gestureEditorPayloads.test.js` 覆盖各段映射和配置组装。
- `gestureEditorViewModels.js`：把宿主配置消息转换成编辑器视图模型（含 `patternText`/`wheelModifier`/`executeOnWheel`），并提供规则和手势草稿模板；`gestureEditorViewModels.test.js` 覆盖字段映射和默认值。
- `gestureEditorCollections.js`：按规则和应用程序列表聚合分类/程序侧栏条目；`gestureEditorCollections.test.js` 覆盖计数合并、空名称过滤和排序。
- `gestureEditorRuntimeMessages.js`：把宿主发来的动作失败消息整理成用户可读文案，并在 5 秒窗口内做短时去重，避免连续拖动时刷屏；`gestureEditorRuntimeMessages.test.js` 覆盖文案回退和去重窗口。
- `listCount.ts`：卡片头计数摘要的统一文案（`formatListCount`）：未过滤输出「共 N 单位」，过滤后输出「显示 M / N 单位」，`inline` 模式无过滤时只输出「N 单位」（用于「程序 · 3 个」「手势列表 · 4 条」）；非法数值按 0 处理并把 `shown` 夹在 `[0, total]`；`listCount.test.ts` 覆盖这几种口径。
- `rangeProgress.js`：把滑块数值换算成 `%` 进度字符串，供 `BaseRange` 的 `--range-progress` 与默认值刻度使用，非法边界下回退为 `0%`，结果保留两位小数避免浮点噪声（如 `110/200` 输出 `55%`）。

## Pages

路径：

```text
src\pages
```

页面按目录组织，目录名就是页面名，入口统一为 `index.vue`。页面私有组件放在同级 `components`，页面私有逻辑放在同级 `composables`。

- `global\index.vue`：全局规则页，单列表布局直接编辑全局规则表；页头主操作为带 `add` 图标的「添加手势」`AppButton`；卡片头不再重复「手势列表」，改为计数摘要（`utils\listCount.ts` 统一口径：未过滤显示「共 N 条手势」，过滤时显示「显示 M / N 条手势」，随新增、删除、搜索实时更新）。
- `category\index.vue`：分类规则子页，通过 `/category/:name` 显示当前分类关联的应用程序和手势列表；分类列表由全局多级侧栏提供；「程序」与「手势列表」两个区块的操作均为带 `add` 图标的 `AppButton`（「添加程序」「添加手势」），两个区块保留标题并在其后附小号次要色计数（「程序 · N 个」「手势列表 · N 条」，手势过滤时「手势列表 · 显示 M / N 条」）；未关联程序时用 `EmptyState`（`variant="compact"`）显示“当前分类还没有关联程序。”。
  - `category\composables\useCategoryPage.js`：分类页私有弹窗草稿、分类新增/重命名/删除编排和分类图标选择。双击侧栏分类只打开重命名弹窗（不调用 `selectScope`），确认时用 `renameSelectedScope(kind, nextName, sourceName)` 按记录的源名称改名，因此未选中的分类也能安全重命名。
- `app\index.vue`：程序规则子页，通过 `/app/:name` 显示当前程序信息、分类优先级和手势列表；程序列表由全局多级侧栏提供；未关联分类时用 `EmptyState`（`variant="compact"`）显示“当前程序还没有关联分类。”，手势列表操作区提供带 `add` 图标的「添加手势」`AppButton`；「关联分类」「手势列表」标题后附计数摘要（「关联分类 · N 个」「手势列表 · N 条」，过滤时「显示 M / N 条」）；关联分类行的上移/下移改为 `IconActionButton`（`size="compact"` 32、图标 16、`arrow` 图标，下移在容器内旋转 180°），保留 tooltip / `aria-label`、首尾禁用态与原有移动逻辑，行内名称 `flex: 1` 不被挤压；关联分类列表容器标记 `data-list-stack`、行节点标记 `data-list-row`。
  - `app\composables\useAppPage.js`：程序页私有重命名弹窗、删除编排和程序图标 fallback 文本；双击侧栏程序同样只打开重命名弹窗，确认时按名称重命名而不切换作用域。
- `actions\index.vue`：动作库页，列出全部可复用动作，命令列复用规则列表的键帽渲染，引用数可点击查看；名称列复用全局 `.inline-name-field`（只保留 220px 列宽上限，与手势列表视觉一致），支持行内改名、通过共享的 `components\gesture\ActionDialog.vue` 新增/编辑和删除（仍被引用时阻止删除）。页头主操作为带 `add` 图标的「添加动作」`AppButton`；卡片头改为计数摘要（「共 N 个动作」，过滤时「显示 M / N 个动作」）；引用列改为 `AppButton` `variant="tonal"` `size="sm"` 的小号胶囊按钮（沿用「N 处」文案，0 处时保持 `disabled` 并保留「尚未被引用」`title`，点击仍打开引用位置弹窗）；表格列宽、行高、表头、单元格、空态和状态叠层引用 `tokens/_list.scss` 的 `--wg-list-*` 语义变量；名称/命令/引用列表头补齐与行内容一致的左内边距，行 hover/focus 与全局 `--wg-list-row-*` 表面变量对齐；行节点标记 `data-list-row`、表格根节点标记 `data-list-table`、表头标记 `data-list-head`、命令按钮标记 `data-list-command`、删除按钮标记 `data-row-action="danger"`，空态改用 `EmptyState`（`variant="compact"`，保留搜索无结果与空库两套文案）并保留 560 最小宽度。
  - `actions\components\ActionUsageDialog.vue`：引用位置列表，按手势规则和边缘操作展示引用项；点击规则会跳转到对应作用域并打开规则弹窗，点击边缘操作会跳到对应边缘页并通过 `?open=<动作键>` 打开编辑弹窗。
- `edge\index.vue`：边缘操作子页，通过路由参数只展示触发角、摩擦边、边缘滚动或边缘点击其中一组配置；左侧为可点击的屏幕示意图（边缘点击页额外在顶部提供感应宽度和按下提示全局开关，边缘滚动页提供滚动提示全局开关），右侧保留动作列表，两处入口打开同一个编辑弹窗。
  - `edge\components\EdgeScreenMap.vue`：极简显示器示意图，在屏幕四角/四边叠加真实 `<button>` 热区；按触发类型高亮对应热区，边缘点击在每条边排开左/中/右三个按钮；已启用项用 `primaryContainer` 填充与 4px 主色光环标识，热区按钮无描边、hover 叠加 8% `on-surface` 淡色，悬停提示显示动作名称和命令摘要，键盘焦点和 `aria-label` 与卡片一致；热区按钮尺寸与示意图图标走 `--wg-edge-map-*` 令牌（触发角 44、窄屏 40，摩擦边 84×30，滚轮 36，边缘点击 28×26，图标 16），不再在组件里散写像素字面量。
  - `edge\edgeScreenHotspots.ts`：示意图热区的纯数据构造和动作匹配（触发角 4 个、摩擦边 4 个、边缘滚动 4 边 × 上下方向、边缘点击 4 边 × 左中右键），同目录的 `edgeScreenHotspots.test.js` 覆盖数量和按键/方向匹配。
  - `edge\components\EdgeClickSettings.vue`：边缘点击感应宽度输入（1–16 物理像素，默认 5）和按下提示全局开关，变更后立即保存。
  - `edge\components\EdgeScrollSettings.vue`：边缘滚动提示全局开关及说明，变更后立即保存。
  - `edge\components\EdgeActionSection.vue`：边缘操作大项区块；标题用 `.section-heading` 并在其后附小号次要色计数（「N 个」）。
  - `edge\components\EdgeActionCard.vue`：单个边缘操作卡片。
  - `edge\components\EdgeActionDialog.vue`：边缘操作编辑弹窗；可填写动作名称（留空显示命令摘要），边缘点击显示触发按键和「跟随全局 / 始终显示 / 不显示」三态按下提示，边缘滚动显示同名三态滚动提示；命令类型选项按触发类型取自 `getEdgeActionTypeOptions`，四类边缘操作都继承同一基类并支持「打开文件/程序」。
  - `edge\components\EdgeActionCommandFields.vue`：快捷键、窗口、音量、亮度命令字段；「操作」下拉只对窗口/音量/亮度渲染，快捷键使用录制按钮，打开文件/程序使用独立程序字段，三者互斥。
  - `edge\composables\useEdgeActionDraft.js`：边缘操作编辑草稿、打开、关闭和保存逻辑，包含程序路径/参数与鼠标键。
- `exclusions\index.vue`：排除项页，用于维护排除项列表；每行显示两个独立 `ToggleCheckbox`「禁用手势」（`application.disableGestures`）与「禁用边缘操作」（`application.disableEdgeActions`），各自带 `data-exclusion-toggle="gestures"` / `data-exclusion-toggle="edge-actions"` 并在 `@change` 经 `pages\exclusions\exclusionToggles.js` 的 `updateExclusionDisableGestures` / `updateExclusionDisableEdgeActions` 调用 `updateExcludedApplication` 保存补丁（允许都开/都关或任一开启，都关时保留条目但不拦截）；页面描述为「按需禁用这些程序的手势或边缘操作」；两个开关收在 `.exclusion-item__toggles`（行网格仍为 `auto minmax(0, 1fr) auto auto`，开关组可换行、紧凑 40 高，≤720px 与删除按钮换到名称列下方）；页头主操作为带 `add` 图标的「添加排除项」`AppButton`；卡片头不再重复「排除项」，改为计数摘要（「共 N 项」）；列表容器标记 `data-list-stack`，行节点标记 `data-list-row`，选中行同时带 `data-row-state="selected"`（仍用 `--wg-row-selected-surface` 作选中底色）与原有 `exclusion-item--selected` 类，删除按钮标记 `data-row-action="danger"`，空态使用 `EmptyState`（`variant="inline"`，文案“暂无排除项。”，无描边透明底）；行前置图标改为 32 无底色块容器 + 24 图片（`.app-icon`）。
- `settings\index.vue`：设置子页，通过路由参数只展示备份&恢复、轨迹线、手势提示、音量&亮度提示、手势灵敏度、应用行为或侧栏中的一项；备份&恢复页（`/settings/backup`）在同一页依次展示 `ConfigManagement`（本地导出、导入、恢复默认）、`PortableModeSettings`（便携模式开关与可点击配置目录路径）与 `WebDavSettings`（WebDAV 配置、测试、备份、恢复）三张卡片，并保留恢复默认、切换便携模式（切换并重启前的二次确认）与从 WebDAV 恢复的确认弹窗；更新设置已迁到「关于&更新」页。音量/亮度 OSD 与手势提示页的「在屏幕中定位 / 完成定位」按钮会先强制落盘当前草稿，再向宿主发送 `start-overlay-positioning` / `stop-overlay-positioning`；`state.overlayPositioning` 处于 `started`/`moved` 时对应按钮显示「完成定位」。`level-osd` 小节在 `LevelOsdSettings` 之后追加 `BrightnessDiagnosticCard`（传入 `state.brightnessDiagnostics` / `state.brightnessDiagnosing`，`@diagnose` 调用 `settingsStore.diagnoseBrightness()`），不触达 OSD 草稿与保存逻辑。
  - `settings\components\SettingsSectionCard.vue`：设置页大项卡片，统一标题、内容、说明和底部操作区；测试、备份、恢复等页级动作放到底部，表单在上、动作在下。
  - `settings\components\ConfigManagement.vue`：本地备份卡片（`ConfigManagement`），分「备份&迁移」（导出、导入）和「恢复默认」两组，说明导入导出的范围并强调不可撤销，在「备份&恢复」页展示。
  - `settings\components\PortableModeSettings.vue`：精简后的便携模式卡片（在「备份&恢复」页本地备份与 WebDAV 之间展示）。只保留「启用便携模式」开关行（受控，切换前由父页面弹出确认弹窗，取消时通过重建开关保持当前状态）与其下方一行可点击的当前配置目录路径（普通模式 `%AppData%\WuGesture`，便携模式 exe 根目录；点击发送 `open-data-folder` 用资源管理器打开）；不再显示状态段落、长说明或独立按钮；浏览器预览没有宿主路径时禁用开关与路径；`PortableModeSettings.test.ts` 用 SSR 覆盖精简结构、便携路径与无路径禁用状态。
  - `settings\components\SettingsFormGrid.vue`：设置项双列表单布局，16 间距，960 以下自动单列。
  - `settings\components\SettingsField.vue`：设置字段容器，标签在上、控件在下，`surfaceContainer` + 8 圆角 + 12 内边距；内部 `align-content: start`，同一行里某个字段的说明文字把格子撑高时，标签和控件仍从顶部排列，不会把控件挤到比相邻设置项更低的位置；新增 `as` prop（默认 `label`，圆角行内含开关+滑块时设为 `div` 避免嵌套标签）。
  - `settings\components\SettingsToggleRow.vue`：设置页开关行容器，复用 `ToggleCheckbox` 自带的 56 高行与 8 圆角状态。
  - `settings\components\MouseTrailSettings.vue`：轨迹线配置，顶部内置轨迹线实时预览；各滑块传入 `:default-value` 在滑轨显示默认值刻度（`activeOpacity` 默认 100 且上限即 100，默认刻度仍在最右端）。
  - `settings\components\LevelOsdSettings.vue`：音量/亮度 OSD 精简设置页：保留总开关、音量与亮度两个独立 `LevelOsdPreview` 双预览（按各自卡片配置渲染，`volumePreviewStyle` / `brightnessPreviewStyle`）、「自定义外观…」入口（初始进入音量提示）、音量/亮度各自的偏移滑块（`draft.levelOsd.volume.offsetX/Y` 与 `brightness.offsetX/Y`，`OverlayOffsetControls` 居中重置/「在屏幕中定位」）；外层「外观主题」选择与底部「测试音量提示 / 测试亮度提示」按钮均已移除（测试按钮在编辑器底部）；颜色、强调色、背景透明度、显示/淡出时长、宽度（`width`/`autoWidth`）、高度百分比（`heightPercent`）、圆角跟随、classic 行间距与文字/图标大小均在编辑器调整。
  - `settings\components\BrightnessDiagnosticCard.vue`：音量&亮度提示页底部的「亮度调节检测」卡片（只读，不参与配置草稿）。说明检测为无破坏性自检（读当前值→写回当前值→回读校验，不改亮度、不保存配置）以及当前仅支持 WMI（内置屏）与 DDC/CI（外接显示器，需开启 DDC/CI 并使用支持 DDC/CI 的线材/扩展坞）、Gamma 软件调光已移除；提供「开始检测」按钮（检测中禁用并显示「检测中…」），逐屏展示型号/显示名/设备名、主屏标记、通道与状态标签、当前亮度（不可读显示「不可用」）、DDC/CI 自检、WMI 实例匹配与写回自检及原因，并覆盖未检测提示、空结果与失败错误态；`BrightnessDiagnosticCard.test.ts` 用 SSR 覆盖上述状态。
  - `settings\components\OverlayOffsetControls.vue`：浮层偏移卡片（X/Y 滑块、居中重置、「在屏幕中定位 / 完成定位」按钮），由音量/亮度 OSD 与手势提示设置页复用；X/Y 滑块传入默认值 0 显示刻度。
  - `settings\components\AppBehaviorSettings.vue`：应用行为配置，包括开机启动、启动模式（普通 / 管理员 / 跳过 UAC，含提权风险提示）、目标窗口模式、托盘隐藏后的配置界面释放策略（立即释放 / 5 / 10 / 30 分钟 / 自定义时长 / 永不释放，自定义时显示 1–1440 分钟输入框）、全屏禁用开关和关闭按钮行为。
  - `settings\components\WebDavSettings.vue`：WebDAV 配置、测试、恢复和保存操作，在「备份&恢复」页中与本地备份卡片同页展示。
  - `settings\components\UpdateSettings.vue`：更新设置卡片（「更新设置」），提供更新源下拉框和启动时自动检查开关，是更新相关设置的唯一编辑入口，在「关于&更新」页内直接编辑并沿用设置草稿的防抖保存语义。
  - `settings\components\GestureHintSettings.vue`：手势提示精简设置页：保留「显示触发提示」开关、`GestureHintPreview` 实时预览（按 `showGesturePath` 显示方向文字/徽章，极简仅标题）、「自定义外观…」入口（初始进入手势提示）与 `OverlayOffsetControls` 偏移/全屏拖拽定位；外层「外观主题」选择已移除，造型切换在编辑器内完成（显式 Fluent 使用自定义颜色）；「显示手势路径」开关、颜色、背景透明度、显示/淡出时长、字体大小、左右内边距/高度/圆角（跟随预设+自定义值）已移入全屏外观编辑器。`OverlaySettingsPages.test.ts` 用 SSR 验证两个设置页精简后的保留项、双预览与入口（并断言设置页无外观主题/测试按钮），以及各设置页滑杆默认值刻度位置。
  - `settings\components\GestureSensitivitySettings.vue`：手势灵敏度配置，0–200% 连续滑块（步长 5，默认 110，传入 `:default-value` 显示默认值刻度），对应 `GestureUiSettings.gestureSensitivity.percent`。
  - `settings\components\SidebarSettings.vue`：侧栏唤醒距离配置，0–200px 滑块（步长 2，传入 `:default-value` 显示默认值刻度），决定侧栏收起后鼠标靠近左边缘多远时自动展开。
  - `settings\composables\useUiSettingsDraft.js`：基于 `gestureEditorNormalizers.js` 的共享设置深拷贝创建草稿，负责 debounce 保存、重置和预览样式计算（预览样式复用 `utils/overlayPreview.js`）；打开全屏外观编辑器前由设置页先 `flushPersistDraft` + `discardPendingPersist`，确保编辑器基于最新配置并让保存结果能同步回设置页草稿；导入配置前会丢弃未提交的草稿，避免旧值在导入完成后覆盖新配置；监听 `state.overlayPositioning` 把宿主拖拽回传的偏移同步到草稿（不被本地保存保护窗口吞掉）。
- `settings\theme\index.vue`：主题&外观设置独立页（页面标题「主题&外观」，`/settings/theme`），提供明暗模式、配色来源（8 套预设 / 自定义取色 + HEX / 跟随 Windows 强调色）、界面风格（枚举 `theme/uiStyles.ts` 的 `UI_STYLES`，以 `role="radiogroup"` 的胶囊按钮组展示 `label` 与当前选中项的 `description`，使用 roving tabindex + 方向键/Home/End）、实时预览和 250ms 防抖保存；切换时即时重算色板并同步标题栏颜色。切换界面风格会写入 `draft.appearance.uiStyle`、立即调用 `applyUiStyle` 更新 `data-ui-style` 与缓存，再经保存链路写回 `uiSettings.appearance.uiStyle`（`useAppearanceTheme` 同时监听该字段），默认仍为 `default`。页面另提供「图标风格」卡片（`role="radiogroup"`，roving tabindex + 方向键/Home/End）：选项「默认」「跟随界面风格（当前：线性/填充）」「线性」「填充」绑定 `draft.appearance.iconVariant`，切换即调用 `applyIconVariantPreference` 同步图标并走 `saveAppearance` 持久化，卡片说明与按钮文案实时显示当前实际生效的图标变体（`default` 为未选中空心/选中实心）；所选值随 `useAppearanceTheme` 同步，刷新或宿主回载配置后保持生效。自定义取色器的 `input` 事件只更新草稿，由 `requestAnimationFrame` 合并成每帧最多一次色板重算（拖动期间不写 `localStorage` 缓存），取色器关闭（`change`）时再补写缓存并持久化；已应用过的草稿签名不会重复计算。页面还提供「窗口」卡片，内含「隐藏标题栏」`ToggleCheckbox`（`v-model="draft.appearance.hideTitleBar"`，`@change="saveAppearance"` 持久化；卡片说明写明隐藏后页面铺满窗口且设置随配置保存、导入导出和 WebDAV 同步，开关说明写明可用 Win+↑/↓/←/→、Alt+F4 与 Alt+Space 操作窗口）；`scheduleAppearance` 在无 `window` 的 SSR 测试环境下直接返回。`pages/settings/theme/themeSettingsPage.test.ts` 用 SSR 覆盖该卡片与开关默认/开启状态。
  - `settings\theme\components\PalettePresetGrid.vue`：8 套预设色板网格，用 `primary` / `secondary` / `tertiary` / `surfaceContainer` 四色条预览并标出当前选中项；色板卡片按钮无描边，默认 `surfaceContainer` 底，hover 升 `surfaceContainerHigh`，选中项用 `secondaryContainer` 底 + 勾选图标标识。
  - `settings\theme\components\ThemePreview.vue`：当前色板与界面风格的窗口、卡片、按钮和角色色块实时预览。标题栏取 `appearance.titleBar` 的浅/深色真实标题栏配色（只保留品牌点与 `WuGesture` 文案，不含假的最小化/最大化/关闭按钮），窗口外框、标题栏底边、卡片与色点均无描边；预览颜色全部来自传入的 `light` / `dark` 色板（经局部 CSS 变量注入，不依赖全局 `--md-sys-color-*`），标题栏与卡片样式随 `html[data-ui-style]` 变化：`default` 为 16px 圆角 `surfaceContainer` 卡片与连续轻量 pill 行，`expressive` 为 24px 圆角 `surfaceContainerLow` 卡片与 16px 圆角 `surfaceContainer` 磁贴行，`fluent` 为 8px 圆角 `surfaceContainerLowest` 卡片与 4px 圆角轻量按钮 + 发丝分隔，明暗模式切换取值。
- `about\index.vue`：侧栏最外层的「关于&更新」页（页面标题「关于&更新」），分「关于」「更新」「更新设置」三块卡片：`AboutUpdatePanel` 展示软件简介、GitHub/Gitee 仓库地址链接、当前版本（只读）与检查更新按钮、状态提示和“查看更新”入口；`UpdateSettings` 直接编辑更新源与启动时自动检查更新，页面接入 `useUiSettingsDraft` 与配置持久化，保存语义与设置页一致。更新后首次启动会自动切到本页并提示已完成更新及当前版本。
  - `about\components\AboutUpdatePanel.vue`：关于卡片与更新检查区块的布局、版本展示、更新状态文案和来源标注。
- `dev\md3\index.vue`：仅开发环境注册的 MD3 设计令牌预览页（`#/dev/md3`），展示颜色角色、字体、形状和间距令牌；阶段 1 注入 `--md-sys-*` 变量后自动显示真实取值。生产构建会移除该路由和对应 chunk，不进入发布产物。

## Routing

路由使用 hash 模式，页面路由按层级组织，当前页面包括：

- `global`
- `category/:name`
- `app/:name`
- `edge/corner`、`edge/friction`、`edge/wheel`、`edge/click`
- `exclusions`
- `about`（侧栏最外层的“关于&更新”独立页面）
- `settings/theme`、`settings/mouse-trail`、`settings/gesture-hint`、`settings/level-osd`、`settings/sensitivity`、`settings/app-behavior`、`settings/sidebar`、`settings/backup`（旧 `settings/config`、`settings/webdav` 重定向到此；旧 `settings/update` 重定向到 `about`）
- `dev/md3`（仅开发环境；`import.meta.env.DEV` 为 false 时路由和页面 chunk 都不会生成）

页面组件通过动态 `import()` 加载，`router/routes` 下的路由模块只在路由命中时加载对应页面 chunk。

未连接 WebView 宿主时，`gestureEditorContext.js` 会加载 `gestureEditorBrowserPreviewData.js` 的示例数据，便于浏览器中预览分类和程序界面；桌面宿主始终以 `rules` 消息下发的真实配置为准。

## 当前 UI

界面外壳：窗口控制由桌面宿主自绘的标题栏负责（标题条位于 WebView 上方，属于宿主绘制区域，不进入前端页面）；其下方是 256 宽的 MD3 Navigation Drawer，一级项 48 高、full 圆角，默认激活态为 `secondaryContainer` 胶囊（`expressive` 风格下改为 `primaryContainer` / `onPrimaryContainer` 胶囊，侧栏表面改用 `surfaceContainer` 且隐藏右侧分隔线），子项 40 高。每个页面四边统一 24 留白（窄内容区由 `AppShell` 媒体查询收到 16，expressive 四边 32），在内容区顶部保留 56 高页面头，显示标题（headline-small 24/32）与描述（body-medium 14/20 次要色），页头与内容间距 24，页面级操作放在头部右侧（窄宽度下操作可换行并保持右对齐）。侧栏顶部的 `SidebarAppStatus` 组件可点击，临时暂停或恢复 WuGesture，并在图标右侧显示名称与程序集版本；品牌图标直接加载桌面宿主 `Resources\wu.svg`（矢量，随 `@resources` 别名解析；用 `?url` 导入为资源地址，因为 `vite-svg-loader` 默认把裸 `.svg` 导入当成 Vue 组件），与 exe/托盘使用的 `wu.ico` 来自同一母版。侧栏的导航、分类、程序、边缘操作、设置折叠分组、备份&恢复、关于&更新各自使用独立区域组件，页脚控制也独立封装；分类/程序子项动态来自当前配置，边缘操作和设置子项对应独立嵌套路由，备份&恢复（`/settings/backup`）与关于&更新（`/about`）是与分组同级的最外层入口。侧栏收起状态保存在 `uiSettings.sidebar.collapsed`，重建配置页面后保持不变。收起时热区通过 `v-show` 控制，侧栏自身以固定定位、`visibility`、透明度和鼠标事件状态隐藏；导航分组内容继续参与布局，因此不会压缩滚动高度或重置滚动位置。进入热区后淡入，离开侧栏后淡出。侧栏只有一个滚动区域：导航列（`.app-sidebar__nav`）整体滚动，展开后的分类/程序子项按内容自然撑开，分组内部不再单独滚动。页脚主题按钮为三态循环：`system → light → dark → system`，分别显示 `monitor` / `sun` / `moon` 图标并保存对应偏好；完整配色来源和自定义取色在「主题&外观」页。隐藏标题栏时（`uiSettings.appearance.hideTitleBar`），宿主整条自绘标题栏消失，`App.vue` 为 `.app-shell` 附加 `app-shell--frameless`（仅作标记）；标题栏显示与隐藏两种模式下，左侧边栏都贴边直角不内缩，窗口未最大化时附加 `app-shell--content-rounded`：应用最右侧 3px 留白 + 右侧主内容容器 `.app-shell__content` 四角 8px 圆角（外层底色 `--wg-sidebar-surface`、内容容器底色 `--md-sys-color-surface` 且保留纵向滚动裁切），最大化时不附加并贴满屏幕，状态由宿主 `window-state` / `status.windowMaximized` 同步。

- `全局` 采用单列表布局，直接编辑整张全局规则表，不显示左侧作用域区域。
- 页面切换使用方向感过渡：按顶部标签顺序向右切换时新页面从右侧滑入并渐显，向左切换时从左侧滑入并渐显，旧页面会轻微反向淡出；分类和程序子项切换与边缘操作、设置一样先完成路由切换，再由目标页面同步选中作用域，避免过渡中重复更新内容。`RouterView` 的过渡容器以路由名（`route.name`，无名时退回 `path`）作为 key，而不是 `fullPath`：同名路由只有参数或查询变化时（如 `/category/:name`、`/app/:name`、`/exclusions?selected=`）不再卸载重建页面，改由页面自身的 `watch` 更新选中项；只有跨页面切换才重建并播放滑动过渡。内容区用 `overflow-x: hidden` 裁掉过渡期间 16px 的横向位移，不会闪出横向滚动条；页面容器不按视口高度拉伸，`AppShell` 的 24px 底部内边距因此能在滚动到底时真正出现在最后一张卡片下方（边缘操作这类长页面不再紧贴窗口底部）。
- `分类` 和 `程序` 使用全局多级侧栏管理动态作用域，页面主体只展示当前分类/程序内容，不再重复显示内部作用域列表。
- `分类` 页右侧包含“应用程序”和“手势列表”两个区块；程序可同时加入多个分类，分类关联顺序决定相同手势的覆盖顺序，越靠前的分类优先级越高。
- `程序` 页顶部展示共享程序项，随后展示关联分类排序和手势列表；关联分类越靠上优先级越高，可通过拖拽或上移、下移箭头图标按钮（`IconActionButton size="compact"`，下移图标旋转 180°，带 tooltip 与禁用态）调整同手势冲突时的覆盖顺序，程序规则仍按 app 作用域单独维护。
- `边缘操作` 的触发角、摩擦边、边缘滚动、边缘点击分别通过独立子路由展示配置；页面左侧是屏幕示意图，触发角的热区在四角，摩擦边和边缘滚动的热区在四边（滚动按上下方向拆成两个按钮），边缘点击在每条边列出左/中/右三个按钮，点击热区或右侧卡片都会打开同一个独立弹窗编辑动作名称、启用状态、命令、鼠标键和参数；动作名称留空时显示命令摘要，再由触发类型、位置、鼠标键与滚轮方向兜底，关闭弹窗后自动保存。边缘点击页顶部提供 1–16 物理像素的感应宽度和按下提示全局开关，边缘滚动页顶部提供滚动提示全局开关；每条边缘点击和边缘滚动动作还可单独选择提示三态。示意图标注“对每一块显示器生效”，不按真实像素比例绘制触发范围。内容区宽度不足 1180px 时页面改为上下堆叠，示意图卡片按内容高度收缩，动作列表在下方继续滚动，不会互相覆盖。
- `排除项` 页维护排除项列表；可通过拖动鼠标或浏览 exe 添加程序（新条目默认禁用手势、不禁用边缘操作），每行可分别开关「禁用手势」和「禁用边缘操作」，两者可任意组合或同时关闭（都关时保留条目不产生拦截），列表会展示从 exe 路径动态提取的应用图标。
- `全局`、`分类` 和 `程序` 规则页会显示共享的作用域优先级提示，明确 `程序 > 分类 > 全局` 以及未命中当前层级时的继承关系。
- `设置` 的每个配置项通过独立子路由展示，侧栏分为「外观&提示」（主题&外观、侧栏、轨迹线、手势提示、音量&亮度提示）与「手势&行为」（手势灵敏度、应用行为）两个默认折叠的手风琴分组，以及「备份&恢复」「关于&更新」两个单页入口；本地导出、本地导入、恢复默认和 WebDAV 备份/恢复集中在「设置 > 备份&恢复」页，侧栏分组只保留导航入口。恢复默认会通过确认弹窗二次确认；本地导入在用户选好 JSON 文件后由桌面宿主再次确认覆盖，避免误选文件直接丢失配置。本地导入/导出只处理主配置 JSON，不包含窗口状态。页面中的调整会在输入变化时 debounce 自动保存，并在控件变更结束或离开页面时强制提交最后一次修改；普通自动保存成功不弹出 toast，保存失败仍会提示。本地编辑期间会避免宿主回传覆盖当前滑块值。设置页也包含开机自启动（默认关闭）、启动模式（普通 / 管理员 / 跳过 UAC）、关闭按钮行为，以及 WebDAV 地址、账号、密码和远程路径。开机自启动、全屏禁用等布尔项使用共享自定义复选控件，单选下拉（含启动模式）使用共享弹层式 `CustomSelect`。临时暂停只由侧栏状态标识和托盘菜单提供，不写入配置文件。轨迹线、音量/亮度 OSD 和底部提示窗预览分别内置在对应独立设置页顶部，音量/亮度 OSD 区块还提供实际桌面测试按钮；三个预览容器统一为 12 圆角、`outlineVariant` 描边和 `surfaceContainer` 底色，内部气泡/线条仍使用运行时动态变量；手势灵敏度使用 0–200% 连续滑块（默认 110），侧栏设置页可调唤醒距离。WebDAV 区域提供测试、恢复和保存按钮；当前 WebDAV 参数测试成功后，才允许把当前配置保存到远程或从远程恢复本地配置。三个操作互斥：任一操作进行中，其余按钮全部禁用，被点击的按钮显示“测试中…”“备份中…”或“恢复中…”，直到宿主回传 `webdav-result` 才恢复可用。密码输入框右侧有显示/隐藏按钮，切换时在 `password` 与 `text` 之间切换输入类型，并用 `eye`/`eye-off` 图标和 `aria-label` 同步状态；“更新”页的“启动时自动检查更新”复选卡片与“应用行为”页一致，最多占一行的一半宽度，窄屏下改为整行。
- `关于&更新` 是侧栏最外层的独立页面，包含「关于」「更新」「更新设置」三块卡片：「关于」介绍软件用途，提供 GitHub 与 Gitee 仓库地址外链，并只读展示当前版本；「更新」提供检查更新按钮、状态提示和“查看更新”入口，确认后才由全局更新弹窗下载、校验并重启安装，弹窗会注明实际使用的更新源以及回退原因；「更新设置」直接编辑更新源和启动时自动检查更新（原「设置 > 更新」页，旧 `/settings/update` 重定向到 `/about`）。
- 分类新增通过名称弹窗完成，不再使用左侧内联输入框；分类和程序名称都通过双击列表项后在弹窗里重命名。
- 分类页、程序页和排除项页添加程序时都会先显示前端弹窗，用户可通过“拖动选择窗口”将鼠标移到目标窗口后松开，或选择“浏览 exe 文件”作为备用方式；配置里已经有程序时，第三项“选择已有程序 →”会打开可搜索的已有程序列表，直接复用其名称、路径和图标。从侧栏「程序」分组新增程序时不显示该入口（避免重复添加已有程序），分类页把程序加入分类和排除项/程序动作仍保留。
- 程序列表和详情会展示从 exe 路径动态提取的应用图标；图标通过 WebView 消息传递，不写入配置文件。
- 规则表列为 `名称`、`手势`、`命令`，默认「MD3 经典」风格为零装饰线基线：行高 56、表头 12/16 次要色文字且透明无边框、无行分割线，行 hover/focus 使用整行实色 `surface-container-high`，区块卡无描边 16px 圆角 `surface-container` 底，键帽去描边并降为 `surface-container-highest` 底 + 次要色文字，删除按钮默认透明占位并在行 hover / focus-within / 按钮聚焦时显示；`expressive` 风格隐藏表头，行改为 60 高 / 16px 圆角的独立磁贴（8px 行距，无分割线），名称升为 15px/600 主列，命令列降为次级色，鼠标键/方向/滚轮改用 `secondary-container` / `primary-container` / `tertiary-container` 彩色徽章、键盘键帽保留 1px 描边与次级色，删除按钮默认隐藏并在行 hover / focus-within 时显示；双击规则行、点击手势列或点击命令列都会打开规则编辑弹窗。全局、动作库与排除项页的主操作位于页面头右侧（分别为「添加手势」「添加动作」「添加排除项」的带 `add` 图标文字按钮），分类与程序页保留分组内的「添加程序」「添加手势」文字按钮。页面标题与卡片标题重复处（全局/动作库/排除项）卡片头改为小号次要色计数摘要（「共 N 条手势 / 共 N 个动作 / 共 N 项」），分类页、程序页、边缘动作列表保留标题并在其后附计数（「程序 · 3 个」「手势列表 · 4 条」「动作列表 · 4 个」），搜索过滤有结果差异时统一显示「显示 M / N …」，并随新增、删除、搜索实时更新；侧栏工具区搜索框、新增与子项删除按钮对齐紧凑档 32，列表行前置图标（排除项、程序项、已有程序选择器、侧栏子项）统一为无底色块容器（列表行 32 + 图片 24，侧栏 24 + 图片 24 / SVG 20）。
- 动作库页的命令列与规则表一致（快捷键显示键帽、窗口动作显示键帽、音量/亮度/程序显示摘要），引用列为 `AppButton` `variant="tonal"` `size="sm"` 的小号胶囊按钮（「N 处」，0 处时禁用，点击查看引用位置）；点击后在“引用位置”弹窗里列出引用该动作的手势规则和边缘操作，点击条目直接跳转并打开对应编辑弹窗。动作库不再提供复制动作入口。
- 在手势列表删除规则后，如果它是该动作的最后一个引用，会再弹出确认框询问是否从动作库删除该动作；选择“保留”则动作库条目继续存在。
- 手势和边缘弹窗的“执行动作”字段不再使用下拉框：点击显示“添加动作”或当前引用名称的文本行，打开命令面板式选择器（搜索框自动聚焦，首项固定“＋ 新建动作”，下方按“最近使用 / 全部动作”分组并滚动）；选择已有动作会复制其命令，新建动作在保存时按“名称 + 命令”自动加入动作库，名称和命令都相同的动作会直接复用。
- 全局快速搜索会匹配手势规则的名称、手势、命令和作用域，以及分类、程序和排除项；点击规则会打开其编辑弹窗，点击分类、程序和排除项会定位对应项。
- 全局、分类和程序页的手势列表标题右侧，以及动作库页的动作列表标题右侧，都提供同一个 `SearchField`：默认只显示搜索图标，悬浮/聚焦或已有内容时展开。手势列表匹配名称、手势助记和命令摘要，动作库匹配名称和命令摘要；查询大小写不敏感，无结果时显示单独的“没有匹配的手势 / 动作”空态，和首次使用的空列表区分。
- 添加/编辑手势通过弹窗完成：名称、手势和「执行动作」引用在同一弹窗内编辑；手势区域是一个文本式录制控件，触发键和修饰键由录制结果自动写入并只读展示；仍可选择滚轮修饰（无/上/下）和触发方式（每格连续执行/松开时执行一次）。选择滚轮修饰后，方向手势可以留空表示按住直接滚动。
- 添加/编辑手势弹窗打开时会通过 WebView 消息暂停全局手势；手势录制由后端接管，前端只接收最终识别结果。
- 规则编辑、删除、快捷键录制、分类/App 变更会发送 `save-rules` 写入配置文件。
- 已移除编辑器内的手势提示区，只保留配置结果提示；toast 统一显示在顶部居中。新增、删除、重置、导入导出、WebDAV 操作和配置错误会通过 toast 弹出反馈，普通自动保存成功不弹出提示。

## WebView 消息流

前端发送：

- `"get-status"`
- `{ type: "ui-ready" }`：配置和初始路由都就绪后发送一次（正常情况下等浏览器画出首帧，窗口被启动动画遮住时由 200 ms 兜底定时器发出），宿主据此显示主窗口并结束启动动画（重复或手动刷新后的消息会被忽略）。
- `{ type: "select-application", requestId: "...", category: "..." }`
- `{ type: "pick-application-window", requestId: "...", category: "..." }`
- `{ type: "open-application-folder", path: "C:\\...\\app.exe" }`：在资源管理器中打开程序所在目录（程序存在时选中文件）。
- `{ type: "open-data-folder" }`：用资源管理器打开当前配置目录（便携模式为 `<exeDir>`，标准模式为 `%AppData%/WuGesture`）。
- `{ type: "set-portable-mode", enabled: true/false }`：请求切换便携模式；宿主先检测程序目录可写并写固定切换标记，再启动重启进程并正常退出，新进程完成迁移后生效；失败回发 `config-result` 且不重启。
- `{ type: "start-gesture-recording", requestId: "..." }`
- `{ type: "stop-gesture-recording" }`
- `{ type: "set-gesture-paused", paused: true/false }`：仅控制规则编辑/录制期间的临时暂停。
- `{ type: "set-user-paused", paused: true/false }`：控制与托盘菜单一致的临时用户暂停，不写入配置文件。
- `{ type: "start-hotkey-recording", requestId: "..." }`
- `{ type: "stop-hotkey-recording" }`
- `{ type: "save-rules", rules: [{ scope, mouseButton, modifierButtons, pattern, actionName, action }, ...], applications: [{ name, displayName, path, categories }, ...], edgeActions: [...], uiSettings: {...} }`
- `{ type: "webdav-test", rules: [...], applications: [...], edgeActions: [...], uiSettings: {...} }`
- `{ type: "webdav-save", rules: [...], applications: [...], edgeActions: [...], uiSettings: {...} }`
- `{ type: "webdav-restore", rules: [...], applications: [...], edgeActions: [...], uiSettings: {...} }`
- `{ type: "export-config", rules: [...], applications: [...], edgeActions: [...], uiSettings: {...} }`
- `{ type: "import-config" }`：宿主打开文件选择框，用户选好文件后弹出覆盖确认；取消选择或选择“否”都不会改动配置。
- `{ type: "reload-rules" }`
- `{ type: "reset-rules" }`
- `{ type: "preview-level-osd", kind: "volume|brightness" }`
- `{ type: "diagnose-brightness" }`：「亮度调节检测」请求宿主枚举所有活动显示器并做无破坏性读写自检；等待结果期间按钮禁用，前端不重复发送。
- `{ type: "start-overlay-positioning", target: "volume|brightness|gestureHint" }`：开始对应浮层的全屏拖拽定位（先落盘当前草稿）。
- `{ type: "stop-overlay-positioning" }`：结束当前浮层定位并保留最终偏移。
- `{ type: "check-update" }`：手动检查更新。
- `{ type: "start-update" }`：下载并安装当前提示的新版本。
- `{ type: "cancel-update" }`：取消正在进行的下载。
- `{ type: "open-update-page" }`：在浏览器中打开发布页。

后端发送：

- `{ type: "status", status: "running|paused|...", isPortable: true/false, dataDirectory: "...", windowMaximized: true/false }`：运行状态与便携模式信息；前端据此设置 `state.isPortable` / `state.dataDirectory` / `state.isWindowMaximized`（缺失时分别回落 `false` / 空字符串 / `false`）。
- `{ type: "window-state", maximized: true/false }`：窗口最大化状态变化时由宿主在 `Resize` 中推送（仅状态变化发送，最小化期间不推送）；前端据此更新 `state.isWindowMaximized`（缺失 `maximized` 回落 `false`），用于切换最右侧 3px 留白 + 右侧主内容容器 8px 圆角与最大化贴满（标题栏显示/隐藏均生效）。
- `{ type: "rules", appVersion: "v...", keyDisplayNames: { "Control": "Ctrl", "Oem6": "]" }, rules: [{ scope, mouseButton, modifierButtons, pattern, wheelModifier, executeOnWheel, actionName, actionType, ... }], applications: [{ name, displayName, path, categories, icon }, ...], edgeActions: [...], uiSettings: { appearance: { theme, colorSource, seedColor, schemeVariant, uiStyle, iconVariant, systemAccent, ... }, sidebar: { collapsed }, update: { checkForUpdates, source }, onboarding: { welcomeCompleted }, ... }, ... }`；`modifierButtons` 为触发后按下的 `left` / `right` / `middle` 子集，缺省为 `[]`；`wheelModifier` 为 `up`/`down` 时表示方向手势叠加了滚轮修饰，`pattern` 可以为空表示按住直接滚动；`executeOnWheel` 决定每格连续执行还是松键执行一次。`appVersion` 来自程序集版本，仅用于配置界面展示，不写入配置文件；`uiSettings.sidebar.collapsed` 保存侧栏收起状态；`uiSettings.onboarding.welcomeCompleted` 决定是否自动弹出首次引导；`categories` 的顺序决定分类规则冲突时的覆盖顺序，越靠前优先级越高，其中 `uiSettings.appBehavior.excludedApplications` 的运行态消息项会额外带 `icon`，不写入配置文件。`uiSettings.appearance.systemAccent` 只出现在宿主下发的消息里，由宿主读取 Windows 强调色，不写入配置文件。`edgeActions` 项包含 `enabled`、`triggerType`、`location`、`mouseButton`、`wheelDirection`、`frictionCount`、`actionName` 和 `action`；`actionName` 为空表示使用命令摘要；`action` 为 `program` 时还会带运行态的 `programName` / `programIcon` / `programMissing`。
- `{ type: "application-selected", requestId: "...", name: "...", displayName: "...", path: "...", category: "...", icon: "..." }`：用户取消选择或窗口拾取被取消时也会回传同样的消息，`name` / `path` 为空，前端据此清理待处理请求。
- `{ type: "gesture-recorded", requestId: "...", button: "right|middle", modifiers: ["left", ...], pattern: ["Down", "Right"] }`
- `{ type: "hotkey-recorded", requestId: "...", keys: ["Control", "W"] }`
- `{ type: "gesture-action-failed", pattern: ["Down", "Right"], action: "动作名", error: "..." }`：手势动作执行失败；前端用 Snackbar 提示，同一错误 5 秒内只提示一次。
- `{ type: "edge-action-failed", action: "动作名", error: "..." }`：边缘动作执行失败；提示方式同手势动作失败。
- `{ type: "config-result", operation: "save|export|import|reload|reset|action|portable-switch|open-folder", success: true|false, message: "..." }`；`save` 成功只更新内部状态，其余明确操作结果显示 toast，任意失败均显示错误 toast（便携模式切换/打开目录失败通过该消息反馈）。
- `{ type: "webdav-result", operation: "test|save|restore", success: true/false, message: "..." }`
- `{ type: "overlay-positioning", target: "volume|brightness|gestureHint", phase: "started|moved|ended|canceled", offsetX, offsetY }`：全屏拖拽定位进度与最终偏移；前端实时写回对应浮层的偏移字段，松手（`ended`）由宿主落盘配置。
- `{ type: "brightness-diagnostic", ok: true, displays: [{ deviceName, deviceId, modelId, displayName, isPrimary, isWmiMatched, wmiOutcome, ddcOutcome, channel, currentBrightness, supported, reason }] }` 或 `{ type: "brightness-diagnostic", ok: false, error: "..." }`：亮度调节检测结果。`channel` 为 `wmi` / `ddc` / `unsupported`；`ddcOutcome` 为 `writable` / `readonly` / `unusable`；`wmiOutcome` 为 `writable` / `unmatched` / `unreadable` / `write-failed`；`currentBrightness` 为 0–100 或 `null`（不可读）；`reason` 为细分原因说明；主屏优先排序。前端归一化到 `state.brightnessDiagnostics`。
- `{ type: "update-available", currentVersion, latestVersion, source, preferredSource, notes, publishedAt, htmlUrl, assetName, assetSize, manual }`：发现新版本；`source` 是实际提供发行版的源，`preferredSource` 是设置里选择的源，两者不同表示已自动回退；`manual` 为 `false` 时表示启动自动检查。
- `{ type: "update-none", currentVersion }`：手动检查后确认已是最新版本。
- `{ type: "update-error", message }`：检查更新失败。
- `{ type: "update-progress", phase: "downloading|verifying|extracting|elevating", percent, receivedBytes, totalBytes }`：下载和准备进度。
- `{ type: "update-failed", message }`：下载、校验或启动更新程序失败。
- `{ type: "update-restarting", message }`：更新程序已启动，应用即将退出重启。
- `{ type: "update-completed", version, message }`：更新成功后首次启动、Web 界面完成 `get-status` 后由宿主发送一次；前端提示更新成功、关闭更新弹窗并切换到“关于&更新”页。

`uiSettings.appearance` 当前包含：

- `theme`：`system` / `light` / `dark`
- `colorSource`：`preset`（默认）/ `custom` / `system`
- `seedColor`：六位十六进制种子色，默认 `#529EF1`
- `schemeVariant`：调色板变体，默认 `tonalSpot`；当前由预设/配置使用，UI 不单独暴露选择器
- `uiStyle`：界面风格包 id，默认 `default`；由 `theme/uiStyles.ts` 注册表归一化（未知/非法回落 `default`）并写入 `data-ui-style`，对应 `styles/ui-styles/_<id>.scss`。当前已注册「MD3 经典」`default`、「Expressive 胶囊」`expressive` 和「Fluent 轻量」`fluent`（默认配置仍为 `default`，用户在「主题&外观 > 界面风格」手动切换）；配置字段、载荷、宿主归一化、首屏缓存和主题&外观页选择控件链路均已打通
- `iconVariant`：图标风格偏好，`default`（默认，普通/未选中图标线性，侧栏导航与列表当前选中/激活项实心）/ `auto`（跟随界面风格：`default` 线性，`expressive` / `fluent` 填充）/ `line`（强制线性）/ `filled`（强制填充）；用户在「主题&外观 > 图标风格」切换，手动选择后切换界面风格不改变图标变体，选回 `auto` 恢复联动、选回 `default` 恢复空心/选中实心；前端 Normalizer 只接受 `default` / `auto` / `line` / `filled` 白名单（空白与大小写宽松处理，非法/空值回落 `default`），随配置保存、导入导出和 WebDAV 同步，并经 `rules` 消息的 `appearance.iconVariant` 下发；首屏以 `localStorage`（`wugesture.icon-variant.v1`）缓存上次偏好
- `hideTitleBar`：是否隐藏自绘标题栏，默认 `false`；由「主题&外观 > 窗口」的「隐藏标题栏」开关切换，随配置保存、导入导出和 WebDAV 同步。开启后宿主整条自绘标题栏消失、页面铺满客户区（不新增拖动区/窗口按钮，可用 Win+方向键、Alt+F4、Alt+Space 操作窗口）；标题栏显示/隐藏均保持左侧栏贴边直角不内缩，仅右侧主内容容器四角 8px 圆角 + 应用最右侧 3px 留白，最大化时取消留白与圆角
- `systemAccent`：仅运行态字段，宿主每次下发读取到的 Windows 强调色；前端 Normalizer 会保留它，但保存/导入/导出/WebDAV 的 payload 会删除，不写入配置文件
- `lightTitleBarColor` / `lightTitleBarTextColor` / `darkTitleBarColor` / `darkTitleBarTextColor`：由前端根据当前色板的 `surface-container-low` / `onSurface` 回写（标题栏底色与侧边栏默认表面 `--wg-sidebar-surface` 同色），宿主据此重绘自绘标题栏和托盘菜单，保证标题栏与侧边栏同色、文字对比度充足

`uiSettings.appBehavior` 当前包含：

- `launchAtStartup`
- `startMode`：`normal`（默认）/ `admin` / `skip-uac`；旧 payload 缺少该字段但带 `runAsAdministrator: true` 时归一化为 `admin`
- `closeButtonBehavior`
- `targetWindowMode`：`start-window`（默认，手势按下位置所在的顶层窗口）或 `current-window`（动作执行时的活动窗口）
- `excludedApplications: [{ name, displayName, path, disableEdgeActions }]`

`uiSettings.mouseTrail` 当前包含：

- `enabled`
- `inactiveColor`
- `activeColor`
- `inactiveThickness`
- `activeThickness`
- `inactiveOpacity`
- `activeOpacity`

`uiSettings.gestureHint` 当前包含：

- `enabled`
- `showGesturePath`：是否在提示窗右侧显示本次识别到的手势方向，默认 `true`；关闭后 Classic 不显示路径文字、Expressive 不显示路径徽章、Fluent 不显示次级色路径小字，极简胶囊始终不显示路径
- `displayDurationMs`
- `fadeDurationMs`
- `fontFamily`
- `fontSize`
- `textColor`
- `backgroundColor`
- `backgroundOpacity`
- `horizontalPadding`：左右内边距（DIP，0–64，默认 20）；手势提示宽度始终按内容自适应，已移除 `widthPercent` / `autoWidth`
- `heightPercent`：提示高度占工作区高度的百分比（2–25，默认 5，高度按屏幕高度百分比计算；宿主规则提示最小高度下限为 24 DIP×DPI，不再以造型预设高度为下限）
- `cornerRadiusFollowPreset`：是否跟随造型预设圆角（默认 `true`；为 `false` 时使用 `cornerRadius`，允许 0 直角；旧配置缺该字段时由归一化按旧 0 哨兵/默认值推断）
- `cornerRadius`：自定义圆角（像素，默认 16、范围 0–80，仅在 `cornerRadiusFollowPreset` 为 `false` 时生效）
- `appearanceTheme`：`follow`（默认，跟随界面风格并使用界面主题色板）/ `classic` / `expressive` / `fluent` / `minimal`（仅 `follow` 取用界面主题色板，显式 fluent 与其它造型使用自定义颜色）
- `offsetX` / `offsetY`：以屏幕工作区中心为原点的偏移，默认 0,0 居中，范围 ±2000；旧 `bottomOffsetPercent` 读入后丢弃、不写回

`uiSettings.levelOsd` 当前为新 schema（不保留旧扁平字段/兼容迁移代码）：`{ enabled, volume, brightness }`，其中 `volume` / `brightness` 各为同一组完整卡片字段，`gestureHint` 独立：

- `enabled`：音量/亮度提示总开关
- `volume` / `brightness` 卡片字段：
- `displayDurationMs`
- `fadeDurationMs`
- `backgroundColor`
- `backgroundOpacity`
- `textColor`
- `trackColor`
- `accentColor`：进度条强调色（音量默认 `#64C8FF`、亮度默认 `#FFC828`）
- `width`：手动宽度（像素，120–480，默认 210），仅 `autoWidth` 为 `false` 时生效
- `autoWidth`：是否使用造型预设宽度（默认 `true`；`true` 用 classic 260 / expressive 240 / fluent 300 / minimal 300，`false` 用 `width`；旧配置缺 `autoWidth` 时按旧 `autoSize` 推断为 `autoWidth`，缺省 `true`）
- `heightPercent`：高度占造型预设高度的百分比（整型，50–200，默认 100）；有效高度 `round(造型预设高度 × heightPercent / 100)`，造型预设高度 classic 120 / expressive 220 / fluent 56 / minimal 64；已移除 `height` 与 `autoSize`
- `cornerRadiusFollowPreset`：是否跟随造型预设圆角（默认 `true`；为 `false` 时使用 `cornerRadius`，允许 0 直角；旧配置缺该字段时按旧 0 哨兵/默认 20 推断）
- `cornerRadius`：自定义圆角（像素，默认 20、范围 0–210，仅在 `cornerRadiusFollowPreset` 为 `false` 时生效）
- `classicRowGap`：MD3 经典（classic）造型顶部内容行（图标/标签/读数）与底部进度条行之间的纵向行间距（DIP，默认 24，范围 0–48）；仅 classic 造型（含 `appearanceTheme = follow` 且界面风格解析为 classic）生效，默认 24 还原旧布局（顶行 16–68、进度条 92–96、底部留白 24），按卡片高度/u 动态收敛并保留 8u 底边距（`实际行距 = min(clamp(value,0,48), max(0, 高度/u - 80))`），小卡片自动收敛不重叠/不溢出；其它造型忽略
- `textScale` / `iconScale`：OSD 文字/图标相对各造型预设尺寸的缩放百分比（整型，默认 100，范围 25–400）；`textScale` 缩放标签与读数文字（classic/expressive/fluent/minimal），`iconScale` 缩放 classic/fluent/minimal 图标与 expressive 圆形及内部图标；渲染/预览实际生效范围收敛到 25–150%（`LEVEL_OSD_SCALE.renderMax`），文字放大时 classic/fluent/minimal 同步扩宽读数预留区，expressive 圆形放大时按纵向可用空间与卡片宽度收敛并下移读数，保持不重叠/不溢出
- `appearanceTheme`：`follow`（默认）/ `classic` / `expressive` / `fluent` / `minimal`（Fluent 造型含显式选择时优先取用界面主题色板）
- `offsetX` / `offsetY`：当前卡片相对屏幕工作区中心为原点的偏移，默认 0,0 居中，范围 ±2000

`uiSettings.gestureSensitivity` 当前包含：

- `percent`：0-200 的连续灵敏度百分比，默认 110

`uiSettings.update` 当前包含：

- `checkForUpdates`：进程启动时是否自动检查一次更新，默认 `true`
- `source`：`gitee`（默认）或 `github`，作为检查更新时的首选源；另一个源只在首选源没有更高版本时才参与比较，两个源都会按版本号取较高者，且不会安装不高于当前版本的包

`uiSettings.onboarding` 当前包含：

- `welcomeCompleted`：首次启动的四屏欢迎引导是否已完成，默认 `false`。完成、跳过关窗（含 Esc 和点击遮罩）都会写回 `true`；标记随主配置导出/导入和 WebDAV 同步，因此恢复配置后不会重复弹出。想重看时从侧栏「?」打开的帮助弹窗点「重新观看引导」，该操作不会清除标记。

## 测试

前端单元测试使用 Vitest，测试文件与被测模块同目录，命名为 `*.test.js`（已迁移到 TypeScript 的模块使用 `*.test.ts`）：

```powershell
pnpm test
```

类型检查单独执行，`pnpm typecheck` 会依次跑两份配置：`tsconfig.json` 检查 `src` 下的 `.ts`、`.d.ts` 和 `.vue`（存量 `.js` 不纳入），`tsconfig.checkjs.json` 再对 `src\constants` 与 `src\utils` 的 `.js` 开启 `checkJs`：

```powershell
pnpm typecheck
```

Vitest 直接复用 `vite.config.js` 的路径别名，不需要额外的测试配置。测试文件与被测模块同目录，当前覆盖 `utils` 下的纯函数：`gestureEditorNormalizers`（枚举回退、数值收敛、作用域解析、排除项进程名归一化/去重与两个独立开关默认 true/false 及显式 false 保留、边缘操作合并、动作名称去空白与边缘点击鼠标键、边缘点击提示三态与全局开关、边缘滚动提示全局开关、手势提示显示手势路径默认值与开关、感应宽度收敛、启动模式白名单与旧 `runAsAdministrator` 迁移、托盘隐藏后的配置界面释放策略与自定义分钟数收敛）、`gestureEditorPayloads`（配置 payload 映射，含边缘操作名称、边缘点击按键、程序参数与提示三态）、`gestureEditorViewModels`（宿主消息到编辑器模型）、`gestureEditorCollections`（侧栏条目聚合）、`gestureEditorRuntimeMessages`（动作失败文案与去重窗口）、`gestureDirectionSegments`（八个方向箭头旋转、未知片段和滚轮上下）、`hotkeyFormatter`（键名先拆后映射、空输入与未知键回退）、`listCount`（未过滤「共 N」/过滤「显示 M / N」口径、inline 模式与非法数值夹紧）、`theme/scheme`（颜色归一化、8 套预设、色板确定性、动态强调色回退、标题栏派生）、`theme/uiStyles`（风格注册表 id 唯一/规范/默认项、`expressive` / `fluent` 注册与 `_expressive.scss` / `_fluent.scss` 对应、与 `ui-styles/_index.scss` 同步、`normalizeUiStyle` 回退与大小写、Fluent 冷中性令牌正文 ≥7:1 / 次要文字 ≥4.5:1 对比度与偏冷校验）、`theme/overlayPalette`（浮层色板派生与 `overlayAppearance` 外观主题白名单、follow/显式 fluent 映射）、`overlayAppearance`（预设尺寸/圆角、Fluent 300×56 与 48/8 预设及预览换算、classic 行间距默认 24/收敛/短卡片不溢出、四造型文字与图标缩放 25–400% 与 150% 渲染收敛及 expressive 安全收敛）、`theme/applyUiStyle`（`data-ui-style` 写入、缓存读写、非法缓存/宿主注入回落 `default`）、`theme/iconVariant`（默认偏好 `default` 未选中线性/选中实心、`auto` 风格映射、手动 `line` / `filled` 覆盖、切换界面风格保持手动选择、显式覆盖最高优先级、非法偏好回落 `default` 与首屏缓存）、`components/ui/AppIcon`（SSR 渲染断言默认空心/选中实心、风格联动、手动偏好、显式 `variant`、未知图标回退、尺寸与 `aria-hidden`）、`components/sidebar/sidebarSelection`（侧栏当前路径与命名路由参数匹配）、`utils/gestureEditorNormalizers`（`iconVariant` 白名单含 `default`、非法回落 `default`）、`components/form/customSelectKeyboard`（下拉展开时 Esc 关闭下拉并阻止冒泡、不关闭外层弹窗；下拉关闭时 Esc 不拦截、仍关闭外层弹窗；连续两次 Esc 逐层关闭）、`overlayPositioning`（定位目标校验、按目标写入 `levelOsd.volume/brightness` 卡片偏移并夹紧）、`overlayAppearanceEditor`（三对象归一化、三卡片草稿复制、保存合并、重置仅当前对象、对象×造型参数支持度：仅 follow 取色板/显式 fluent 支持自定义颜色、`classicRowGap` 仅 classic OSD 显示）、`overlayPreview`（单卡片 OSD/手势提示预览样式换算、音量/亮度按 kind 取色、仅 follow 取色板与显式 fluent 自定义颜色、classic 行间距进度条位置、文字/图标缩放样式 25–400%/150% 收敛与预览等比缩放下限）、`overlayEditorKeyboard`（Esc 独占与确认弹窗例外）、`components/overlay/OverlayAppearanceEditor`（SSR 渲染三对象切换/独立预览/造型支持参数组/仅 follow 色板与显式 fluent 自定义颜色/行间距与文字图标缩放显隐 25–400%/每行重置按钮/底部三个测试按钮与取消保存/层级与 960px 窄屏断点，`useOverlayAppearanceEditor` 覆盖三卡片草稿实时预览与保存/取消/重置仅当前项/切换对象、`OverlaySettingsPages` 覆盖设置页精简、双预览与入口，`useGestureConfigPersistence` 覆盖 `previewGestureHint` 消息）；`constants\gestureEditorOptions` 覆盖边缘动作类型选项分层（四类边缘操作都继承独立基类并包含打开文件/程序，且各触发方式有独立扩展列表），`gestureEditor\modules\useGestureRuleEditor` 覆盖重复手势判断（含修饰键集合与触发键顺序），`gestureEditor\modules\useGestureConfigPersistence` 覆盖边缘操作立即保存与本地保护解除时机以及亮度调节检测请求/回传/预览失败流程，`brightnessDiagnostics` 覆盖亮度检测结果归一化与展示文案，`gestureEditor\context\useEditorConfigBridge` 覆盖 `brightness-diagnostic` 消息路由与 `status` 便携字段，`gestureEditor\modules\useGesturePortableMode` 覆盖打开配置目录/切换消息与浏览器预览静默，`gestureEditor\modules\useGestureUpdater` 覆盖便携与标准模式下均可检查/开始更新，`pages/settings/components/BrightnessDiagnosticCard` 与 `PortableModeSettings` 用 SSR 覆盖卡片各状态，`gestureEditor/context/useEditorExclusions` 覆盖新条目默认开关/重复添加保留已有开关/更新单开关保留另一个并保存，`pages/exclusions/ExclusionsPage` 用 SSR 覆盖两个开关文案与状态、页面描述和切换补丁处理函数，`utils/windowChrome` 覆盖 `resolveAppShellClasses`（显示/隐藏标题栏 × 最大化四种组合：未隐藏+非最大化仅 `content-rounded`、未隐藏+最大化无类、隐藏+非最大化 `frameless`+`content-rounded`、隐藏+最大化仅 `frameless`；frameless 只跟 hideTitleBar、内容圆角只跟非最大化、空设置/缺省安全回落），`pages/settings/theme/themeSettingsPage` 用 SSR 覆盖「窗口」卡片与「隐藏标题栏」开关默认关闭/开启选中，`gestureEditor/context/useEditorConfigBridge.test.js` 覆盖 `status.windowMaximized` 与 `window-state`（含缺字段回落 `false`），`utils/gestureEditorNormalizers.test.js` 覆盖 `hideTitleBar` 默认 false/保留 true/PascalCase，`theme/scheme.test.ts` 断言标题栏底色取 `surface-container-low`、文字取 `on-surface`。`*.test.js` / `*.test.ts` 不参与 `vite build`，也被桌面工程的增量前端构建排除。

## 构建

前端构建由桌面工程驱动，完整命令、输出路径和增量规则见仓库根目录 [项目结构](../../../PROJECT_STRUCTURE.md) 的“WebView 前端”和“构建与发布”两节，这里不重复。前端侧只需注意：

- 正常构建/发布不需要手动执行 `pnpm build`；`WuGesture.App.csproj` 会在 `.NET` 构建前自动调用 `vite build`，源文件未变化时会跳过。
- 手动 `pnpm build` 只用于单独验证前端，产物落在 `Web\dist`（已被 Git 忽略），不会进入发行包。
- `pnpm typecheck` 只做类型检查，不产出文件；CI 在格式检查和单元测试之间执行该步骤。

## 何时更新此文件

在修改以下内容时同步更新：

- Web 目录结构
- 页面、路由、布局或复用组件
- 前端构建配置和输出路径（仅前端侧约定，宿主侧构建见根文档）
- 前端收发的 WebView 消息（宿主侧处理逻辑见根文档）
- 前端测试结构、测试命令或测试框架
- TypeScript 配置、类型检查脚本或 CI 检查步骤
- 规则编辑器、边缘操作或设置页的核心职责
- 设计令牌、颜色角色、Typescale、形状/间距/动效令牌或主题类型
- 图标资产和共享 UI 组件职责

编码约定：

- 新增页面、布局或复用组件时，同步核对本文件的目录树、职责描述和页面列表，保持与实际源码树一致。
- 新模块和新组件使用 TypeScript；不要主动迁移存量 `.js` 文件，除非正在重写该模块（历史依据见 `docs\design\md3-redesign-plan.md` 附录 D）。

## 2026-12-17 补充：#16 未匹配方向预览自适应与超长彩蛋

- 本次只调整 C# 宿主识别与覆盖层渲染（见根 `PROJECT_STRUCTURE.md` 同名补充）：`GestureRuntimeDefaults.MaxGestureSteps` 12 → 64；未匹配方向预览弹窗自适应宽高、单行横向展开并忽略固定宽/高百分比；未匹配且方向数 >20 时内容替换为内部写死的随机中文短语（`你是故意找碴是不是？` / `你干嘛~哈哈~哎哟~`）。
- 前端设置页、外观编辑器、`GestureHintPreview.vue` 预览（前端预览仍展示普通规则提示示例，不涉及未匹配方向/彩蛋模式）在后端修改阶段无需变更。
- 最终修正（2026-12-17，后端改动）：同一笔手势内固定首次抽中的彩蛋短语，首次出现时播放对应内置语音（`Resources\Sounds\*.mp3`，`%LocalAppData%\WuGesture\sounds\` 缓存，DirectShow 以相对系统音量 50% 播放），松手/命中规则/清除/其它提示覆盖立即停止。
- 彩蛋开关（2026-12-17 追加，前后端联动）：`uiSettings.gestureHint.easterEggEnabled`（默认 `true`）——`DEFAULT_UI_SETTINGS.gestureHint` 与 `constants/gestureEditorUiDefaults.js` 新增默认值，`normalizers/gestureHint.js` 归一化保留用户关闭值，`uiContract.snapshot.json` 的 `uiDefaults.gestureHint` 新增 `easterEggEnabled: true`；设置页 `pages/settings/components/GestureHintSettings.vue` 在「显示触发提示」下方新增 `ToggleCheckbox`「启用彩蛋」（2026-12-17 调整：已去掉说明文字，仅保留 label；并新增默认关闭的「彩蛋音效」开关，见文末同名补充），关闭后不播放语音且仍显示方向箭头；外观编辑器草稿/保存保留该字段、`resetOverlayEditorTarget` 不重置它（`easterEggSoundEnabled` 默认 `false`，独立于彩蛋总开关，关闭时仍显示彩蛋短语但不播放，见文末同名补充）。测试扩展 `OverlaySettingsPages.test.ts`、`gestureEditorNormalizers.test.js`、`overlayAppearanceEditor.test.js`；`pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 44 文件 751 通过（8 跳过）。
- 待办文档 `docs\design\待办项.md`（原 `ui-followup-plan.md`）新增 #17「边缘操作插件化/拓展化」想法（用户仍在思考，未排期、不实施），不涉及前端实现；另记录 #18–#20 三项待办：#18「手势预览命中但松键不执行」已于 2026-12-17 在后端完成（`GestureSession` 规则预览方向序列快照 + `GestureTrackingController` 松键回退与短轨迹命中即执行，无前端/配置改动，详见根 `PROJECT_STRUCTURE.md` 的 #18 补充与 `docs\design\待办项.md` 第 18 节）；#19 外观编辑器手势提示预览/宽度内边距/实时保存改造已于 2026-12-17 完成（见文末同名补充）；#20 排除项手势与边缘操作双开关已于 2026-12-17 完成（见文末同名补充）。

## 2026-12-17 补充：#19 手势提示内边距/圆角跟随/预览修复与编辑器实时保存

- **默认值 / limits / normalizer**：`constants/gestureEditorUiDefaults.js` 的 `gestureHint` 移除 `widthPercent`/`autoWidth`，改为 `horizontalPadding: 20`、`heightPercent: 5`、`cornerRadiusFollowPreset: true`、`cornerRadius: 16`；`levelOsd.volume/brightness` 默认 `width: 210`、`autoWidth: true`、`heightPercent: 100`、`cornerRadiusFollowPreset: true`、`cornerRadius: 20`，删除 `height`/`autoSize`。`constants/gestureEditorLimits.js`：`levelOsdWidth` 120–480（fallback 210）、`levelOsdHeightPercent` 50–200（fallback 100）、`levelOsdCornerRadius` fallback 20，删除 `levelOsdHeight`；`hintHorizontalPadding` 0–64（fallback 20）、`hintHeightPercent` 2–25、`hintCornerRadius` 0–80（fallback 16），删除 `hintWidthPercent`。`utils/normalizers/gestureHint.js` 与 `utils/normalizers/levelOsd.js` 通过 `overlayAppearance.resolveOverlayCornerRadiusFollowPreset` 兼容旧 0 哨兵/默认值推断，跟随预设且数值 `<=0` 回填默认 16/20，显式关闭允许 0 直角；手势提示旧 `bottomOffsetPercent` 搭配 28 圆角先归 0 再推断；提示 `heightPercent` 夹 2–25（默认 5）、OSD `heightPercent` 夹 50–200（默认 100）；`levelOsd` 的 `autoWidth` 取 `card.autoWidth ?? card.autoSize ?? true`（旧 `autoSize` 推断兼容），旧 `height` 不再读取。`constants/uiContract.snapshot.json`：limits 删除 `levelOsdHeight`、新增 `levelOsdHeightPercent {50,200}`、`hintHeightPercent.max=25`；`uiDefaults.levelOsd.volume/brightness` 新增 `autoWidth: true`、`heightPercent: 100` 并删除 `height`/`autoSize`，同步边界与默认值。
- **预览换算**：`utils/overlayPreview.js` 的 `buildGestureHintPreviewStyle` 宽度恒为 `fit-content`，高度按 `heightPercent` 2–25 线性映射到 32–180px（`32 + (p - 2) / 23 × 148`，保留两位小数）作为 `--hint-min-height`，圆角按 `cornerRadiusFollowPreset` 解析（跟随预设：minimal 取预览高度一半、其它取造型预设；自定义：夹到预览高度一半，允许 0 直角），新增 `--hint-padding-x`（`horizontalPadding` 夹 0–64、默认 20）；`buildLevelOsdPreviewStyle` 宽度 = `autoWidth !== false ? preset.width : card.width`（`autoWidth` 缺省按 true；非法宽度回落预设宽），高度 = `max(1, round(preset.height × heightPercent / 100))`（`heightPercent` 夹 50–200、默认 100），并传入 `card.cornerRadiusFollowPreset`；`GestureHintPreview.vue` 移除各造型固定 padding，统一 `padding: 0 var(--hint-padding-x, 20px)`，高度/字号/圆角/内边距/透明度均随样式变量实时变化。
- **编辑器**：`OverlayAppearanceEditor.vue` 移除底部「取消/保存」，仅保留左侧三个测试按钮；说明/重置提示改为实时保存与「确认后立即应用并保存」；手势提示宽度/自动宽度开关替换为「左右内边距」滑块（0–64，备注默认 20），高度滑块范围 2–25%（默认 5，备注显示默认值与造型预设高度）；OSD 宽度行为手动 `width` 滑块（120–480，默认 210，自适应时备注显示 `自适应（预设 X px）`）并在右侧提供「自适应宽度」按钮（`data-editor-auto-width`，点击置 `autoWidth=true`，拖动滑块自动置 `autoWidth=false`），高度行为 `heightPercent` 滑块（50–200，默认 100，备注 `预设高度 X px × N% = 实际 Y px（默认 100%）`）并在右侧提供「自适应高度」按钮（`data-editor-auto-height`，点击把 `heightPercent` 重置为 100，`aria-pressed` 在 100% 时为 true）；手势提示与 OSD 圆角改为「跟随造型预设」开关 + 自定义圆角滑块（跟随预设时禁用、备注显示预设/自定义值与默认值）；各滑杆传入 `:default-value` 显示默认值刻度（备注同时标出默认值）；预览内容固定 560×360 舞台居中；`onBeforeUnmount` 调用 `flushEditorSave`。`useOverlayAppearanceEditor.js` 新增 250ms 防抖自动保存（`OVERLAY_EDITOR_SAVE_DEBOUNCE_MS`）与 `flushPendingSave`：草稿修改后防抖保存一次，连续调整只保留最后一次；关闭/Esc/下一次打开前/组件卸载/effect scope 销毁时 flush 并避免重复保存；打开初始化与切换对象不触发保存；重置确认后清除计时器、仅重置当前对象并立即持久化；保留显式 `save()`。
- **刻度组件与设置页**：`components/form/BaseRange.vue` 新增 `defaultValue` prop，传入时在滑轨按比例渲染默认值刻度（`data-range-default` / `data-range-default-progress` / `data-range-default-marker`），未传保持单 `<input>`；`utils/rangeProgress.js` 输出保留两位小数。`pages/settings/components/SettingsField.vue` 新增 `as` prop（默认 `label`，圆角行用 `div`）；`GestureSensitivitySettings.vue`、`MouseTrailSettings.vue`、`OverlayOffsetControls.vue`、`SidebarSettings.vue` 与编辑器滑杆均接入 `:default-value`（轨迹线 `activeOpacity` 默认 100 仍落在最右端）。
- **测试与验证**：新增 `components/form/BaseRange.test.ts`；扩展 `composables/useOverlayAppearanceEditor.test.js`（打开不保存、250ms 防抖合并保存、连续调整、切换对象保留草稿、关闭/卸载 flush、重置立即保存不重复、显式 save、OSD 宽度自适应/高度百分比实时预览与重置、旧配置按 `autoSize` 推断 `autoWidth`）、`components/overlay/OverlayAppearanceEditor.test.ts`（SSR 三对象/内边距与圆角跟随开关/OSD 自适应宽度与高度按钮/无取消保存/固定预览舞台）、`pages/settings/components/OverlaySettingsPages.test.ts`（各设置页滑杆默认值标记）、`utils/gestureEditorNormalizers.test.js`（OSD `autoSize`→`autoWidth` 推断与 `heightPercent` 50–200 夹紧）、`utils/overlayAppearanceEditor.test.js`（重置字段移除旧 `height`/`autoSize`、新增 `autoWidth`/`heightPercent`，自适应宽高按钮逻辑与有效高度换算）、`utils/overlayPreview.test.js`（高度 2–25→32–180 线性映射、圆角跟随/自定义含 0、内边距/字号/透明度反映到样式；OSD 预览 `autoWidth` 预设/手动宽度、高度 `round(preset × heightPercent / 100)` 50/100/150/200%）。`pnpm format:check`、`pnpm typecheck` 通过；`pnpm test` 45 个测试文件 779 项通过（8 项既有跳过）。后端同步见根 `PROJECT_STRUCTURE.md` 同名补充（构建 0 警告 0 错误、测试 902 项全部通过且新增 `LevelOsdSizingTests`、`dotnet format --verify-no-changes` 通过）。

## 2026-12-17 补充：#20 排除项拆分为「禁用手势」「禁用边缘操作」两个独立开关

- **模型/归一化/payload**：`utils/normalizers/applications.js` 的 `normalizeExcludedApplication` 新增 `disableGestures: Boolean(application?.disableGestures ?? true)`（缺省/旧数据为 true，显式 false 保留），`disableEdgeActions` 维持 `?? false`；`utils/gestureEditorPayloads.js` 写回配置时输出 `disableGestures` 与 `disableEdgeActions`；`pages/settings/composables/useUiSettingsDraft.js` 的 `getExclusionSignature` 纳入 `disableGestures`；`constants/uiContract.snapshot.json` 的 `uiDefaults.appBehavior.excludedApplications` 仍为 `[]`（无默认条目结构）未改。宿主侧对应 `ExcludedApplicationConfig.DisableGestures = true`、`GestureConfigNormalizer` / `ApplicationExclusionMatcher.NormalizeApplications` 透传、`WebViewRulesPayloadFactory` 输出 `disableGestures`；语义上 `IsGestureExcluded` 只看手势开关、`IsEdgeActionExcluded` 只看边缘开关，见根 `PROJECT_STRUCTURE.md` 同名补充。
- **新增与更新**：`gestureEditor/context/useEditorExclusions.js` 新条目经归一化默认带 `disableGestures: true`、`disableEdgeActions: false`；重复添加已有条目保留原开关；`updateExcludedApplication` 按补丁更新并归一化保存。`useGestureExclusionsStore` / `useGestureQuickSearchStore` 不构造新排除项对象（只展示/匹配），无需默认值改动。
- **页面**：`pages/exclusions/index.vue` 每行两个 `ToggleCheckbox`「禁用手势」「禁用边缘操作」（`v-model` 分别绑定 `application.disableGestures` / `application.disableEdgeActions`，`data-exclusion-toggle="gestures"` / `edge-actions`，`@change` 调用 `pages/exclusions/exclusionToggles.js` 的 `updateExclusionDisableGestures` / `updateExclusionDisableEdgeActions` 提交 `{ disableGestures }` / `{ disableEdgeActions }` 保存补丁）；页面描述改为「按需禁用这些程序的手势或边缘操作」；开关组 `.exclusion-item__toggles` 紧凑排列且可换行，≤720px 与删除按钮移到名称列下方。
- **测试与验证**：扩展 `utils/gestureEditorNormalizers.test.js`、`utils/gestureEditorPayloads.test.js`；新增 `gestureEditor/context/useEditorExclusions.test.js`、`pages/exclusions/ExclusionsPage.test.ts`（SSR 两个开关文案/默认与状态、页面描述、切换补丁处理）。`pnpm format:check`、`pnpm typecheck` 通过；`pnpm test` 47 个测试文件 787 项通过（8 项既有跳过）。后端见根 `PROJECT_STRUCTURE.md` 同名补充（构建 0 警告 0 错误、测试 913 项全部通过、`dotnet format --verify-no-changes` 通过）。
- **文档**：`docs/design/待办项.md` 顶部 Summary、总览 #20 行与第 20 节改为已完成并记录实现/兼容/测试与验证数字；已排期计划内待办清零（仅 #17 思考中、#8 与「其它低优先遗留」搁置）。

## 2026-12-17 补充：彩蛋设置调整（彩蛋默认开启 + 「彩蛋音效」开关默认关闭）

- **默认值与归一化**：`constants/gestureEditorUiDefaults.js` 的 `gestureHint` 新增 `easterEggSoundEnabled: false`（`easterEggEnabled` 保持 `true`）；`utils/normalizers/gestureHint.js` 输出 `easterEggSoundEnabled: Boolean(settings?.easterEggSoundEnabled ?? false)`，默认关闭、保留用户 `true`/`false`，经 `normalizeObjectKeys` 兼容宿主 PascalCase 的 `EasterEggSoundEnabled`；`constants/uiContract.snapshot.json` 的 `uiDefaults.gestureHint` 新增 `easterEggSoundEnabled: false`。宿主侧见根 `PROJECT_STRUCTURE.md` 同名补充（仅 `easterEggEnabled && easterEggSoundEnabled` 时播放，关闭音效仍显示彩蛋短语但不播放；旧配置缺字段默认 false）。
- **设置页**：`pages/settings/components/GestureHintSettings.vue` 的「启用彩蛋」`ToggleCheckbox` 去掉 note 说明文字（只保留 label「启用彩蛋」，保持彩蛋神秘感）；紧邻其下新增第二个 `ToggleCheckbox`「彩蛋音效」（`v-model="draft.gestureHint.easterEggSoundEnabled"`，无 note，`@change` 触发 `commit()` 持久化），位于「显示触发提示」与预览之间，风格与现有开关一致。
- **外观编辑器**：`utils/overlayAppearanceEditor.js` 的草稿/保存通过 `normalizeGestureHintSettings` 自动保留 `easterEggSoundEnabled`，`OVERLAY_EDITOR_RESET_FIELDS.gestureHint` 不包含 `easterEggEnabled` 与 `easterEggSoundEnabled`，重置不改动两个行为开关。
- **测试与验证**：`pages/settings/components/OverlaySettingsPages.test.ts` 删除原说明文字断言，改为断言页面包含「启用彩蛋」「彩蛋音效」、不含彩蛋说明文字且仅「显示触发提示」保留 note；`utils/gestureEditorNormalizers.test.js` 新增 `easterEggSoundEnabled` 默认 false/保留 true/PascalCase 兼容用例；`utils/overlayAppearanceEditor.test.js` 覆盖草稿与保存保留两个开关、重置不重置、重置字段清单不含二者。`pnpm format:check`、`pnpm typecheck` 通过，`pnpm test` 47 个测试文件 788 项通过（8 项既有跳过）。

## 2026-12-17 补充：#21 隐藏标题栏、标题栏与侧边栏同色去边框与最大化状态同步

- **默认值 / 归一化 / 契约**：`constants/gestureEditorUiDefaults.js` 的 `DEFAULT_UI_SETTINGS.appearance` 新增 `hideTitleBar: false`；`utils/normalizers/appearance.js` 输出 `hideTitleBar: Boolean(settings?.hideTitleBar ?? false)`（默认关闭、保留用户开启的 true，经 `normalizeObjectKeys` 兼容 PascalCase `HideTitleBar`）；`constants/uiContract.snapshot.json` 的 `uiDefaults.appearance` 新增 `hideTitleBar: false`、`webViewMessageTypes` 新增 `"window-state"`；`constants/gestureEditorOptions.js` 的 `WEBVIEW_MESSAGE_TYPES` 新增 `windowState: 'window-state'`。宿主侧对应 `AppearanceUiSettings.HideTitleBar`、`WebViewRulesPayloadFactory` 输出 `hideTitleBar`、`WebViewMessageTypes.WindowState`、`WebViewOutboundPayloadFactory.Status(..., windowMaximized)` 与 `WindowState(bool maximized)`，见根 `PROJECT_STRUCTURE.md` 同名补充。
- **配色 / 无边框样式**：`theme/scheme.ts` 的 `deriveTitleBarColors` 底色由 `surface` 改为 `surface-container-low`（`light['surface-container-low']` / `dark['surface-container-low']`），文字保持 `on-surface`，使宿主标题栏与侧边栏默认表面 `--wg-sidebar-surface` 同色；`theme/scheme.test.ts` 同步断言。新增 `utils/windowChrome.js` 的 `resolveAppShellClasses(uiSettings, isWindowMaximized = false)`：`app-shell--frameless` 仅由 `hideTitleBar` 决定、`app-shell--content-rounded` 仅由 `!isWindowMaximized` 决定（未隐藏+非最大化返回 `['app-shell--content-rounded']`，未隐藏+最大化返回 `[]`，隐藏+非最大化返回 `['app-shell--frameless', 'app-shell--content-rounded']`，隐藏+最大化返回 `['app-shell--frameless']`）。`App.vue` 以 `editor.state.uiSettings` 与 `editor.state.isWindowMaximized` 计算并绑定类；CSS 增加 `box-sizing: border-box`、`.app-shell` 统一 `--wg-sidebar-surface` 底、`.app-shell--content-rounded { padding-right: 3px; }` 与 `.app-shell--content-rounded > .app-shell__body > .app-shell__content { border-radius: 8px; }`，`.app-shell__content` 保留 `overflow-y: auto; overflow-x: hidden; scrollbar-gutter: stable` 并设 `--md-sys-color-surface` 底（圆角直接随滚动容器裁切，不用 `clip-path`，不影响页面内 fixed 弹窗与全屏覆盖层）；左侧边栏保持贴边直角不内缩，最大化时取消右侧留白与内容圆角贴满屏幕。
- **主题页与状态桥接**：`pages/settings/theme/index.vue` 新增「窗口」`SettingsSectionCard`（说明隐藏标题栏后自绘标题栏整条消失、页面铺满窗口，且设置随配置保存、导入导出和 WebDAV 同步）与「隐藏标题栏」`ToggleCheckbox`（`v-model="draft.appearance.hideTitleBar"`、说明可用 Win+↑/↓/←/→、Alt+F4 与 Alt+Space 操作窗口、`@change="saveAppearance"` 持久化）；`scheduleAppearance` 在 `typeof window === 'undefined'` 时直接返回以支持 SSR 测试。`gestureEditor/context/editorState.js` 新增 `isWindowMaximized: false`；`useEditorConfigBridge` 处理 `status` 时写 `state.isWindowMaximized = Boolean(message.windowMaximized)`，新增 `window-state` 分支写 `state.isWindowMaximized = Boolean(message.maximized)`（缺字段回落 false）。
- **测试与验证**：扩展 `theme/scheme.test.ts`（标题栏底色 `surface-container-low`）、`utils/gestureEditorNormalizers.test.js`（`hideTitleBar` 默认 false/保留 true/PascalCase）、`gestureEditor/context/useEditorConfigBridge.test.js`（`status.windowMaximized` 与 `window-state` 同步及缺字段回落）；新增 `utils/windowChrome.test.js`（标题栏显示/隐藏 × 最大化四种组合、frameless 只跟 hideTitleBar、内容圆角类只跟非最大化、空设置与缺省回落等 10 项）、`pages/settings/theme/themeSettingsPage.test.ts`（SSR 渲染「窗口」卡片与「隐藏标题栏」开关默认关闭/开启后选中）。`pnpm format:check`、`pnpm typecheck` 通过；`pnpm test` 49 个测试文件 803 项通过（8 项既有跳过；2026-12-17 圆角/留白位置修正后复验，未改 C#、未重跑 dotnet）。后端见根 `PROJECT_STRUCTURE.md` 同名补充（构建 0 警告 0 错误、测试 925 项全部通过、`dotnet format --verify-no-changes` 通过）。
- **文档**：`docs/design/待办项.md` 顶部 Summary/第 7 行、总览 #21 行与第 21 节改为已完成并记录来源/方案取舍/配置契约/实现要点/测试与验证数字；根与 Web `PROJECT_STRUCTURE.md` 同步字段、消息、样式、页面、测试与状态；未提交。
