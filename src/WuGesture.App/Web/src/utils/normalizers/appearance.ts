import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { ICON_VARIANT_PREFERENCES } from '@/constants/gestureEditorOptions'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { normalizeUiStyle } from '@/theme/uiStyles'
import { createEmptyOverlayPalette, OVERLAY_PALETTE_KEYS } from '@/theme/overlayPalette'
import { clampInteger, normalizeColor, normalizeObjectKeys } from './primitives'

function normalizeSeedColor(value: unknown, fallback: string): string {
  const normalized = String(value ?? '').trim()
  const match = /^#?([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(normalized)
  if (!match) {
    return fallback
  }

  const digits = match[1]
  const expanded = digits.length === 3 ? digits.replace(/./g, digit => digit + digit) : digits
  return `#${expanded.toUpperCase()}`
}

function normalizePaletteColor(value: unknown): string {
  const match = /^#?([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(String(value ?? '').trim())
  if (!match) {
    return ''
  }

  const digits = match[1]
  const expanded = digits.length === 3 ? digits.replace(/./g, digit => digit + digit) : digits
  return `#${expanded.toUpperCase()}`
}

function normalizeOverlayPaletteColors(source: unknown) {
  const normalized = createEmptyOverlayPalette().light
  if (!source || typeof source !== 'object') {
    return normalized
  }

  const record = normalizeObjectKeys(source)
  for (const key of OVERLAY_PALETTE_KEYS) {
    normalized[key] = normalizePaletteColor(record[key])
  }

  return normalized
}

export function normalizeOverlayPalette(source: unknown) {
  if (!source || typeof source !== 'object') {
    return createEmptyOverlayPalette()
  }

  const record = normalizeObjectKeys(source)
  return {
    light: normalizeOverlayPaletteColors(record.light),
    dark: normalizeOverlayPaletteColors(record.dark)
  }
}

export function normalizeAppearanceSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  const theme = String(settings?.theme ?? DEFAULT_UI_SETTINGS.appearance.theme).toLowerCase()
  const colorSource = String(settings?.colorSource ?? DEFAULT_UI_SETTINGS.appearance.colorSource).toLowerCase()
  const schemeVariant = String(settings?.schemeVariant ?? DEFAULT_UI_SETTINGS.appearance.schemeVariant).trim()
  const iconVariant = String(settings?.iconVariant ?? DEFAULT_UI_SETTINGS.appearance.iconVariant)
    .trim()
    .toLowerCase()
  return {
    theme: ['system', 'light', 'dark'].includes(theme) ? theme : DEFAULT_UI_SETTINGS.appearance.theme,
    colorSource: ['preset', 'custom', 'system'].includes(colorSource)
      ? colorSource
      : DEFAULT_UI_SETTINGS.appearance.colorSource,
    seedColor: normalizeSeedColor(settings?.seedColor, DEFAULT_UI_SETTINGS.appearance.seedColor),
    schemeVariant: ['tonalSpot', 'neutral', 'vibrant', 'expressive', 'monochrome'].includes(schemeVariant)
      ? schemeVariant
      : DEFAULT_UI_SETTINGS.appearance.schemeVariant,
    // 界面风格只接受前端注册表里已实现的 id，未知值回落 default。
    uiStyle: normalizeUiStyle(settings?.uiStyle ?? DEFAULT_UI_SETTINGS.appearance.uiStyle),
    // 图标风格偏好：default 默认（空心/选中实心），auto 跟随界面风格，line / filled 全局覆盖；空白、大小写宽松处理，非法值回落 default。
    iconVariant: ICON_VARIANT_PREFERENCES.includes(iconVariant)
      ? iconVariant
      : DEFAULT_UI_SETTINGS.appearance.iconVariant,
    // 是否隐藏自绘标题栏：普通 bool，默认 false，保留用户开启后的 true（兼容 PascalCase HideTitleBar）。
    hideTitleBar: Boolean(settings?.hideTitleBar ?? false),
    // 宿主读取的 Windows 强调色只参与前端配色，不写回配置文件。
    systemAccent: normalizeSeedColor(settings?.systemAccent, DEFAULT_UI_SETTINGS.appearance.systemAccent),
    lightTitleBarColor: normalizeColor(settings?.lightTitleBarColor, DEFAULT_UI_SETTINGS.appearance.lightTitleBarColor),
    lightTitleBarTextColor: normalizeColor(
      settings?.lightTitleBarTextColor,
      DEFAULT_UI_SETTINGS.appearance.lightTitleBarTextColor
    ),
    darkTitleBarColor: normalizeColor(settings?.darkTitleBarColor, DEFAULT_UI_SETTINGS.appearance.darkTitleBarColor),
    darkTitleBarTextColor: normalizeColor(
      settings?.darkTitleBarTextColor,
      DEFAULT_UI_SETTINGS.appearance.darkTitleBarTextColor
    ),
    overlayPalette: normalizeOverlayPalette(settings?.overlayPalette)
  }
}

export function normalizeGestureSensitivitySettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  return {
    percent: clampInteger(
      settings?.percent,
      GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.min,
      GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.max,
      DEFAULT_UI_SETTINGS.gestureSensitivity.percent
    )
  }
}
