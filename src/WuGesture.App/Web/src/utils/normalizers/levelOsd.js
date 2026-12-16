import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampInteger, normalizeColor, normalizeObjectKeys } from './primitives.js'

function normalizeLevelOsdPosition(value) {
  const normalized = String(value ?? '').trim()
  return ['center', 'top-center', 'bottom-center', 'top-left', 'top-right', 'bottom-left', 'bottom-right'].includes(
    normalized
  )
    ? normalized
    : DEFAULT_UI_SETTINGS.levelOsd.position
}

export function normalizeLevelOsdSettings(settings) {
  settings = normalizeObjectKeys(settings)
  const width = clampInteger(
    settings?.width,
    GESTURE_EDITOR_LIMITS.levelOsdWidth.min,
    GESTURE_EDITOR_LIMITS.levelOsdWidth.max,
    DEFAULT_UI_SETTINGS.levelOsd.width
  )
  const height = clampInteger(
    settings?.height,
    GESTURE_EDITOR_LIMITS.levelOsdHeight.min,
    GESTURE_EDITOR_LIMITS.levelOsdHeight.max,
    DEFAULT_UI_SETTINGS.levelOsd.height
  )
  const maxRadius = Math.min(width, height) / 2

  return {
    enabled: Boolean(settings?.enabled ?? DEFAULT_UI_SETTINGS.levelOsd.enabled),
    displayDurationMs: clampInteger(
      settings?.displayDurationMs,
      GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.min,
      GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.max,
      DEFAULT_UI_SETTINGS.levelOsd.displayDurationMs
    ),
    fadeDurationMs: clampInteger(
      settings?.fadeDurationMs,
      GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.min,
      GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.max,
      DEFAULT_UI_SETTINGS.levelOsd.fadeDurationMs
    ),
    backgroundColor: normalizeColor(settings?.backgroundColor, DEFAULT_UI_SETTINGS.levelOsd.backgroundColor),
    backgroundOpacity: clampInteger(
      settings?.backgroundOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.levelOsd.backgroundOpacity
    ),
    textColor: normalizeColor(settings?.textColor, DEFAULT_UI_SETTINGS.levelOsd.textColor),
    trackColor: normalizeColor(settings?.trackColor, DEFAULT_UI_SETTINGS.levelOsd.trackColor),
    volumeColor: normalizeColor(settings?.volumeColor, DEFAULT_UI_SETTINGS.levelOsd.volumeColor),
    brightnessColor: normalizeColor(settings?.brightnessColor, DEFAULT_UI_SETTINGS.levelOsd.brightnessColor),
    width,
    height,
    cornerRadius: Math.min(
      maxRadius,
      clampInteger(
        settings?.cornerRadius,
        GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.min,
        GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.max,
        DEFAULT_UI_SETTINGS.levelOsd.cornerRadius
      )
    ),
    position: normalizeLevelOsdPosition(settings?.position),
    offsetX: clampInteger(
      settings?.offsetX,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.min,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.max,
      DEFAULT_UI_SETTINGS.levelOsd.offsetX
    ),
    offsetY: clampInteger(
      settings?.offsetY,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.min,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.max,
      DEFAULT_UI_SETTINGS.levelOsd.offsetY
    )
  }
}
