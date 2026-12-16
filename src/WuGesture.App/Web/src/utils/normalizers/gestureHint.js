import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampFloat, clampInteger, normalizeObjectKeys } from './primitives.js'

export function normalizeGestureHintSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    enabled: Boolean(settings?.enabled ?? DEFAULT_UI_SETTINGS.gestureHint.enabled),
    displayDurationMs: clampInteger(
      settings?.displayDurationMs,
      GESTURE_EDITOR_LIMITS.hintDisplayDuration.min,
      GESTURE_EDITOR_LIMITS.hintDisplayDuration.max,
      DEFAULT_UI_SETTINGS.gestureHint.displayDurationMs
    ),
    fadeDurationMs: clampInteger(
      settings?.fadeDurationMs,
      GESTURE_EDITOR_LIMITS.hintFadeDuration.min,
      GESTURE_EDITOR_LIMITS.hintFadeDuration.max,
      DEFAULT_UI_SETTINGS.gestureHint.fadeDurationMs
    ),
    fontFamily:
      String(settings?.fontFamily ?? DEFAULT_UI_SETTINGS.gestureHint.fontFamily).trim() ||
      DEFAULT_UI_SETTINGS.gestureHint.fontFamily,
    fontSize: clampFloat(
      settings?.fontSize,
      GESTURE_EDITOR_LIMITS.hintFontSize.min,
      GESTURE_EDITOR_LIMITS.hintFontSize.max,
      DEFAULT_UI_SETTINGS.gestureHint.fontSize
    ),
    textColor:
      String(settings?.textColor ?? DEFAULT_UI_SETTINGS.gestureHint.textColor).trim() ||
      DEFAULT_UI_SETTINGS.gestureHint.textColor,
    backgroundColor:
      String(settings?.backgroundColor ?? DEFAULT_UI_SETTINGS.gestureHint.backgroundColor).trim() ||
      DEFAULT_UI_SETTINGS.gestureHint.backgroundColor,
    backgroundOpacity: clampInteger(
      settings?.backgroundOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.backgroundOpacity
    ),
    widthPercent: clampInteger(
      settings?.widthPercent,
      GESTURE_EDITOR_LIMITS.hintWidthPercent.min,
      GESTURE_EDITOR_LIMITS.hintWidthPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.widthPercent
    ),
    autoWidth: Boolean(settings?.autoWidth ?? DEFAULT_UI_SETTINGS.gestureHint.autoWidth),
    heightPercent: clampInteger(
      settings?.heightPercent,
      GESTURE_EDITOR_LIMITS.hintHeightPercent.min,
      GESTURE_EDITOR_LIMITS.hintHeightPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.heightPercent
    ),
    cornerRadius: clampFloat(
      settings?.cornerRadius,
      GESTURE_EDITOR_LIMITS.hintCornerRadius.min,
      GESTURE_EDITOR_LIMITS.hintCornerRadius.max,
      DEFAULT_UI_SETTINGS.gestureHint.cornerRadius
    ),
    bottomOffsetPercent: clampInteger(
      settings?.bottomOffsetPercent,
      GESTURE_EDITOR_LIMITS.hintBottomOffsetPercent.min,
      GESTURE_EDITOR_LIMITS.hintBottomOffsetPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.bottomOffsetPercent
    )
  }
}
