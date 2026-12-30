/**
 * 浮层预览样式构建：设置页预览与全屏外观编辑器共用同一套换算，
 * 保证编辑器里的实时预览与设置页、宿主渲染器保持同一比例与配色规则。
 */

import { resolveAppearance } from '@/theme/applyScheme'
import { normalizeThemeMode, type AppearanceInput } from '@/theme/scheme'
import type { OverlayPaletteColors } from '@/theme/overlayPalette'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampNumber } from '@/utils/clamp'
export { clampNumber } from '@/utils/clamp'
import {
  LEVEL_OSD_SHADOW_OPACITY,
  computeLevelOsdPreviewMetrics,
  getGestureHintPreset,
  getLevelOsdPreset,
  isFollowOverlayTheme,
  resolveOverlayCardStyle,
  resolveOverlayCornerRadiusFollowPreset
} from '@/utils/overlayAppearance'
import type { normalizeGestureHintSettings } from './normalizers/gestureHint'
import type { normalizeLevelOsdCardSettings } from './normalizers/levelOsd'

export type GestureHintPreviewSettings = Omit<ReturnType<typeof normalizeGestureHintSettings>, 'appearanceTheme'> & {
  appearanceTheme?: string
}
export type LevelOsdPreviewCardSettings = Omit<ReturnType<typeof normalizeLevelOsdCardSettings>, 'appearanceTheme'> & {
  appearanceTheme?: string
}
export type PreviewStyle = {
  opacity?: number
  width?: string
  maxWidth?: string
} & {
  [key: `--${string}`]: string
}

export interface OverlayPreviewPaletteOptions {
  dark?: boolean
  prefersDark?: boolean
}

export interface GestureHintPreviewStyleOptions {
  uiStyle?: string
  palette?: OverlayPaletteColors
}

export interface LevelOsdPreviewStyleOptions {
  uiStyle?: string
  palette?: OverlayPaletteColors
  kind?: 'volume' | 'brightness'
}

export interface OverlayPreviewScaleInput {
  viewportWidth?: number
  viewportHeight?: number
  contentWidth?: number
  contentHeight?: number
}

const PREVIEW_MIN_SCALE = 0.3
const PREVIEW_MAX_SCALE = 1
// 手势提示预览高度按配置的 heightPercent 全区间（2–25）线性映射，避免上下段被预设高度吞掉。
const HINT_PREVIEW_HEIGHT_MIN = 32
const HINT_PREVIEW_HEIGHT_MAX = 180

function roundPx(value: number): number {
  return Math.round(value * 100) / 100
}

export function resolveOverlayPreviewPalette(
  appearance: AppearanceInput,
  options: OverlayPreviewPaletteOptions = {}
): OverlayPaletteColors {
  const scheme = resolveAppearance(appearance)
  const dark = Boolean(options.dark ?? isDarkOverlayPreview(appearance, options.prefersDark))
  return dark ? scheme.overlayPalette.dark : scheme.overlayPalette.light
}

export function isDarkOverlayPreview(appearance: AppearanceInput, prefersDark?: boolean): boolean {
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

export function buildGestureHintPreviewStyle(
  hint: GestureHintPreviewSettings,
  { uiStyle, palette }: GestureHintPreviewStyleOptions = {}
): PreviewStyle {
  const resolvedStyle = resolveOverlayCardStyle(hint.appearanceTheme, uiStyle)
  // 极简分段与环形进度仅用于音量/亮度 OSD；手势提示若配置了这两个主题则回退经典造型。
  const style = resolvedStyle === 'segmented' || resolvedStyle === 'ring' ? 'classic' : resolvedStyle
  const preset = getGestureHintPreset(style)
  const follow = isFollowOverlayTheme(hint.appearanceTheme)
  const fluent = style === 'fluent'
  const colors = palette as OverlayPaletteColors
  // 仅 follow 跟随界面主题色板（follow 解析为 Fluent 时取色板派生 Fluent 表面/轨道色）；显式 fluent 使用自定义颜色。
  const usesPalette = follow
  const paletteSurface = fluent ? mixHexColors(colors.surface, colors.surfaceContainerHigh, 0.42) : colors.surface
  const background = usesPalette ? paletteSurface : hint.backgroundColor
  const text = usesPalette ? colors.onSurface : hint.textColor
  const muted = usesPalette ? colors.onSurfaceVariant : hexToRgba(hint.textColor, 0.72)
  const badgeBackground = usesPalette ? colors.secondaryContainer : hexToRgba(text, 0.12)
  const badgeColor = usesPalette ? colors.onSecondaryContainer : text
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

function resolveOsdPreviewHeightPercent(value: unknown): number {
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
 * 按 CSS box-shadow 语义生成预览阴影：颜色 + 不透明度、X/Y 偏移、模糊、扩散；
 * 不透明度为 0 或（模糊与扩散均为 0）时关闭阴影，与宿主 DrawShadow / ResolveShadow 一致。
 */
export function buildOsdShadowCss(
  offsetX: number,
  offsetY: number,
  blur: number,
  spread: number,
  color: unknown,
  opacity: number
): string {
  const rawOpacity = Number(opacity)
  const normalizedOpacity = clampNumber(
    LEVEL_OSD_SHADOW_OPACITY.min,
    LEVEL_OSD_SHADOW_OPACITY.max,
    Number.isFinite(rawOpacity) ? rawOpacity : LEVEL_OSD_SHADOW_OPACITY.default
  )
  const normalizedBlur = Math.max(0, Number.isFinite(Number(blur)) ? Number(blur) : 0)
  const normalizedSpread = Math.max(0, Number.isFinite(Number(spread)) ? Number(spread) : 0)
  if (normalizedOpacity <= 0 || (normalizedBlur <= 0 && normalizedSpread <= 0)) {
    return 'none'
  }

  const x = roundPx(Number.isFinite(Number(offsetX)) ? Number(offsetX) : 0)
  const y = roundPx(Number.isFinite(Number(offsetY)) ? Number(offsetY) : 0)
  const blurPx = roundPx(normalizedBlur)
  const spreadPx = roundPx(normalizedSpread)
  const alpha = Math.round((normalizedOpacity / 100) * 10000) / 10000
  const shadowColor = hexToRgba(color ?? DEFAULT_UI_SETTINGS.levelOsd.volume.shadowColor, alpha)
  return `${shadowColor} ${x}px ${y}px ${blurPx}px ${spreadPx}px`
}

export function buildLevelOsdPreviewStyle(
  card: LevelOsdPreviewCardSettings,
  { uiStyle, palette, kind = 'volume' }: LevelOsdPreviewStyleOptions = {}
): PreviewStyle {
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
    card.cornerRadiusFollowPreset,
    card.shadowOffsetX,
    card.shadowOffsetY,
    card.shadowBlur,
    card.shadowSpread
  )
  const follow = isFollowOverlayTheme(card.appearanceTheme)
  const fluent = style === 'fluent'
  const colors = palette as OverlayPaletteColors
  // 仅 follow 跟随界面主题色板（follow 解析为 Fluent 时取色板派生 Fluent 表面/轨道色）；显式 fluent 使用自定义颜色。
  const usesPalette = follow
  const isBrightness = kind === 'brightness'
  const paletteAccent = isBrightness ? colors.tertiary : colors.primary
  const paletteContainer = isBrightness ? colors.tertiaryContainer : colors.primaryContainer
  const paletteOnContainer = isBrightness ? colors.onTertiaryContainer : colors.onPrimaryContainer
  const fluentSurface = mixHexColors(colors.surface, colors.surfaceContainerHigh, 0.42)
  const fluentTrack = mixHexColors(colors.surfaceContainerHigh, colors.onSurfaceVariant, 0.18)
  const background = usesPalette ? (fluent ? fluentSurface : colors.surface) : card.backgroundColor
  const text = usesPalette ? colors.onSurface : card.textColor
  const muted = usesPalette ? colors.onSurfaceVariant : hexToRgba(card.textColor, 0.72)
  const track = usesPalette ? (fluent ? fluentTrack : colors.surfaceContainerHigh) : card.trackColor
  const accent = usesPalette ? paletteAccent : card.accentColor
  const container = usesPalette
    ? fluent
      ? mixHexColors(fluentSurface, paletteAccent, 0.22)
      : paletteContainer
    : hexToRgba(card.accentColor, 0.24)
  const onContainer = usesPalette ? (fluent ? colors.onSurface : paletteOnContainer) : card.accentColor

  return {
    opacity: 1,
    '--osd-width': `${metrics.width}px`,
    '--osd-height': `${metrics.height}px`,
    '--osd-radius': `${metrics.radius}px`,
    '--osd-shadow-offset-x': `${metrics.shadowOffsetX}px`,
    '--osd-shadow-offset-y': `${metrics.shadowOffsetY}px`,
    '--osd-shadow-blur': `${metrics.shadowBlur}px`,
    '--osd-shadow-spread': `${metrics.shadowSpread}px`,
    '--osd-shadow': buildOsdShadowCss(
      metrics.shadowOffsetX,
      metrics.shadowOffsetY,
      metrics.shadowBlur,
      metrics.shadowSpread,
      card.shadowColor,
      card.shadowOpacity
    ),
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
    '--osd-unit': `${metrics.unit}px`,
    '--osd-rail-height': `${metrics.railHeight}px`,
    '--osd-handle-width': `${metrics.handleWidth}px`,
    '--osd-segment-gap': `${metrics.segmentGap}px`,
    '--osd-ring-radius': `${metrics.ringRadius}px`,
    '--osd-ring-stroke': `${metrics.ringStroke}px`,
    '--osd-badge-size': `${metrics.badgeSize}px`,
    '--osd-badge-inset': `${metrics.badgeInset}px`,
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
}: OverlayPreviewScaleInput = {}): number {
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

export function hexToRgba(hex: unknown, alpha = 1): string {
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
export function mixHexColors(from: string, to: string, amount: unknown): string {
  const start = parseHexColor(from)
  const end = parseHexColor(to)
  if (!start || !end) {
    return from
  }

  const ratio = Math.max(0, Math.min(1, Number(amount) || 0))
  const mixed = start.map((channel, index) => Math.round(channel + (end[index] - channel) * ratio))
  return `#${mixed.map(channel => channel.toString(16).padStart(2, '0')).join('')}`
}

function parseHexColor(value: unknown): [number, number, number] | null {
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
