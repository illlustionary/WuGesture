import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampInteger, normalizeColor, normalizeObjectKeys, type RawRecord } from './primitives'
import { normalizeOverlayAppearanceTheme, resolveOverlayCornerRadiusFollowPreset } from '@/utils/overlayAppearance'

function normalizeHexColor(value: unknown, fallback: string): string {
  const normalized = String(value ?? '')
    .trim()
    .replace(/^#/, '')
  const expanded =
    normalized.length === 3
      ? normalized
          .split('')
          .map(char => `${char}${char}`)
          .join('')
      : normalized
  if (!/^[0-9a-fA-F]{6}$/.test(expanded)) {
    return fallback
  }
  return `#${expanded.toUpperCase()}`
}

function parseLegacyShadowValue(value: unknown): number | null {
  if (value === undefined || value === null || value === '') {
    return null
  }
  const parsed = Number.parseInt(String(value), 10)
  return Number.isFinite(parsed) ? parsed : null
}

function resolveLevelOsdShadowFields(
  card: RawRecord,
  defaults: {
    shadowSpread: number
    shadowBlur: number
    shadowOpacity: number
    shadowOffsetX: number
    shadowOffsetY: number
    shadowColor: string
  }
) {
  // 旧配置使用 shadowSize/shadowBlur/shadowColor + 12 层硬叠加：
  // 旧默认阴影迁移为新默认；显式自定义保留旧值（shadowSize 映射为扩散范围），并补齐新字段默认。
  const legacySize = parseLegacyShadowValue(card?.shadowSize)
  const hasNewShadowField =
    card?.shadowSpread !== undefined ||
    card?.shadowOpacity !== undefined ||
    card?.shadowOffsetX !== undefined ||
    card?.shadowOffsetY !== undefined

  if (legacySize !== null && !hasNewShadowField) {
    const legacyBlur = parseLegacyShadowValue(card?.shadowBlur) ?? 8
    const legacyColor = normalizeHexColor(card?.shadowColor, '#000000')
    const customized = legacySize !== 8 || legacyBlur !== 8 || legacyColor !== '#000000'
    if (!customized) {
      return {
        shadowSpread: defaults.shadowSpread,
        shadowBlur: defaults.shadowBlur,
        shadowOpacity: defaults.shadowOpacity,
        shadowOffsetX: defaults.shadowOffsetX,
        shadowOffsetY: defaults.shadowOffsetY,
        shadowColor: defaults.shadowColor
      }
    }

    return {
      shadowSpread: clampInteger(
        legacySize,
        GESTURE_EDITOR_LIMITS.levelOsdShadowSpread.min,
        GESTURE_EDITOR_LIMITS.levelOsdShadowSpread.max,
        defaults.shadowSpread
      ),
      shadowBlur: clampInteger(
        legacyBlur,
        GESTURE_EDITOR_LIMITS.levelOsdShadowBlur.min,
        GESTURE_EDITOR_LIMITS.levelOsdShadowBlur.max,
        defaults.shadowBlur
      ),
      shadowOpacity: legacySize <= 0 ? 0 : defaults.shadowOpacity,
      shadowOffsetX: defaults.shadowOffsetX,
      shadowOffsetY: defaults.shadowOffsetY,
      shadowColor: legacyColor
    }
  }

  return {
    shadowSpread: clampInteger(
      card?.shadowSpread,
      GESTURE_EDITOR_LIMITS.levelOsdShadowSpread.min,
      GESTURE_EDITOR_LIMITS.levelOsdShadowSpread.max,
      defaults.shadowSpread
    ),
    shadowBlur: clampInteger(
      card?.shadowBlur,
      GESTURE_EDITOR_LIMITS.levelOsdShadowBlur.min,
      GESTURE_EDITOR_LIMITS.levelOsdShadowBlur.max,
      defaults.shadowBlur
    ),
    shadowOpacity: clampInteger(
      card?.shadowOpacity,
      GESTURE_EDITOR_LIMITS.levelOsdShadowOpacity.min,
      GESTURE_EDITOR_LIMITS.levelOsdShadowOpacity.max,
      defaults.shadowOpacity
    ),
    shadowOffsetX: clampInteger(
      card?.shadowOffsetX,
      GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetX.min,
      GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetX.max,
      defaults.shadowOffsetX
    ),
    shadowOffsetY: clampInteger(
      card?.shadowOffsetY,
      GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetY.min,
      GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetY.max,
      defaults.shadowOffsetY
    ),
    shadowColor: normalizeHexColor(card?.shadowColor, defaults.shadowColor)
  }
}

export function normalizeLevelOsdSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  const defaults = DEFAULT_UI_SETTINGS.levelOsd
  return {
    enabled: Boolean(settings?.enabled ?? defaults.enabled),
    shareConfig: Boolean(settings?.shareConfig ?? defaults.shareConfig),
    volume: normalizeLevelOsdCardSettings(settings?.volume, 'volume'),
    brightness: normalizeLevelOsdCardSettings(settings?.brightness, 'brightness')
  }
}

export function normalizeLevelOsdCardSettings(rawCard: unknown, kind = 'volume') {
  const card = normalizeObjectKeys(rawCard)
  const defaults = kind === 'brightness' ? DEFAULT_UI_SETTINGS.levelOsd.brightness : DEFAULT_UI_SETTINGS.levelOsd.volume
  let cornerRadius = clampInteger(
    card?.cornerRadius,
    GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.min,
    GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.max,
    defaults.cornerRadius
  )
  const cornerRadiusFollowPreset = resolveOverlayCornerRadiusFollowPreset(
    card?.cornerRadiusFollowPreset,
    cornerRadius,
    defaults.cornerRadius
  )
  // 跟随预设时仍保留一个可用的自定义回退值，便于用户之后关闭“跟随造型预设”。
  if (cornerRadiusFollowPreset && cornerRadius <= 0) {
    cornerRadius = defaults.cornerRadius
  }
  const shadow = resolveLevelOsdShadowFields(card, defaults)
  return {
    displayDurationMs: clampInteger(
      card?.displayDurationMs,
      GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.min,
      GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.max,
      defaults.displayDurationMs
    ),
    fadeDurationMs: clampInteger(
      card?.fadeDurationMs,
      GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.min,
      GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.max,
      defaults.fadeDurationMs
    ),
    backgroundColor: normalizeColor(card?.backgroundColor, defaults.backgroundColor),
    backgroundOpacity: clampInteger(
      card?.backgroundOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      defaults.backgroundOpacity
    ),
    textColor: normalizeColor(card?.textColor, defaults.textColor),
    trackColor: normalizeColor(card?.trackColor, defaults.trackColor),
    accentColor: normalizeColor(card?.accentColor, defaults.accentColor),
    width: clampInteger(
      card?.width,
      GESTURE_EDITOR_LIMITS.levelOsdWidth.min,
      GESTURE_EDITOR_LIMITS.levelOsdWidth.max,
      defaults.width
    ),
    // 旧配置缺 autoWidth 时按旧 autoSize 推断（缺省 true）；旧 height 不再读取。
    autoWidth: Boolean(card?.autoWidth ?? card?.autoSize ?? defaults.autoWidth),
    heightPercent: clampInteger(
      card?.heightPercent,
      GESTURE_EDITOR_LIMITS.levelOsdHeightPercent.min,
      GESTURE_EDITOR_LIMITS.levelOsdHeightPercent.max,
      defaults.heightPercent
    ),
    cornerRadiusFollowPreset,
    cornerRadius,
    appearanceTheme: normalizeOverlayAppearanceTheme(card?.appearanceTheme),
    classicRowGap: clampInteger(
      card?.classicRowGap,
      GESTURE_EDITOR_LIMITS.levelOsdClassicRowGap.min,
      GESTURE_EDITOR_LIMITS.levelOsdClassicRowGap.max,
      defaults.classicRowGap
    ),
    textScale: clampInteger(
      card?.textScale,
      GESTURE_EDITOR_LIMITS.levelOsdTextScale.min,
      GESTURE_EDITOR_LIMITS.levelOsdTextScale.max,
      defaults.textScale
    ),
    iconScale: clampInteger(
      card?.iconScale,
      GESTURE_EDITOR_LIMITS.levelOsdIconScale.min,
      GESTURE_EDITOR_LIMITS.levelOsdIconScale.max,
      defaults.iconScale
    ),
    shadowSpread: shadow.shadowSpread,
    shadowBlur: shadow.shadowBlur,
    shadowOpacity: shadow.shadowOpacity,
    shadowOffsetX: shadow.shadowOffsetX,
    shadowOffsetY: shadow.shadowOffsetY,
    shadowColor: shadow.shadowColor,
    hideIcon: Boolean(card?.hideIcon ?? defaults.hideIcon),
    hideText: Boolean(card?.hideText ?? defaults.hideText),
    offsetX: clampInteger(
      card?.offsetX,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.min,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.max,
      defaults.offsetX
    ),
    offsetY: clampInteger(
      card?.offsetY,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.min,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.max,
      defaults.offsetY
    )
  }
}
