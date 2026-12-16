/**
 * 界面风格注册表。
 *
 * 风格 = 注册表（id + 元数据）+ 独立令牌包 SCSS（`styles/ui-styles/_<id>.scss`）。
 * 前端注册表是判定风格 id 是否合法的唯一来源：宿主只做宽松格式校验，未注册的 id
 * （旧配置、手动编辑、尚未实现的风格）在这里统一回落 `default`。
 *
 * 新增「风格」三步（纯令牌可零组件改动；需要新视觉钩子时给节点补 `data-*` 属性）：
 * 1. 新建 `src/styles/ui-styles/_<id>.scss`，只在 `:root[data-ui-style='<id>']` 下覆盖 `--wg-*`
 *    语义变量（必要时少量 `--md-sys-*`），或用 `[data-ui-style='<id>'] [data-list-row]` 等
 *    data-* 钩子选择器补充，不得覆盖组件内部 class；
 * 2. 在 `src/styles/ui-styles/_index.scss` 按需 `@use '<id>'`；
 * 3. 在下方 `UI_STYLES` 增加一项（`id` 使用小写 kebab-case，最长 32 个字符）。
 * 运行时会自动把注册表 id 写入 `document.documentElement.dataset.uiStyle`，测试会检查注册表与
 * `_index.scss` 的 `@use` 是否同步，不需要改组件或另建白名单。
 */

export const DEFAULT_UI_STYLE = 'default'

export const UI_STYLE_ID_MAX_LENGTH = 32

/** 风格 id 规范：小写 kebab-case，只包含字母、数字和单个连字符。 */
export const UI_STYLE_ID_PATTERN = /^[a-z0-9]+(?:-[a-z0-9]+)*$/

export interface UiStyleDefinition {
  /** 写入 `document.documentElement.dataset.uiStyle` 的风格 id，同时对应 `styles/ui-styles/_<id>.scss`。 */
  readonly id: string
  /** 未来设置页展示用的名称。 */
  readonly label: string
  /** 未来设置页展示用的说明。 */
  readonly description: string
  /** 是否为基线风格：令牌基线直接来自 `:root`，不额外覆盖任何变量。 */
  readonly base?: boolean
  /** 与该风格配套的令牌包文件（位于 `src/styles/ui-styles/`）。 */
  readonly stylesheet: string
}

/** 已实现的界面风格注册表：基线 `default`、圆润卡片/胶囊节奏的 `expressive` 与 Windows 11 原生感的 `fluent`。 */
export const UI_STYLES: readonly UiStyleDefinition[] = Object.freeze([
  Object.freeze({
    id: DEFAULT_UI_STYLE,
    label: 'MD3 经典',
    description: '原味 Material 3：Filled Card、键帽与灰阶层级，克制、信息密度高。',
    base: true,
    stylesheet: '_default.scss'
  }),
  Object.freeze({
    id: 'expressive',
    label: 'Expressive 胶囊',
    description: '圆润卡片与胶囊节奏：去描边的 24px 区块卡、16px 行磁贴、彩色手势徽章，危险操作后置显示。',
    stylesheet: '_expressive.scss'
  }),
  Object.freeze({
    id: 'fluent',
    label: 'Fluent 轻量',
    description:
      'Windows 11 原生感：偏冷中性表面、4–8px 小圆角、SettingsCard 式发丝分隔列表与 Segoe UI Variable 字体栈。',
    stylesheet: '_fluent.scss'
  })
])

const REGISTERED_UI_STYLE_IDS: ReadonlySet<string> = new Set(UI_STYLES.map(style => style.id))

/** 只规范格式（trim + 小写 kebab-case + 长度上限），不检查是否已注册；格式非法时返回空字符串。 */
export function canonicalUiStyleId(value: unknown): string {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  if (normalized.length === 0 || normalized.length > UI_STYLE_ID_MAX_LENGTH) {
    return ''
  }

  return UI_STYLE_ID_PATTERN.test(normalized) ? normalized : ''
}

/** 是否为注册表中已实现的风格 id。 */
export function isUiStyleId(value: unknown): boolean {
  const id = canonicalUiStyleId(value)
  return id !== '' && REGISTERED_UI_STYLE_IDS.has(id)
}

/** 归一化风格 id：未知、空值或格式非法时回落 `default`。 */
export function normalizeUiStyle(value: unknown): string {
  const id = canonicalUiStyleId(value)
  return id !== '' && REGISTERED_UI_STYLE_IDS.has(id) ? id : DEFAULT_UI_STYLE
}
