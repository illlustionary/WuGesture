# Web 前端文件位置索引
`src/WuGesture.App/Web` 的纯文件位置索引，只记录路径与极短职责。前端由桌面宿主通过 WebView2 加载，构建、宿主侧脚本与输出路径见仓库根目录 [PROJECT_STRUCTURE.md](../../../PROJECT_STRUCTURE.md)。

## 根目录
```text
src/WuGesture.App/Web
├─ index.html
├─ package.json
├─ pnpm-lock.yaml
├─ pnpm-workspace.yaml
├─ tsconfig.json
├─ tsconfig.checkjs.json
├─ uno.config.js
├─ vite.config.js
├─ PROJECT_STRUCTURE.md
└─ src/
```
- `index.html`：Vite HTML 入口，仅保留 `#app`。
- `package.json`：依赖与 dev/build/test/typecheck/format 脚本。
- `pnpm-lock.yaml`、`pnpm-workspace.yaml`：依赖锁定与 pnpm 工作区配置。
- `tsconfig.json`：TS/Vue 类型检查配置与路径别名。
- `tsconfig.checkjs.json`：`constants`、`utils` 的 JS 类型检查配置。
- `uno.config.js`：UnoCSS 配置（颜色映射 MD3 语义令牌）。
- `vite.config.js`：Vite、SVG 加载器、路径别名与 Vitest 配置。
- `PROJECT_STRUCTURE.md`：本文件。

## src 入口与目录
```text
src/
├─ main.js
├─ App.vue
├─ env.d.ts
├─ styles.scss
├─ router/
├─ styles/
├─ theme/
├─ types/
├─ assets/
├─ icons/
├─ components/
├─ composables/
├─ constants/
├─ gestureEditor/
├─ utils/
└─ pages/
```
- `main.js`：Vue 挂载入口，套用缓存的配色、风格与图标偏好。
- `App.vue`：应用根组件，挂载侧栏、路由页面、外观编辑器、全局弹窗与全局轻提示宿主，启用启动首次聚焦守卫。
- `env.d.ts`、`styles.scss`：类型声明；全局样式入口按序 `@use` 各样式层。

## 各目录关键文件
### router
- `router/index.ts`：hash 模式路由实例。
- `router/routeTransition.ts`：路由过渡判定与外层/嵌套路由 key 解析。
- `router/routes/index.ts`：聚合基础页面与各子路由模块。
- `router/routes/scopeRoutes.ts`：分类、程序嵌套路由。
- `router/routes/edgeRoutes.ts`：边缘操作子路由（corner/friction/wheel/click）。
- `router/routes/settingsRoutes.ts`：设置子路由与旧路径重定向。
### styles
- `styles/_base.scss`：reset、焦点环、滚动条与原生控件样式。
- `styles/_components.scss`：页面共用容器与辅助类。
- `styles/tokens/`：MD3 令牌与别名（`_color`、`_typescale`、`_shape`、`_spacing`、`_control`、`_elevation`、`_motion`、`_state`、`_aliases`、`_list`、`_layout`，`_index.scss` 汇总）。
- `styles/ui-styles/`：界面风格令牌包（`_default.scss`、`_expressive.scss`、`_fluent.scss`、`_index.scss`）。
### theme 与 types
- `theme/tokens.ts`：令牌类型契约与 `colorVar` 工具。
- `theme/palettes.ts`：8 套预设 seed 色板与默认色。
- `theme/scheme.ts`：MD3 配色引擎（生成浅/深色板）。
- `theme/applyScheme.ts`：色板注入 `<style id="md-scheme">` 并缓存。
- `theme/uiStyles.ts`：界面风格注册表（`default`/`expressive`/`fluent`）。
- `theme/applyUiStyle.ts`：写入 `data-ui-style` 并同步缓存。
- `theme/iconVariant.ts`：图标变体偏好解析、响应式状态与缓存。
- `theme/overlayPalette.ts`：浮层预览用的浅/深角色色板。
- `types/ui.ts`：基础控件共享类型契约。
### assets 与 icons
- `assets/fluent/regular/`：49 个 Fluent Regular 线性 SVG 图标。
- `assets/fluent/filled/`：49 个 Fluent Filled 填充 SVG 图标。
- `assets/fluent/LICENSE.md`、`NOTICE.md`：图标许可与来源对照。
- `icons/appIcons.js`：图标键到 `{ line, filled }` 组件的唯一注册表。
### components
- `app/AppGlobalDialogs.vue`：全局弹窗统一挂载点。
- `app/AppToastHost.vue`：全局轻提示（Toast）渲染宿主。
- `dialog/`：`BaseDialog`、`ConfirmDialog`、`HelpDialog`、`QuickSearchDialog`、`UpdateDialog`、`WelcomeDialog`。
- `form/`：`BaseInput`、`BaseRange`、`AppCheckbox`、`CustomSelect`、`SearchField`、`ToggleCheckbox`、`customSelectKeyboard.ts`。
- `gesture/`：`GestureRuleDialog`、`GestureRuleList`、`GestureTrajectorySvg`、`GestureTrajectoryPreviewDialog`、`ActionDialog`、`ActionCreateDialog`、`ActionPickerDialog`、`ActionReferenceField`、`ActionCommandLabel`、`HotkeyHint`；`rule-dialog/fields/` 为规则字段子组件。
- `layout/`：`AppShell.vue` 页面外壳、`NestedRouteView.vue` 嵌套路由承载（设置子页 FadeForwards 过渡）。
- `overlay/`：`OverlayAppearanceEditor.vue` 全屏外观编辑器、`LevelOsdPreview.vue`、`GestureHintPreview.vue`。
- `picker/PickerShell.vue`、`rules/RulesSection.vue`：选择器共用弹窗外壳 / 规则页共用区块。
- `scope/`：`ApplicationListItem`、`ProgramPickerDialog`、`ScopeCreateDialog`、`ScopePriorityNotice`。
- `sidebar/`：`AppSidebar`（展开/仅图标/收起、形态过渡与拖拽调宽）、导航/状态/页脚分区组件、共享分组正文 `Sidebar*GroupBody`、rail 分组气泡 `SidebarRailPopover`（定位计算与悬停计时 `sidebarRailPopover.js`）、`sidebarModes.js`（三态顺序、状态转换与控制图标/文案）、`settingsNavigation.ts`、`sidebarSelection.js`。
- `ui/`：`AppButton`、`AppChip`、`AppDivider`、`AppIcon`、`EmptyState`、`HoverBubble`、`IconActionButton`。
### composables
- `useAppearanceTheme.ts`：主题、界面风格与图标偏好同步。
- `useOverlayAppearanceEditor.ts`：外观编辑器草稿、预览与自动保存。
- `usePickerList.ts`、`useExistingProgramPicker.js`：选择器搜索高亮与滚动定位 / 已有程序面板。
- `useQuickSearch.js`、`useWelcomeFlow.js`：全局快速搜索 / 欢迎与帮助流程。
- `useSidebarOverlay.js`、`useSidebarScopeActions.js`：侧栏三态循环（完整展开/仅图标/收起悬浮）、显隐过渡与宽度持久化 / 分类程序操作。
- `useAppToast.ts`：全局轻提示队列（时限、悬停暂停、堆叠上限）。
- `useStartupFocusGuard.ts`：启动首次自动聚焦抑制（用户交互前 blur 文档首个可聚焦元素）与 `FOCUSABLE_SELECTOR`。
- `useModalFocusTrap.ts`：共享模态焦点陷阱（嵌套弹窗焦点栈、Tab 循环、初始聚焦、捕获 Esc、关闭恢复焦点），供 `BaseDialog` 与 `OverlayAppearanceEditor` 复用。
- `useUiReadyNotification.js`：`ui-ready` 上报。
### constants
- `gestureEditorOptions.js`：选项、枚举、消息类型与动作类型常量。
- `gestureEditorUiDefaults.js`：UI 设置与边缘操作默认模板。
- `gestureEditorLimits.js`：输入限制常量。
- `gestureEditorBrowserPreviewData.js`：浏览器预览示例数据。
- `uiContract.snapshot.json`：UI 契约快照。
### gestureEditor
- `context/gestureEditorContext.ts`：共享单例上下文与 facade 组装。
- `context/editorState.ts`、`context/editorIds.ts`：模块级单例状态与 id 生成。
- `context/editorHost.ts`：宿主 router 绑定与统一导航入口。
- `context/useEditorConfigBridge.js`：宿主消息桥接。
- `context/useEditorApplicationFlow.js`、`context/useEditorExclusions.js`：应用选择与排除项流程。
- `modules/`（规则与数据）：`useGestureScopes`、`useGestureApplications`、`useCategoryApplications`、`useGestureRuleEditor`、`useGestureActionLibrary`。
- `modules/`（配置与宿主）：`useGestureConfigPersistence`、`useGesturePortableMode`、`useGestureUpdater`、`useGestureEditorWebViewBridge`、`useGestureExtensions`。
- `modules/`（导航与通知）：`useGestureEditorNavigation`、`useGestureEditorNotifications`、`useGestureEditorApplicationPicker`。
- `gestureEditor/modules/useGestureExtensions.ts`：扩展列表/索引/启用/执行/安装更新卸载消息封装、共享超时控制器与操作结果流程。
### utils
- `utils/normalizers/`：按域拆分的归一化纯函数（外观、侧栏、轨迹、提示、OSD、行为、WebDAV、更新、浮层、排除项、动作、边缘操作、作用域、UI 设置等，模块均为 `.ts`，`index.ts` 汇总，测试按场景拆分为 `index.test.js`、`index.appearance.test.js`、`index.hints.test.js`、`index.uiSettings.test.js`、`index.edgeAction.test.js`）。
- `utils/overlayAppearance.ts`：浮层造型预设与尺寸/圆角换算。
- `utils/overlayAppearanceEditor.ts`、`overlayEditorKeyboard.ts`：外观编辑器对象/重置逻辑与 Esc 纯函数。
- `utils/overlayPreview.ts`：浮层预览样式构建与缩放。
- `utils/brightnessDiagnostics.ts`：亮度检测结果归一化与文案。
- `utils/gestureEditorPayloads.ts`、`gestureEditorViewModels.ts`：保存载荷与视图模型转换。
- `utils/gestureEditorFormatters.ts`、`gestureEditorRuntimeMessages.ts`：展示文案与失败消息去重。
- `utils/gestureEditorCollections.ts`、`gestureEditorRuleIdentity.ts`：侧栏条目聚合与应用键 / 规则身份键。
- `utils/gestureActionLibrary.ts`：动作定义创建、复制与校验工具。
- `utils/extensions.ts`：兼容汇总入口，再导出 `utils/extensions/index.ts`。
- `utils/extensions/`：扩展域按职责拆分——`constants.ts`（状态/超时/文案常量）、`types.ts`、`primitives.ts`、`normalize.ts`（列表/索引归一化）、`version.ts`（版本解析与可更新判断）、`status.ts`（状态与可用性）、`badges.ts`（徽标与列表派生）、`formatters.ts`（路径/关键词/结果文案）、`actionGroups.ts`（动作分组）、`index.ts`（汇总）、`testFixtures.ts`（扩展相关测试共享夹具）。
- `utils/clamp.ts`：共享 `clampNumber`，`overlayAppearance.ts` 与 `overlayPreview.ts` 复用（后者保留兼容导出）。
- `utils/gestureDirectionSegments.ts`：手势方向与滚轮片段角度。
- `utils/gestureTrajectory.ts`：轨迹归一化、SVG 路径/样式、匀速时长与方向示意生成。
- `utils/hotkeyFormatter.ts`：快捷键键名格式化与拆分。
- `utils/listCount.ts`、`listSearch.ts`：列表计数摘要与搜索匹配。
- `utils/rangeProgress.ts`、`windowChrome.ts`：滑块进度 / 外壳类名解析。
### pages
- `pages/global/index.vue`：全局规则页。
- `pages/category/index.vue`、`composables/useCategoryPage.js`：分类规则页与私有逻辑。
- `pages/app/index.vue`、`composables/useAppPage.js`：程序规则页与私有逻辑。
- `pages/actions/index.vue`、`components/ActionUsageDialog.vue`：动作库页与引用位置弹窗。
- `pages/edge/index.vue`：边缘操作页；`components/` 为屏幕示意图、开关设置与动作卡片/弹窗；`composables/useEdgeActionDraft.js` 草稿逻辑；`edgeScreenHotspots.ts` 热区数据。
- `pages/exclusions/index.vue`、`exclusionToggles.js`：排除项页与开关补丁。
- `pages/settings/index.vue`：设置子页（应用行为页含手势灵敏度卡片）；`components/` 为各设置卡片（轨迹线、手势提示、OSD、灵敏度、应用行为、侧栏、扩展、备份&恢复、WebDAV、便携模式、更新、亮度检测）；`composables/useUiSettingsDraft.js` 草稿与防抖保存。
- `pages/settings/components/ExtensionsSettings.vue`：扩展设置页编排与状态组合（启动隐藏任务栏开关、工具栏、页签、结果提示、详情/卸载确认）；子组件位于 `extensions/`：`InstalledExtensionsList.vue`、`ExtensionLibraryList.vue`、`ExtensionDetailDialog.vue`、`_extensionCards.scss`（含共享 `extension-path` 路径样式 mixin）。
- `pages/settings/components/extensionsSettingsModel.ts`：扩展设置页签/详情解析与安装卸载按钮状态纯逻辑（测试 `extensionsSettingsModel.test.ts`）。
- `pages/settings/theme/`：主题&外观页（`index.vue`、`components/PalettePresetGrid.vue`、`components/ThemePreview.vue`）。
- `pages/about/index.vue`、`components/AboutUpdatePanel.vue`：关于&更新页。
- `pages/dev/md3/index.vue`：仅开发环境的 MD3 令牌预览页。

## 测试
- 单元测试使用 Vitest，`*.test.js` / `*.test.ts` 与被测模块同目录；命令与约定见 `package.json` 与根目录 `AGENTS.md`。
