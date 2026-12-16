import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampInteger, normalizeObjectKeys } from './primitives.js'

export function normalizeSidebarSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    collapsed: Boolean(settings?.collapsed ?? DEFAULT_UI_SETTINGS.sidebar.collapsed),
    revealDistance: clampInteger(
      settings?.revealDistance,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.min,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.max,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.fallback
    )
  }
}
