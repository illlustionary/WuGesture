/**
 * 外部浮层（音量/亮度 OSD、手势提示）的外观主题与预设尺寸。
 *
 * 浮层默认跟随界面风格：界面风格 `default` → MD3 经典（classic），`expressive` → Expressive 胶囊，
 * `fluent` → Fluent 轻量；用户也可以为音量/亮度 OSD 手动覆盖为 classic / expressive / fluent /
 * minimal（极简胶囊）/ segmented（极简分段）/ ring（环形进度），手势提示仅支持前四种造型。
 * 这里只放纯函数，供设置页选型、预览样式与测试共用；宿主 C# 侧有同一套规则。
 */

import { OVERLAY_APPEARANCE_THEME_VALUES } from '@/constants/gestureEditorOptions'
import { clampNumber } from '@/utils/clamp'

export { OVERLAY_APPEARANCE_THEME_VALUES }

export type OverlayAppearanceTheme = 'follow' | 'classic' | 'expressive' | 'fluent' | 'minimal' | 'segmented' | 'ring'

export type OverlayCardStyle = 'classic' | 'expressive' | 'fluent' | 'minimal' | 'segmented' | 'ring'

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
  shadowOffsetX: number
  shadowOffsetY: number
  shadowBlur: number
  shadowSpread: number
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
  railHeight: number
  handleWidth: number
  segmentGap: number
  ringRadius: number
  ringStroke: number
  badgeSize: number
  badgeInset: number
}

export const OVERLAY_APPEARANCE_THEMES: readonly OverlayThemeOption[] = [
  { value: 'follow', label: '跟随界面风格' },
  { value: 'classic', label: 'MD3 经典' },
  { value: 'expressive', label: 'Expressive 胶囊' },
  { value: 'fluent', label: 'Fluent 轻量' },
  { value: 'minimal', label: '极简胶囊' },
  { value: 'segmented', label: '极简分段' },
  { value: 'ring', label: '环形进度' }
]

export const OVERLAY_CARD_STYLES = {
  classic: 'classic',
  expressive: 'expressive',
  fluent: 'fluent',
  minimal: 'minimal',
  segmented: 'segmented',
  ring: 'ring'
} as const satisfies Record<OverlayCardStyle, OverlayCardStyle>

/** OSD 各造型的预设尺寸（DIP）与圆角；极简胶囊圆角取高度一半。 */
export const LEVEL_OSD_PRESETS: Record<OverlayCardStyle, LevelOsdPreset> = {
  classic: { width: 260, height: 120, cornerRadius: 20 },
  expressive: { width: 292, height: 156, cornerRadius: 28 },
  fluent: { width: 320, height: 64, cornerRadius: 14 },
  minimal: { width: 312, height: 54, cornerRadius: 27 },
  segmented: { width: 184, height: 144, cornerRadius: 28 },
  ring: { width: 168, height: 168, cornerRadius: 40 }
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

/** OSD 文字/图标缩放百分比（相对各造型预设尺寸），各造型共用。 */
export const LEVEL_OSD_SCALE = { min: 25, max: 400, default: 100, renderMax: 150 }

/** OSD 卡片外阴影扩散范围（DIP）：0–32，默认 0；与模糊均为 0 时关闭阴影。 */
export const LEVEL_OSD_SHADOW_SPREAD = { min: 0, max: 32, default: 0 }

/** OSD 卡片外阴影模糊半径（DIP）：0–64，默认 29；0 为清晰硬边投影。 */
export const LEVEL_OSD_SHADOW_BLUR = { min: 0, max: 64, default: 29 }

/** OSD 卡片外阴影不透明度（百分比）：0–100，默认 20；0 关闭阴影。 */
export const LEVEL_OSD_SHADOW_OPACITY = { min: 0, max: 100, default: 20 }

/** OSD 卡片外阴影水平偏移（DIP）：-32–32，默认 0。 */
export const LEVEL_OSD_SHADOW_OFFSET_X = { min: -32, max: 32, default: 0 }

/** OSD 卡片外阴影垂直偏移（DIP）：-32–32，默认 7。 */
export const LEVEL_OSD_SHADOW_OFFSET_Y = { min: -32, max: 32, default: 7 }

/**
 * 解析音量/亮度卡片当前生效的配置：
 * 共享开启（`shareConfig !== false`）时亮度使用音量卡片配置，但保留亮度自身的强调色；
 * 关闭共享时亮度恢复使用自己的完整配置。
 */
export function resolveEffectiveLevelOsdCard<T extends object>(
  volume: T,
  brightness: T,
  kind: 'volume' | 'brightness',
  shareConfig?: unknown
): T {
  if (kind === 'volume') {
    return volume
  }
  if (shareConfig === false) {
    return brightness
  }
  const accentColor = (brightness as { accentColor?: unknown }).accentColor
  return Object.assign({}, volume, { accentColor }) as T
}

export const GESTURE_HINT_PRESETS: Record<OverlayCardStyle, GestureHintPreset> = {
  classic: { height: 64, cornerRadius: 16 },
  expressive: { height: 88, cornerRadius: 32 },
  fluent: { height: 48, cornerRadius: 8 },
  minimal: { height: 56, cornerRadius: 28 },
  // 极简分段与环形进度仅用于音量/亮度 OSD；手势提示回退经典单行预设。
  segmented: { height: 64, cornerRadius: 16 },
  ring: { height: 64, cornerRadius: 16 }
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
  cornerRadiusFollowPreset?: unknown,
  shadowOffsetX?: unknown,
  shadowOffsetY?: unknown,
  shadowBlur?: unknown,
  shadowSpread?: unknown
): LevelOsdPreviewMetrics {
  const resolvedStyle =
    style === OVERLAY_CARD_STYLES.expressive ||
    style === OVERLAY_CARD_STYLES.fluent ||
    style === OVERLAY_CARD_STYLES.minimal ||
    style === OVERLAY_CARD_STYLES.segmented ||
    style === OVERLAY_CARD_STYLES.ring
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
  const resolveShadowDip = (value: unknown, range: { min: number; max: number; default: number }): number => {
    const raw = Number(value)
    if (value === undefined || value === null || value === '' || !Number.isFinite(raw)) {
      return range.default
    }
    return clampNumber(range.min, range.max, raw)
  }
  const shadowOffsetXDip = resolveShadowDip(shadowOffsetX, LEVEL_OSD_SHADOW_OFFSET_X)
  const shadowOffsetYDip = resolveShadowDip(shadowOffsetY, LEVEL_OSD_SHADOW_OFFSET_Y)
  const shadowBlurDip = resolveShadowDip(shadowBlur, LEVEL_OSD_SHADOW_BLUR)
  const shadowSpreadDip = resolveShadowDip(shadowSpread, LEVEL_OSD_SHADOW_SPREAD)

  const base: LevelOsdPreviewMetrics = {
    scale,
    unit: roundPx(unit),
    width: roundPx(cardWidth * scale),
    height: roundPx(cardHeight * scale),
    radius: roundPx(radiusDip * scale),
    shadowOffsetX: roundPx(shadowOffsetXDip * unit),
    shadowOffsetY: roundPx(shadowOffsetYDip * unit),
    shadowBlur: roundPx(shadowBlurDip * unit),
    shadowSpread: roundPx(shadowSpreadDip * unit),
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
    trackRight: 0,
    railHeight: 0,
    handleWidth: 0,
    segmentGap: 0,
    ringRadius: 0,
    ringStroke: 0,
    badgeSize: 0,
    badgeInset: 0
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.expressive) {
    const padding = 24
    return {
      ...base,
      padding: dip(padding),
      rowTop: dip(20),
      rowHeight: dip(44),
      iconSize: dip(28 * iconFactor),
      iconGap: dip(12),
      numberSize: dip(40 * textFactor),
      labelSize: dip(18 * textFactor),
      trackHeight: dip(44),
      trackBottom: dip(22),
      trackLeft: dip(padding),
      trackRight: dip(padding),
      railHeight: dip(16),
      handleWidth: dip(4)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.fluent) {
    const padding = 18
    const icon = 24 * iconFactor
    const readingWidth = 52 * Math.max(1, textFactor)
    return {
      ...base,
      padding: dip(padding),
      iconSize: dip(icon),
      iconGap: dip(14),
      readingWidth: dip(readingWidth),
      numberSize: dip(19 * textFactor),
      trackHeight: dip(6)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.minimal) {
    const paddingLeft = 10
    const paddingRight = 16
    const badgeSize = 34
    const icon = 18 * iconFactor
    const readingWidth = 48 * Math.max(1, textFactor)
    const trackGap = 12
    return {
      ...base,
      padding: dip(paddingRight),
      badgeInset: dip(paddingLeft),
      badgeSize: dip(badgeSize),
      iconSize: dip(icon),
      iconGap: dip(trackGap),
      readingWidth: dip(readingWidth),
      numberSize: dip(16 * textFactor),
      trackHeight: dip(6),
      trackLeft: dip(paddingLeft + badgeSize + trackGap),
      trackRight: dip(paddingRight + readingWidth + trackGap)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.segmented) {
    return {
      ...base,
      padding: dip(14),
      iconSize: dip(44 * iconFactor),
      iconGap: dip(16),
      segmentGap: dip(4),
      trackHeight: dip(7)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.ring) {
    return {
      ...base,
      iconSize: dip(46 * iconFactor),
      iconGap: dip(6),
      numberSize: dip(13 * textFactor),
      ringRadius: dip(64),
      ringStroke: dip(9)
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
