import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { normalizeUiStyle } from '@/theme/uiStyles'
import { clampInteger, normalizeColor, normalizeObjectKeys } from './primitives.js'

function normalizeSeedColor(value, fallback) {
  const normalized = String(value ?? '').trim()
  const match = /^#?([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(normalized)
  if (!match) {
    return fallback
  }

  const digits = match[1]
  const expanded = digits.length === 3 ? digits.replace(/./g, digit => digit + digit) : digits
  return `#${expanded.toUpperCase()}`
}

export function normalizeAppearanceSettings(settings) {
  settings = normalizeObjectKeys(settings)
  const theme = String(settings?.theme ?? DEFAULT_UI_SETTINGS.appearance.theme).toLowerCase()
  const colorSource = String(settings?.colorSource ?? DEFAULT_UI_SETTINGS.appearance.colorSource).toLowerCase()
  const schemeVariant = String(settings?.schemeVariant ?? DEFAULT_UI_SETTINGS.appearance.schemeVariant).trim()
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
    )
  }
}

export function normalizeGestureSensitivitySettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    percent: clampInteger(
      settings?.percent,
      GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.min,
      GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.max,
      DEFAULT_UI_SETTINGS.gestureSensitivity.percent
    )
  }
}
