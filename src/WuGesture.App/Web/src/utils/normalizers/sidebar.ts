import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampInteger, normalizeObjectKeys } from './primitives'

export function normalizeSidebarSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  return {
    collapsed: Boolean(settings?.collapsed ?? DEFAULT_UI_SETTINGS.sidebar.collapsed),
    iconOnly: Boolean(settings?.iconOnly ?? DEFAULT_UI_SETTINGS.sidebar.iconOnly),
    width: clampInteger(
      settings?.width,
      GESTURE_EDITOR_LIMITS.sidebarWidth.min,
      GESTURE_EDITOR_LIMITS.sidebarWidth.max,
      GESTURE_EDITOR_LIMITS.sidebarWidth.fallback
    ),
    revealDistance: clampInteger(
      settings?.revealDistance,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.min,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.max,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.fallback
    ),
    railHoverDelay: clampInteger(
      settings?.railHoverDelay,
      GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay.min,
      GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay.max,
      GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay.fallback
    )
  }
}
