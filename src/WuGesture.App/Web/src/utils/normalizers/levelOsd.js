import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampInteger, normalizeColor, normalizeObjectKeys } from './primitives.js'
import { normalizeOverlayAppearanceTheme } from '@/utils/overlayAppearance'

export function normalizeLevelOsdSettings(settings) {
  settings = normalizeObjectKeys(settings)
  // 旧版位置字段（position/offsetX/offsetY）只用于识别旧配置下的尺寸/圆角默认值，不再参与位置换算。
  const legacy = settings?.position !== undefined || settings?.offsetX !== undefined || settings?.offsetY !== undefined
  const widthRaw = clampInteger(
    settings?.width,
    GESTURE_EDITOR_LIMITS.levelOsdWidth.min,
    GESTURE_EDITOR_LIMITS.levelOsdWidth.max,
    DEFAULT_UI_SETTINGS.levelOsd.width
  )
  const heightRaw = clampInteger(
    settings?.height,
    GESTURE_EDITOR_LIMITS.levelOsdHeight.min,
    GESTURE_EDITOR_LIMITS.levelOsdHeight.max,
    DEFAULT_UI_SETTINGS.levelOsd.height
  )
  const width = widthRaw
  const height = heightRaw
  const rawCornerRadius = clampInteger(
    settings?.cornerRadius,
    GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.min,
    GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.max,
    DEFAULT_UI_SETTINGS.levelOsd.cornerRadius
  )
  const autoSize =
    settings?.autoSize !== undefined
      ? Boolean(settings.autoSize)
      : legacy
        ? widthRaw === DEFAULT_UI_SETTINGS.levelOsd.width && heightRaw === DEFAULT_UI_SETTINGS.levelOsd.height
        : DEFAULT_UI_SETTINGS.levelOsd.autoSize

  const readOffset = key =>
    clampInteger(
      settings?.[key],
      GESTURE_EDITOR_LIMITS.levelOsdOffset.min,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.max,
      DEFAULT_UI_SETTINGS.levelOsd[key]
    )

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
    // 旧版默认圆角 22 表示“未自定义”；迁移时归为 0（跟随外观主题预设圆角）。
    cornerRadius: legacy && rawCornerRadius === 22 ? 0 : rawCornerRadius,
    autoSize,
    appearanceTheme: normalizeOverlayAppearanceTheme(settings?.appearanceTheme),
    // 旧配置没有新偏移字段，直接回落到居中（0）；旧 position/offsetX/offsetY 不参与换算。
    volumeOffsetX: readOffset('volumeOffsetX'),
    volumeOffsetY: readOffset('volumeOffsetY'),
    brightnessOffsetX: readOffset('brightnessOffsetX'),
    brightnessOffsetY: readOffset('brightnessOffsetY')
  }
}
