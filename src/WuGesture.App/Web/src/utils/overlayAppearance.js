/**
 * 外部浮层（音量/亮度 OSD、手势提示）的外观主题与预设尺寸。
 *
 * 浮层默认跟随界面风格：界面风格 `default` → MD3 经典（classic），`expressive` → Expressive 胶囊，
 * `fluent` → Fluent 轻量；用户也可以在每个浮层的设置里手动覆盖为 classic / expressive / fluent /
 * minimal（极简胶囊）。这里只放纯函数，供设置页选型、预览样式与测试共用；宿主 C# 侧有同一套规则。
 */

import { OVERLAY_APPEARANCE_THEME_VALUES } from '@/constants/gestureEditorOptions'

export { OVERLAY_APPEARANCE_THEME_VALUES }

export const OVERLAY_APPEARANCE_THEMES = [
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
}

/** OSD 四种造型的预设尺寸（DIP）与圆角；极简胶囊圆角取高度一半。 */
export const LEVEL_OSD_PRESETS = {
  classic: { width: 260, height: 120, cornerRadius: 20 },
  expressive: { width: 240, height: 220, cornerRadius: 32 },
  fluent: { width: 300, height: 56, cornerRadius: 8 },
  minimal: { width: 300, height: 64, cornerRadius: 32 }
}

export const GESTURE_HINT_PRESETS = {
  classic: { height: 64, cornerRadius: 16 },
  expressive: { height: 88, cornerRadius: 32 },
  fluent: { height: 48, cornerRadius: 8 },
  minimal: { height: 56, cornerRadius: 28 }
}

export function normalizeOverlayAppearanceTheme(value) {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  return OVERLAY_APPEARANCE_THEME_VALUES.includes(normalized) ? normalized : 'follow'
}

export function isFollowOverlayTheme(value) {
  return normalizeOverlayAppearanceTheme(value) === 'follow'
}

export function mapUiStyleToOverlayStyle(uiStyle) {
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
export function resolveOverlayCardStyle(appearanceTheme, uiStyle) {
  const theme = normalizeOverlayAppearanceTheme(appearanceTheme)
  if (theme === 'follow') {
    return mapUiStyleToOverlayStyle(uiStyle)
  }

  return theme
}

export function getLevelOsdPreset(style) {
  return LEVEL_OSD_PRESETS[style] ?? LEVEL_OSD_PRESETS.classic
}

export function getGestureHintPreset(style) {
  return GESTURE_HINT_PRESETS[style] ?? GESTURE_HINT_PRESETS.classic
}

const LEVEL_OSD_PREVIEW_MAX_SCALE = 0.86
const LEVEL_OSD_PREVIEW_MAX_WIDTH = 250
const LEVEL_OSD_PREVIEW_MAX_HEIGHT = 190
const LEVEL_OSD_UNIT_MIN_RATIO = 0.55
const LEVEL_OSD_UNIT_MAX_RATIO = 1.6
const LEVEL_OSD_FONT_FAMILY = '"Segoe UI", "Microsoft YaHei", sans-serif'

function clampNumber(min, max, value) {
  return Math.max(min, Math.min(max, value))
}

function roundPx(value) {
  return Math.round(value * 100) / 100
}

/**
 * 按宿主 LevelOsdRenderer 的实机常量（DIP）换算设置页预览尺寸。
 *
 * 实机绘制在 96 DPI 下把预设卡片的宽高与预设尺寸的较小比值夹到 0.55–1.6 作为布局单位 u，
 * 所有内边距、字号、图标、进度条都乘以 u；预览卡片再整体乘以受舞台尺寸约束的 scale，
 * 因此预览与实机保持同一比例。所有数值都从同一个 unit 推导，不做额外下限或取整。
 */
export function computeLevelOsdPreviewMetrics(style, width, height, cornerRadius = 0) {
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
  const dip = value => roundPx(value * unit)
  const configuredRadius = Number(cornerRadius) > 0 ? Number(cornerRadius) : 0
  const radiusDip =
    configuredRadius > 0
      ? Math.min(configuredRadius, Math.min(cardWidth, cardHeight) / 2)
      : resolvedStyle === OVERLAY_CARD_STYLES.minimal
        ? cardHeight / 2
        : preset.cornerRadius

  const base = {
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
    trackRight: 0
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.expressive) {
    return {
      ...base,
      padding: dip(24),
      circleSize: dip(56),
      circleTop: dip(28),
      readingTop: dip(92),
      readingHeight: dip(72),
      readingInset: dip(16),
      numberSize: dip(48),
      trackHeight: dip(12),
      trackBottom: dip(24)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.fluent) {
    const padding = 16
    const icon = 24
    const readingWidth = 60
    return {
      ...base,
      padding: dip(padding),
      iconSize: dip(icon),
      iconGap: dip(12),
      labelGap: dip(6),
      labelSize: dip(12),
      readingWidth: dip(readingWidth),
      numberSize: dip(18),
      trackHeight: dip(3)
    }
  }

  if (resolvedStyle === OVERLAY_CARD_STYLES.minimal) {
    const padding = 20
    const icon = 24
    const readingWidth = 68
    return {
      ...base,
      padding: dip(padding),
      iconSize: dip(icon),
      readingWidth: dip(readingWidth),
      numberSize: dip(20),
      trackHeight: dip(6),
      trackLeft: dip(padding + icon + 12),
      trackRight: dip(padding + readingWidth + 10)
    }
  }

  return {
    ...base,
    padding: dip(20),
    iconSize: dip(28),
    rowTop: dip(16),
    rowHeight: dip(52),
    iconGap: dip(10),
    labelGap: dip(6),
    readingWidth: dip(96),
    numberSize: dip(30),
    labelSize: dip(13),
    trackHeight: dip(4),
    trackBottom: dip(24)
  }
}
