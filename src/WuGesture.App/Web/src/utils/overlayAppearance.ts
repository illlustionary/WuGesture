/**
 * 外部浮层（音量/亮度 OSD、手势提示）的外观主题与预设尺寸。
 *
 * 浮层默认跟随界面风格：界面风格 `default` → MD3 经典（classic），`expressive` → Expressive 胶囊，
 * `fluent` → Fluent 轻量；用户也可以在每个浮层的设置里手动覆盖为 classic / expressive / fluent /
 * minimal（极简胶囊）。这里只放纯函数，供设置页选型、预览样式与测试共用；宿主 C# 侧有同一套规则。
 */

import { OVERLAY_APPEARANCE_THEME_VALUES } from '@/constants/gestureEditorOptions'
import { clampNumber } from '@/utils/clamp'

export { OVERLAY_APPEARANCE_THEME_VALUES }

export type OverlayAppearanceTheme = 'follow' | 'classic' | 'expressive' | 'fluent' | 'minimal'

export type OverlayCardStyle = 'classic' | 'expressive' | 'fluent' | 'minimal'

export interface OverlayThemeOption {
  value: OverlayAppearanceTheme
  label: string
}

export interface LevelOsdPreset {
  width: number
  height: number
  cornerRadius: number
}

export interface GestureHintPreset {
  height: number
  cornerRadius: number
}

export interface LevelOsdPreviewMetrics {
  scale: number
  unit: number
  width: number
  height: number
  radius: number
  fontFamily: string
  padding: number
  iconSize: number
  circleSize: number
  circleTop: number
  readingTop: number
  readingHeight: number
  readingInset: number
  numberSize: number
  labelSize: number
  trackHeight: number
  trackBottom: number
  rowTop: number
  rowHeight: number
  iconGap: number
  labelGap: number
  readingWidth: number
  trackLeft: number
  trackTop: number
  trackRight: number
}

export const OVERLAY_APPEARANCE_THEMES: readonly OverlayThemeOption[] = [
  { value: 'follow', label: '跟随界面风格' },
  { value: 'classic', label: 'MD3 经典' },
  { value: 'expressive', label: 'Expressive 胶囊' },
  { value: 'fluent', label: 'Fluent 轻量' },
  { value: 'minimal', label: '极简胶囊' }
]

export const OVERLAY_CARD_STYLES = {
  classic: 'classic',
  expressive: 'expressive',
  fluent: 'fluent',
  minimal: 'minimal'
} as const satisfies Record<OverlayCardStyle, OverlayCardStyle>

/** OSD 四种造型的预设尺寸（DIP）与圆角；极简胶囊圆角取高度一半。 */
export const LEVEL_OSD_PRESETS: Record<OverlayCardStyle, LevelOsdPreset> = {
  classic: { width: 260, height: 120, cornerRadius: 20 },
  expressive: { width: 240, height: 220, cornerRadius: 32 },
  fluent: { width: 300, height: 56, cornerRadius: 8 },
  minimal: { width: 300, height: 64, cornerRadius: 32 }
}

/**
 * MD3 经典（classic）造型顶部内容行（图标/标签/读数）与底部进度条行之间的纵向行间距（DIP）：
 * 默认 24 保持原布局（顶行 16–68、进度条 92–96、底部留白 24）；0–48 内按卡片高度收敛，
 * 进度条下方至少保留 8u 底边距避免溢出。与宿主 OverlayMetrics.ClassicRowGap* 保持一致。
 */
export const LEVEL_OSD_CLASSIC_ROW_GAP = {
  min: 0,
  max: 48,
  default: 24,
  rowTop: 16,
  rowHeight: 52,
  trackHeight: 4,
  bottomMinMargin: 8
}

/** OSD 文字/图标缩放百分比（相对各造型预设尺寸），四种造型共用。 */
export const LEVEL_OSD_SCALE = { min: 25, max: 400, default: 100, renderMax: 150 }

export const GESTURE_HINT_PRESETS: Record<OverlayCardStyle, GestureHintPreset> = {
  classic: { height: 64, cornerRadius: 16 },
  expressive: { height: 88, cornerRadius: 32 },
  fluent: { height: 48, cornerRadius: 8 },
  minimal: { height: 56, cornerRadius: 28 }
}

export function normalizeOverlayAppearanceTheme(value: unknown): OverlayAppearanceTheme {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  return (OVERLAY_APPEARANCE_THEME_VALUES as readonly string[]).includes(normalized)
    ? (normalized as OverlayAppearanceTheme)
    : 'follow'
}

export function isFollowOverlayTheme(value: unknown): boolean {
  return normalizeOverlayAppearanceTheme(value) === 'follow'
}

export function mapUiStyleToOverlayStyle(uiStyle: unknown): OverlayCardStyle {
  const normalized = String(uiStyle ?? '')
    .trim()
    .toLowerCase()
  if (normalized === 'expressive') {
    return OVERLAY_CARD_STYLES.expressive
  }

  if (normalized === 'fluent') {
    return OVERLAY_CARD_STYLES.fluent
  }

  return OVERLAY_CARD_STYLES.classic
}

/** 把外观主题解析成实际渲染造型：`follow` 使用界面风格映射，其余值直接生效。 */
export function resolveOverlayCardStyle(appearanceTheme: unknown, uiStyle: unknown): OverlayCardStyle {
  const theme = normalizeOverlayAppearanceTheme(appearanceTheme)
  if (theme === 'follow') {
    return mapUiStyleToOverlayStyle(uiStyle)
  }

  return theme
}

export function getLevelOsdPreset(style: unknown): LevelOsdPreset {
  return LEVEL_OSD_PRESETS[style as OverlayCardStyle] ?? LEVEL_OSD_PRESETS.classic
}

export function getGestureHintPreset(style: unknown): GestureHintPreset {
  return GESTURE_HINT_PRESETS[style as OverlayCardStyle] ?? GESTURE_HINT_PRESETS.classic
}

/**
 * 解析浮层圆角是否跟随造型预设，并兼容旧配置未提供布尔字段时的哨兵推断：
 * 旧版以 `cornerRadius <= 0`（或恰为默认值）表示“跟随预设”，其余正值视为自定义。
 */
export function resolveOverlayCornerRadiusFollowPreset(
  followPreset: unknown,
  cornerRadius: unknown,
  defaultCornerRadius: number
): boolean {
  if (followPreset !== undefined && followPreset !== null) {
    return Boolean(followPreset)
  }
  const radius = Number(cornerRadius)
  return !Number.isFinite(radius) || radius <= 0 || Math.abs(radius - defaultCornerRadius) < 0.001
}

const LEVEL_OSD_PREVIEW_MAX_SCALE = 0.86
const LEVEL_OSD_PREVIEW_MAX_WIDTH = 250
const LEVEL_OSD_PREVIEW_MAX_HEIGHT = 190
const LEVEL_OSD_UNIT_MIN_RATIO = 0.55
const LEVEL_OSD_UNIT_MAX_RATIO = 1.6
const LEVEL_OSD_FONT_FAMILY = '"Segoe UI", "Microsoft YaHei", sans-serif'

function roundPx(value: number): number {
  return Math.round(value * 100) / 100
}

/**
 * 按宿主 LevelOsdRenderer 的实机常量（DIP）换算设置页预览尺寸。
 *
 * 实机绘制在 96 DPI 下把预设卡片的宽高与预设尺寸的较小比值夹到 0.55–1.6 作为布局单位 u，
 * 所有内边距、字号、图标、进度条都乘以 u；预览卡片再整体乘以受舞台尺寸约束的 scale，
 * 因此预览与实机保持同一比例。所有数值都从同一个 unit 推导，不做额外下限或取整。
 *
 * `cornerRadiusFollowPreset`：true 跟随造型预设，false 使用 cornerRadius（允许 0 直角）；
 * 缺省时按旧版哨兵（cornerRadius > 0 为自定义）推断，保持与宿主渲染一致。
 */
export function computeLevelOsdPreviewMetrics(
  style: unknown,
  width: unknown,
  height: unknown,
  cornerRadius: unknown = 0,
  classicRowGap: unknown = LEVEL_OSD_CLASSIC_ROW_GAP.default,
  textScale: unknown = LEVEL_OSD_SCALE.default,
  iconScale: unknown = LEVEL_OSD_SCALE.default,
  cornerRadiusFollowPreset?: unknown
): LevelOsdPreviewMetrics {
  const resolvedStyle =
    style === OVERLAY_CARD_STYLES.expressive ||
    style === OVERLAY_CARD_STYLES.fluent ||
    style === OVERLAY_CARD_STYLES.minimal
      ? style
      : OVERLAY_CARD_STYLES.classic
  const preset = getLevelOsdPreset(resolvedStyle)
  const cardWidth = Number(width) > 0 ? Number(width) : preset.width
  const cardHeight = Number(height) > 0 ? Number(height) : preset.height
  const scale = Math.min(
    LEVEL_OSD_PREVIEW_MAX_SCALE,
    LEVEL_OSD_PREVIEW_MAX_WIDTH / cardWidth,
    LEVEL_OSD_PREVIEW_MAX_HEIGHT / cardHeight
  )
  const unitRatio = clampNumber(
    LEVEL_OSD_UNIT_MIN_RATIO,
    LEVEL_OSD_UNIT_MAX_RATIO,
    Math.min(cardWidth / preset.width, cardHeight / preset.height)
  )
  const unit = scale * unitRatio
  const dip = (value: number): number => roundPx(value * unit)
  // 配置与滑块保留 25–400%，预览渲染实际生效缩放收敛到 25–150%，避免极端缩放溢出/重叠。
  const textFactor = clampNumber(LEVEL_OSD_SCALE.min, LEVEL_OSD_SCALE.renderMax, Number(textScale) || 0) / 100
  const iconFactor = clampNumber(LEVEL_OSD_SCALE.min, LEVEL_OSD_SCALE.renderMax, Number(iconScale) || 0) / 100
  const followPreset =
    cornerRadiusFollowPreset === undefined || cornerRadiusFollowPreset === null
      ? !(Number(cornerRadius) > 0)
      : Boolean(cornerRadiusFollowPreset)
  const configuredRadius = followPreset ? 0 : Math.max(0, Number(cornerRadius) || 0)
  const radiusDip = followPreset
    ? resolvedStyle === OVERLAY_CARD_STYLES.minimal
      ? cardHeight / 2
      : preset.cornerRadius
    : Math.min(configuredRadius, Math.min(cardWidth, cardHeight) / 2)

  const base: LevelOsdPreviewMetrics = {
    scale,
    unit: roundPx(unit),
    width: roundPx(cardWidth * scale),
    height: roundPx(cardHeight * scale),
    radius: roundPx(radiusDip * scale),
    fontFamily: LEVEL_OSD_FONT_FAMILY,
    padding: 0,
    iconSize: 0,
    circleSize: 0,
    circleTop: 0,
    readingTop: 0,
    readingHeight: 0,
    readingInset: 0,
    numberSize: 0,
    labelSize: 0,
    trackHeight: 0,
    trackBottom: 0,
    rowTop: 0,
    rowHeight: 0,
    iconGap: 0,
    labelGap: 0,
    readingWidth: 0,
    trackLeft: 0,
    trackTop: 0,
    trackRight: 0
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.expressive) {
    const circleTop = dip(28)
    const readingHeight = dip(72)
    const trackHeight = dip(12)
    const trackTop = roundPx(cardHeight * scale - dip(24) - trackHeight)
    const maxReadingTop = roundPx(trackTop - readingHeight - unit)
    // 圆形图标放大后按可用纵向空间收敛（底部与读数保留 4u、读数与进度条保留 1u），小卡片不重叠、不溢出。
    const desiredCircleSize = dip(56 * iconFactor)
    const maxCircleSize = Math.max(0, maxReadingTop - dip(4) - circleTop)
    const maxCircleByWidth = Math.max(1, cardWidth * scale - dip(32))
    const circleSize = Math.max(1, Math.min(desiredCircleSize, Math.min(maxCircleSize, maxCircleByWidth)))
    // 图标放大后下移读数以免与圆形图标重叠，并限制在进度条上方。
    const readingTop = Math.min(Math.max(dip(92), circleTop + circleSize + dip(4)), maxReadingTop)
    return {
      ...base,
      padding: dip(24),
      circleSize,
      circleTop,
      readingTop,
      trackTop,
      readingHeight,
      readingInset: dip(16),
      numberSize: dip(48 * textFactor),
      trackHeight,
      trackBottom: dip(24)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.fluent) {
    const padding = 16
    const icon = 24 * iconFactor
    const readingWidth = 60 * Math.max(1, textFactor)
    return {
      ...base,
      padding: dip(padding),
      iconSize: dip(icon),
      iconGap: dip(12),
      labelGap: dip(6),
      labelSize: dip(12 * textFactor),
      readingWidth: dip(readingWidth),
      numberSize: dip(18 * textFactor),
      trackHeight: dip(3)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.minimal) {
    const padding = 20
    const icon = 24 * iconFactor
    const readingWidth = 68 * Math.max(1, textFactor)
    return {
      ...base,
      padding: dip(padding),
      iconSize: dip(icon),
      readingWidth: dip(readingWidth),
      numberSize: dip(20 * textFactor),
      trackHeight: dip(6),
      trackLeft: dip(padding + icon + 12),
      trackRight: dip(padding + readingWidth + 10)
    }
  }

  const requestedGap = clampNumber(
    LEVEL_OSD_CLASSIC_ROW_GAP.min,
    LEVEL_OSD_CLASSIC_ROW_GAP.max,
    Number(classicRowGap) || 0
  )
  const heightUnits = (cardHeight * scale) / unit
  const reservedUnits =
    LEVEL_OSD_CLASSIC_ROW_GAP.rowTop +
    LEVEL_OSD_CLASSIC_ROW_GAP.rowHeight +
    LEVEL_OSD_CLASSIC_ROW_GAP.trackHeight +
    LEVEL_OSD_CLASSIC_ROW_GAP.bottomMinMargin
  const effectiveGap = Math.min(requestedGap, Math.max(0, heightUnits - reservedUnits))
  const trackHeight = dip(LEVEL_OSD_CLASSIC_ROW_GAP.trackHeight)
  const trackTop = dip(LEVEL_OSD_CLASSIC_ROW_GAP.rowTop + LEVEL_OSD_CLASSIC_ROW_GAP.rowHeight + effectiveGap)

  return {
    ...base,
    padding: dip(20),
    iconSize: dip(28 * iconFactor),
    rowTop: dip(LEVEL_OSD_CLASSIC_ROW_GAP.rowTop),
    rowHeight: dip(LEVEL_OSD_CLASSIC_ROW_GAP.rowHeight),
    iconGap: dip(10),
    labelGap: dip(6),
    readingWidth: dip(96 * Math.max(1, textFactor)),
    numberSize: dip(30 * textFactor),
    labelSize: dip(13 * textFactor),
    trackHeight,
    trackTop,
    trackBottom: roundPx(cardHeight * scale - trackTop - trackHeight)
  }
}
