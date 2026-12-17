import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampFloat, clampInteger, normalizeObjectKeys } from './primitives.js'
import { normalizeOverlayAppearanceTheme } from '@/utils/overlayAppearance'

export function normalizeGestureHintSettings(settings) {
  settings = normalizeObjectKeys(settings)
  // 旧版 bottomOffsetPercent 只用于识别旧配置下的圆角默认值，不再参与位置换算。
  const legacy = settings?.bottomOffsetPercent !== undefined
  const rawCornerRadius = clampFloat(
    settings?.cornerRadius,
    GESTURE_EDITOR_LIMITS.hintCornerRadius.min,
    GESTURE_EDITOR_LIMITS.hintCornerRadius.max,
    DEFAULT_UI_SETTINGS.gestureHint.cornerRadius
  )
  const heightPercent = clampInteger(
    settings?.heightPercent,
    GESTURE_EDITOR_LIMITS.hintHeightPercent.min,
    GESTURE_EDITOR_LIMITS.hintHeightPercent.max,
    DEFAULT_UI_SETTINGS.gestureHint.heightPercent
  )
  const offsetX = clampInteger(
    settings?.offsetX,
    GESTURE_EDITOR_LIMITS.hintOffset.min,
    GESTURE_EDITOR_LIMITS.hintOffset.max,
    DEFAULT_UI_SETTINGS.gestureHint.offsetX
  )
  const offsetY = clampInteger(
    settings?.offsetY,
    GESTURE_EDITOR_LIMITS.hintOffset.min,
    GESTURE_EDITOR_LIMITS.hintOffset.max,
    DEFAULT_UI_SETTINGS.gestureHint.offsetY
  )

  return {
    enabled: Boolean(settings?.enabled ?? DEFAULT_UI_SETTINGS.gestureHint.enabled),
    showGesturePath: Boolean(settings?.showGesturePath ?? DEFAULT_UI_SETTINGS.gestureHint.showGesturePath),
    easterEggEnabled: Boolean(settings?.easterEggEnabled ?? DEFAULT_UI_SETTINGS.gestureHint.easterEggEnabled),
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
    heightPercent,
    // 旧版默认圆角 28 表示“未自定义”；迁移时归为 0（跟随外观主题预设圆角）。
    cornerRadius: legacy && rawCornerRadius === 28 ? 0 : rawCornerRadius,
    appearanceTheme: normalizeOverlayAppearanceTheme(settings?.appearanceTheme),
    // 旧配置没有新偏移字段，直接回落到居中（0）；旧 bottomOffsetPercent 不参与换算。
    offsetX,
    offsetY
  }
}
