import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampFloat, clampInteger, normalizeColor, normalizeObjectKeys } from './primitives'

function normalizeMouseTrailColor(value: unknown, fallback: string): string {
  const normalized = normalizeColor(value, fallback)
  return /^#ff[0-9a-f]{6}$/i.test(normalized) ? `#${normalized.slice(3)}` : normalized
}

export function normalizeMouseTrailSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  return {
    enabled: Boolean(settings?.enabled ?? DEFAULT_UI_SETTINGS.mouseTrail.enabled),
    inactiveColor: normalizeMouseTrailColor(settings?.inactiveColor, DEFAULT_UI_SETTINGS.mouseTrail.inactiveColor),
    activeColor: normalizeMouseTrailColor(settings?.activeColor, DEFAULT_UI_SETTINGS.mouseTrail.activeColor),
    inactiveThickness: clampFloat(
      settings?.inactiveThickness,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.min,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.max,
      DEFAULT_UI_SETTINGS.mouseTrail.inactiveThickness
    ),
    activeThickness: clampFloat(
      settings?.activeThickness,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.min,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.max,
      DEFAULT_UI_SETTINGS.mouseTrail.activeThickness
    ),
    inactiveOpacity: clampInteger(
      settings?.inactiveOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.mouseTrail.inactiveOpacity
    ),
    activeOpacity: clampInteger(
      settings?.activeOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.mouseTrail.activeOpacity
    )
  }
}
