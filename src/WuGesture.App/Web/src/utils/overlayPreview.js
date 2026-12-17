/**
 * 浮层预览样式构建：设置页预览与全屏外观编辑器共用同一套换算，
 * 保证编辑器里的实时预览与设置页、宿主渲染器保持同一比例与配色规则。
 */

import { resolveAppearance } from '@/theme/applyScheme'
import { normalizeThemeMode } from '@/theme/scheme'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import {
  computeLevelOsdPreviewMetrics,
  getGestureHintPreset,
  getLevelOsdPreset,
  isFollowOverlayTheme,
  resolveOverlayCardStyle,
  resolveOverlayCornerRadiusFollowPreset
} from '@/utils/overlayAppearance'

const PREVIEW_MIN_SCALE = 0.3
const PREVIEW_MAX_SCALE = 1
// 手势提示预览高度按配置的 heightPercent 全区间（2–25）线性映射，避免上下段被预设高度吞掉。
const HINT_PREVIEW_HEIGHT_MIN = 32
const HINT_PREVIEW_HEIGHT_MAX = 180

function roundPx(value) {
  return Math.round(value * 100) / 100
}

export function resolveOverlayPreviewPalette(appearance, options = {}) {
  const scheme = resolveAppearance(appearance)
  const dark = Boolean(options.dark ?? isDarkOverlayPreview(appearance, options.prefersDark))
  return dark ? scheme.overlayPalette.dark : scheme.overlayPalette.light
}

export function isDarkOverlayPreview(appearance, prefersDark) {
  const mode = normalizeThemeMode(appearance?.theme)
  if (mode === 'dark') {
    return true
  }
  if (mode === 'light') {
    return false
  }
  if (prefersDark !== undefined) {
    return Boolean(prefersDark)
  }
  return (
    typeof window !== 'undefined' &&
    typeof window.matchMedia === 'function' &&
    window.matchMedia('(prefers-color-scheme: dark)').matches
  )
}

/**
 * @param {any} hint
 * @param {{ uiStyle?: any, palette?: any }} [options]
 */
export function buildGestureHintPreviewStyle(hint, { uiStyle, palette } = {}) {
  const style = resolveOverlayCardStyle(hint.appearanceTheme, uiStyle)
  const preset = getGestureHintPreset(style)
  const follow = isFollowOverlayTheme(hint.appearanceTheme)
  const fluent = style === 'fluent'
  // 仅 follow 跟随界面主题色板（follow 解析为 Fluent 时取色板派生 Fluent 表面/轨道色）；显式 fluent 使用自定义颜色。
  const usesPalette = follow
  const paletteSurface = fluent ? mixHexColors(palette.surface, palette.surfaceContainerHigh, 0.42) : palette.surface
  const background = usesPalette ? paletteSurface : hint.backgroundColor
  const text = usesPalette ? palette.onSurface : hint.textColor
  const muted = usesPalette ? palette.onSurfaceVariant : hexToRgba(hint.textColor, 0.72)
  const badgeBackground = usesPalette ? palette.secondaryContainer : hexToRgba(text, 0.12)
  const badgeColor = usesPalette ? palette.onSecondaryContainer : text
  const heightPercent = clampNumber(
    GESTURE_EDITOR_LIMITS.hintHeightPercent.min,
    GESTURE_EDITOR_LIMITS.hintHeightPercent.max,
    Number(hint.heightPercent) || DEFAULT_UI_SETTINGS.gestureHint.heightPercent
  )
  const previewHeight = roundPx(
    HINT_PREVIEW_HEIGHT_MIN +
      ((heightPercent - GESTURE_EDITOR_LIMITS.hintHeightPercent.min) /
        (GESTURE_EDITOR_LIMITS.hintHeightPercent.max - GESTURE_EDITOR_LIMITS.hintHeightPercent.min)) *
        (HINT_PREVIEW_HEIGHT_MAX - HINT_PREVIEW_HEIGHT_MIN)
  )
  const followPreset = resolveOverlayCornerRadiusFollowPreset(
    hint.cornerRadiusFollowPreset,
    hint.cornerRadius,
    DEFAULT_UI_SETTINGS.gestureHint.cornerRadius
  )
  const requestedRadius = followPreset
    ? style === 'minimal'
      ? previewHeight / 2
      : preset.cornerRadius
    : Math.max(0, Number(hint.cornerRadius) || 0)
  const radius = roundPx(Math.min(requestedRadius, previewHeight / 2))
  const rawPadding = Number(hint.horizontalPadding)
  const horizontalPadding = clampNumber(
    GESTURE_EDITOR_LIMITS.hintHorizontalPadding.min,
    GESTURE_EDITOR_LIMITS.hintHorizontalPadding.max,
    Number.isFinite(rawPadding) ? rawPadding : DEFAULT_UI_SETTINGS.gestureHint.horizontalPadding
  )

  return {
    opacity: hint.enabled ? 1 : 0.42,
    // 手势提示宽度始终按内容自适应，左右留白由 horizontalPadding 控制。
    width: 'fit-content',
    maxWidth: '100%',
    '--hint-background': hexToRgba(background, hint.backgroundOpacity / 100),
    '--hint-color': text,
    '--hint-muted': muted,
    '--hint-badge-bg': badgeBackground,
    '--hint-badge-fg': badgeColor,
    '--hint-font-size': `${hint.fontSize}px`,
    '--hint-padding-x': `${horizontalPadding}px`,
    '--hint-radius': `${radius}px`,
    '--hint-min-height': `${previewHeight}px`,
    '--hint-offset-x': `${clampNumber(-72, 72, hint.offsetX / 10)}px`,
    '--hint-offset-y': `${clampNumber(-48, 48, hint.offsetY / 10)}px`
  }
}

function resolveOsdPreviewHeightPercent(value) {
  if (value === undefined || value === null || value === '') {
    return DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent
  }
  const numeric = Number(value)
  if (!Number.isFinite(numeric)) {
    return DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent
  }
  return clampNumber(
    GESTURE_EDITOR_LIMITS.levelOsdHeightPercent.min,
    GESTURE_EDITOR_LIMITS.levelOsdHeightPercent.max,
    numeric
  )
}

/**
 * @param {any} card 单个音量或亮度 OSD 的卡片配置（levelOsd.volume / levelOsd.brightness）
 * @param {{ uiStyle?: any, palette?: any, kind?: 'volume' | 'brightness' }} [options]
 */
export function buildLevelOsdPreviewStyle(card, { uiStyle, palette, kind = 'volume' } = {}) {
  const style = resolveOverlayCardStyle(card.appearanceTheme, uiStyle)
  const preset = getLevelOsdPreset(style)
  const autoWidth = card.autoWidth !== false
  const width = Number(autoWidth ? preset.width : card.width) || preset.width
  const heightPercent = resolveOsdPreviewHeightPercent(card.heightPercent)
  const height = Math.max(1, Math.round((preset.height * heightPercent) / 100))
  const metrics = computeLevelOsdPreviewMetrics(
    style,
    width,
    height,
    card.cornerRadius,
    card.classicRowGap,
    card.textScale,
    card.iconScale,
    card.cornerRadiusFollowPreset
  )
  const follow = isFollowOverlayTheme(card.appearanceTheme)
  const fluent = style === 'fluent'
  // 仅 follow 跟随界面主题色板（follow 解析为 Fluent 时取色板派生 Fluent 表面/轨道色）；显式 fluent 使用自定义颜色。
  const usesPalette = follow
  const isBrightness = kind === 'brightness'
  const paletteAccent = isBrightness ? palette.tertiary : palette.primary
  const paletteContainer = isBrightness ? palette.tertiaryContainer : palette.primaryContainer
  const paletteOnContainer = isBrightness ? palette.onTertiaryContainer : palette.onPrimaryContainer
  const fluentSurface = mixHexColors(palette.surface, palette.surfaceContainerHigh, 0.42)
  const fluentTrack = mixHexColors(palette.surfaceContainerHigh, palette.onSurfaceVariant, 0.18)
  const background = usesPalette ? (fluent ? fluentSurface : palette.surface) : card.backgroundColor
  const text = usesPalette ? palette.onSurface : card.textColor
  const muted = usesPalette ? palette.onSurfaceVariant : hexToRgba(card.textColor, 0.72)
  const track = usesPalette ? (fluent ? fluentTrack : palette.surfaceContainerHigh) : card.trackColor
  const accent = usesPalette ? paletteAccent : card.accentColor
  const container = usesPalette
    ? fluent
      ? mixHexColors(fluentSurface, paletteAccent, 0.22)
      : paletteContainer
    : hexToRgba(card.accentColor, 0.24)
  const onContainer = usesPalette ? (fluent ? palette.onSurface : paletteOnContainer) : card.accentColor

  return {
    opacity: 1,
    '--osd-width': `${metrics.width}px`,
    '--osd-height': `${metrics.height}px`,
    '--osd-radius': `${metrics.radius}px`,
    '--osd-font-family': metrics.fontFamily,
    '--osd-background': hexToRgba(background, card.backgroundOpacity / 100),
    '--osd-text': text,
    '--osd-muted': muted,
    '--osd-track': track,
    '--osd-accent': accent,
    '--osd-container': container,
    '--osd-on-container': onContainer,
    '--osd-padding': `${metrics.padding}px`,
    '--osd-icon-size': `${metrics.iconSize}px`,
    '--osd-icon-gap': `${metrics.iconGap}px`,
    '--osd-label-gap': `${metrics.labelGap}px`,
    '--osd-label-size': `${metrics.labelSize}px`,
    '--osd-number-size': `${metrics.numberSize}px`,
    '--osd-row-top': `${metrics.rowTop}px`,
    '--osd-row-height': `${metrics.rowHeight}px`,
    '--osd-reading-width': `${metrics.readingWidth}px`,
    '--osd-reading-top': `${metrics.readingTop}px`,
    '--osd-reading-height': `${metrics.readingHeight}px`,
    '--osd-reading-inset': `${metrics.readingInset}px`,
    '--osd-circle-size': `${metrics.circleSize}px`,
    '--osd-circle-top': `${metrics.circleTop}px`,
    '--osd-track-height': `${metrics.trackHeight}px`,
    '--osd-track-bottom': `${metrics.trackBottom}px`,
    '--osd-track-left': `${metrics.trackLeft}px`,
    '--osd-track-right': `${metrics.trackRight}px`,
    '--osd-track-top': `${metrics.trackTop}px`,
    '--preview-offset-x': `${clampNumber(-84, 84, card.offsetX / 12)}px`,
    '--preview-offset-y': `${clampNumber(-50, 50, card.offsetY / 12)}px`
  }
}

/**
 * 浮层预览等比缩放：预览内容保持自然尺寸，按预览视口宽高整体缩小（只缩放预览，不缩小编辑器 UI）。
 */
export function computeOverlayPreviewScale({
  viewportWidth = 0,
  viewportHeight = 0,
  contentWidth = 0,
  contentHeight = 0
} = {}) {
  const vw = Number(viewportWidth) || 0
  const vh = Number(viewportHeight) || 0
  const cw = Number(contentWidth) || 0
  const ch = Number(contentHeight) || 0
  if (vw <= 0 || cw <= 0) {
    return PREVIEW_MAX_SCALE
  }
  const widthRatio = vw / cw
  const heightRatio = vh > 0 && ch > 0 ? vh / ch : PREVIEW_MAX_SCALE
  const scale = Math.min(PREVIEW_MAX_SCALE, widthRatio, heightRatio)
  return Math.round(Math.max(PREVIEW_MIN_SCALE, scale) * 1000) / 1000
}

export function clampNumber(min, max, value) {
  return Math.max(min, Math.min(max, Number(value) || 0))
}

export function hexToRgba(hex, alpha = 1) {
  const normalized = String(hex ?? '')
    .trim()
    .replace('#', '')
  const expanded =
    normalized.length === 3
      ? normalized
          .split('')
          .map(char => `${char}${char}`)
          .join('')
      : normalized

  if (!/^[0-9a-fA-F]{6}$/.test(expanded)) {
    return `rgba(0, 0, 0, ${alpha})`
  }

  const red = Number.parseInt(expanded.slice(0, 2), 16)
  const green = Number.parseInt(expanded.slice(2, 4), 16)
  const blue = Number.parseInt(expanded.slice(4, 6), 16)
  return `rgba(${red}, ${green}, ${blue}, ${Math.max(0, Math.min(1, alpha))})`
}

/** 按比例把两个十六进制颜色混向目标色（与宿主 OverlayColor.Mix 一致），非法输入回退原色。 */
export function mixHexColors(from, to, amount) {
  const start = parseHexColor(from)
  const end = parseHexColor(to)
  if (!start || !end) {
    return from
  }

  const ratio = Math.max(0, Math.min(1, Number(amount) || 0))
  const mixed = start.map((channel, index) => Math.round(channel + (end[index] - channel) * ratio))
  return `#${mixed.map(channel => channel.toString(16).padStart(2, '0')).join('')}`
}

function parseHexColor(value) {
  const normalized = String(value ?? '')
    .trim()
    .replace('#', '')
  const expanded =
    normalized.length === 3
      ? normalized
          .split('')
          .map(char => `${char}${char}`)
          .join('')
      : normalized

  if (!/^[0-9a-fA-F]{6}$/.test(expanded)) {
    return null
  }

  return [
    Number.parseInt(expanded.slice(0, 2), 16),
    Number.parseInt(expanded.slice(2, 4), 16),
    Number.parseInt(expanded.slice(4, 6), 16)
  ]
}
