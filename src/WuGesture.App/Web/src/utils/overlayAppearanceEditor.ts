/**
 * 全屏外观编辑器的纯逻辑：编辑对象、可编辑字段、重置范围与造型支持度。
 *
 * 音量提示、亮度提示、手势提示三者完全独立编辑：
 * - 音量 / 亮度各自对应 `uiSettings.levelOsd.volume` / `levelOsd.brightness` 卡片配置；
 * - 手势提示对应 `uiSettings.gestureHint`；
 * - 编辑器只修改当前对象的「外观与内容」字段；总开关与位置偏移仍归设置页管理，重置不会改动它们。
 */

import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { DEFAULT_UI_STYLE } from '@/theme/uiStyles'
import { isFollowOverlayTheme, resolveOverlayCardStyle, type OverlayCardStyle } from '@/utils/overlayAppearance'
import { normalizeGestureHintSettings } from '@/utils/normalizers/gestureHint'
import { normalizeLevelOsdCardSettings } from '@/utils/normalizers/levelOsd'
import { cloneUiSettings } from '@/utils/normalizers/uiSettings'

export const OVERLAY_EDITOR_TARGETS = {
  volume: 'volume',
  brightness: 'brightness',
  gestureHint: 'gestureHint'
} as const

export type OverlayEditorTarget = (typeof OVERLAY_EDITOR_TARGETS)[keyof typeof OVERLAY_EDITOR_TARGETS]

export type NormalizedUiSettings = ReturnType<typeof cloneUiSettings>
export type LevelOsdCardSettings = ReturnType<typeof normalizeLevelOsdCardSettings>
export type GestureHintSettings = ReturnType<typeof normalizeGestureHintSettings>

export interface OverlayEditorDraft {
  shareConfig: boolean
  volume: LevelOsdCardSettings
  brightness: LevelOsdCardSettings
  gestureHint: GestureHintSettings
}

export interface OverlayEditorUiSettingsInput {
  levelOsd?: {
    shareConfig?: unknown
    volume?: unknown
    brightness?: unknown
  } | null
  gestureHint?: unknown
}

export interface OverlayEditorSupportGroup {
  id: 'layout' | 'colors' | 'content'
  visible: boolean
  classicRowGap?: boolean
  customColors?: boolean
}

export interface OverlayEditorSupport {
  target: OverlayEditorTarget
  style: OverlayCardStyle
  isOsd: boolean
  followsTheme: boolean
  usesPaletteColors: boolean
  supportsCustomColors: boolean
  supportsGesturePath: boolean
  supportsClassicRowGap: boolean
  groups: OverlayEditorSupportGroup[]
}

export const OVERLAY_EDITOR_TARGET_OPTIONS: readonly { value: OverlayEditorTarget; label: string }[] = [
  { value: OVERLAY_EDITOR_TARGETS.volume, label: '音量提示' },
  { value: OVERLAY_EDITOR_TARGETS.brightness, label: '亮度提示' },
  { value: OVERLAY_EDITOR_TARGETS.gestureHint, label: '手势提示' }
]

/** 重置时仅重置当前编辑对象的外观与内容参数，保留总开关与定位偏移。 */
export const OVERLAY_EDITOR_RESET_FIELDS = {
  volume: [
    'displayDurationMs',
    'fadeDurationMs',
    'backgroundColor',
    'backgroundOpacity',
    'textColor',
    'trackColor',
    'accentColor',
    'width',
    'autoWidth',
    'heightPercent',
    'cornerRadiusFollowPreset',
    'cornerRadius',
    'appearanceTheme',
    'classicRowGap',
    'textScale',
    'iconScale',
    'shadowSpread',
    'shadowBlur',
    'shadowOpacity',
    'shadowOffsetX',
    'shadowOffsetY',
    'shadowColor',
    'hideIcon',
    'hideText'
  ],
  brightness: [
    'displayDurationMs',
    'fadeDurationMs',
    'backgroundColor',
    'backgroundOpacity',
    'textColor',
    'trackColor',
    'accentColor',
    'width',
    'autoWidth',
    'heightPercent',
    'cornerRadiusFollowPreset',
    'cornerRadius',
    'appearanceTheme',
    'classicRowGap',
    'textScale',
    'iconScale',
    'shadowSpread',
    'shadowBlur',
    'shadowOpacity',
    'shadowOffsetX',
    'shadowOffsetY',
    'shadowColor',
    'hideIcon',
    'hideText'
  ],
  gestureHint: [
    'showGesturePath',
    'displayDurationMs',
    'fadeDurationMs',
    'fontSize',
    'textColor',
    'backgroundColor',
    'backgroundOpacity',
    'horizontalPadding',
    'heightPercent',
    'cornerRadiusFollowPreset',
    'cornerRadius',
    'appearanceTheme'
  ]
} as const

export function normalizeOverlayEditorTarget(value: unknown): OverlayEditorTarget {
  return (Object.values(OVERLAY_EDITOR_TARGETS) as readonly unknown[]).includes(value)
    ? (value as OverlayEditorTarget)
    : OVERLAY_EDITOR_TARGETS.volume
}

export function createOverlayEditorDraft(uiSettings?: OverlayEditorUiSettingsInput | null): OverlayEditorDraft {
  return {
    shareConfig: uiSettings?.levelOsd?.shareConfig !== false,
    volume: normalizeLevelOsdCardSettings(uiSettings?.levelOsd?.volume, 'volume'),
    brightness: normalizeLevelOsdCardSettings(uiSettings?.levelOsd?.brightness, 'brightness'),
    gestureHint: normalizeGestureHintSettings(uiSettings?.gestureHint)
  }
}

/** 把编辑器草稿写回完整 uiSettings；未编辑的其他设置块保持原样，最后由现有归一化/保存流程收敛。 */
export function applyOverlayEditorSave(
  uiSettings: unknown,
  draft?: Partial<OverlayEditorDraft> | null
): NormalizedUiSettings {
  const next = cloneUiSettings(uiSettings)
  next.levelOsd.shareConfig = Boolean(draft?.shareConfig ?? next.levelOsd.shareConfig ?? true)
  next.levelOsd.volume = normalizeLevelOsdCardSettings(draft?.volume, 'volume')
  next.levelOsd.brightness = normalizeLevelOsdCardSettings(draft?.brightness, 'brightness')
  next.gestureHint = normalizeGestureHintSettings(draft?.gestureHint)
  return next
}

function resetFields<T extends object, K extends keyof T>(section: T, defaults: T, fields: readonly K[]): void {
  for (const field of fields) {
    section[field] = defaults[field]
  }
}

/** 仅重置当前编辑对象的自身参数（外观与内容），其余对象、总开关与定位偏移保持不变。 */
export function resetOverlayEditorTarget<T extends OverlayEditorDraft | null | undefined>(
  draft: T,
  target: unknown
): T {
  const key = normalizeOverlayEditorTarget(target)
  if (key === OVERLAY_EDITOR_TARGETS.gestureHint) {
    const section = draft?.gestureHint
    if (!section) {
      return draft
    }
    const defaults = DEFAULT_UI_SETTINGS.gestureHint as unknown as GestureHintSettings
    resetFields(section, defaults, OVERLAY_EDITOR_RESET_FIELDS.gestureHint)
    return draft
  }

  const section = draft?.[key]
  if (!section) {
    return draft
  }
  const defaults = DEFAULT_UI_SETTINGS.levelOsd[key] as unknown as LevelOsdCardSettings
  resetFields(section, defaults, OVERLAY_EDITOR_RESET_FIELDS[key])
  return draft
}

/**
 * 切换 OSD 卡片宽度为自适应（true，使用当前造型预设宽度）或手动（false，使用 width）。
 * 顶部按钮点击与宽度滑杆拖动共用，确保宽度与高度各自独立自适应。
 */
export function setOverlayOsdAutoWidth(
  card: { autoWidth?: boolean } | null | undefined,
  autoWidth: unknown = true
): boolean {
  if (!card) {
    return false
  }
  card.autoWidth = Boolean(autoWidth)
  return true
}

/** 「自适应高度」：高度百分比恢复 100%（即造型预设高度）。 */
export function setOverlayOsdAutoHeight(card: { heightPercent?: number } | null | undefined): boolean {
  if (!card) {
    return false
  }
  card.heightPercent = DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent
  return true
}

/** OSD 有效高度（像素）：round(造型预设高度 × heightPercent / 100)，范围 50–200%。 */
export function resolveOverlayOsdEffectiveHeight(presetHeight: unknown, heightPercent?: unknown): number {
  const raw = Number(heightPercent)
  const percent =
    heightPercent === undefined || heightPercent === null || heightPercent === '' || !Number.isFinite(raw)
      ? DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent
      : Math.max(50, Math.min(200, raw))
  return Math.max(1, Math.round((Number(presetHeight) * percent) / 100))
}

export function getOverlayStyleLabel(target: unknown, style: unknown): string {
  const key = normalizeOverlayEditorTarget(target)
  if (key !== OVERLAY_EDITOR_TARGETS.gestureHint) {
    if (style === 'classic') return 'MD3 经典横向卡'
    if (style === 'expressive') return 'Expressive 圆润卡'
    if (style === 'fluent') return 'Fluent 轻量横排卡'
    if (style === 'segmented') return '极简分段'
    if (style === 'ring') return '环形进度'
    return '极简胶囊'
  }
  // 极简分段与环形进度仅用于 OSD，手势提示回退经典造型。
  const resolved = style === 'segmented' || style === 'ring' ? 'classic' : style
  if (resolved === 'classic') return 'MD3 经典轻量卡'
  if (resolved === 'expressive') return 'Expressive 圆角卡'
  if (resolved === 'fluent') return 'Fluent 轻量卡片'
  return '极简胶囊'
}

/**
 * 当前编辑对象 + 造型支持的参数组：
 * - 仅跟随界面风格自动取用界面色板，只显示色板说明；显式 Fluent 与其它造型显示自定义颜色输入；
 * - 行间距仅在音量/亮度 OSD 解析为 classic 造型时显示；
 * - 极简胶囊手势提示不显示手势路径，因此隐藏「显示手势路径」开关；
 * - 极简分段与环形进度仅用于音量/亮度 OSD，手势提示回退 classic 造型。
 */
export function resolveOverlayEditorSupport(
  target: unknown,
  appearanceTheme: unknown,
  uiStyle?: unknown
): OverlayEditorSupport {
  const key = normalizeOverlayEditorTarget(target)
  const isOsd = key !== OVERLAY_EDITOR_TARGETS.gestureHint
  const resolvedStyle = resolveOverlayCardStyle(appearanceTheme, uiStyle ?? DEFAULT_UI_STYLE)
  const style = !isOsd && (resolvedStyle === 'segmented' || resolvedStyle === 'ring') ? 'classic' : resolvedStyle
  const followsTheme = isFollowOverlayTheme(appearanceTheme)
  const usesPaletteColors = followsTheme
  const supportsCustomColors = !followsTheme
  const supportsGesturePath = !isOsd && style !== 'minimal'
  const supportsClassicRowGap = isOsd && style === 'classic'
  return {
    target: key,
    style,
    isOsd,
    followsTheme,
    usesPaletteColors,
    supportsCustomColors,
    supportsGesturePath,
    supportsClassicRowGap,
    groups: [
      { id: 'layout', visible: true, classicRowGap: supportsClassicRowGap },
      { id: 'colors', visible: true, customColors: supportsCustomColors },
      { id: 'content', visible: true }
    ]
  }
}
