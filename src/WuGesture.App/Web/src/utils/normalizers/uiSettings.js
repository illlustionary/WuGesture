import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { normalizeAppBehaviorSettings } from './appBehavior.js'
import { normalizeAppearanceSettings, normalizeGestureSensitivitySettings } from './appearance.js'
import { normalizeGestureHintSettings } from './gestureHint.js'
import { normalizeLevelOsdSettings } from './levelOsd.js'
import { normalizeMouseTrailSettings } from './mouseTrail.js'
import { normalizeObjectKeys } from './primitives.js'
import { normalizeSidebarSettings } from './sidebar.js'
import { normalizeUpdateSettings } from './update.js'
import { normalizeWebDavSettings } from './webDav.js'

export function createDefaultUiSettings() {
  return cloneUiSettings(DEFAULT_UI_SETTINGS)
}

export function cloneUiSettings(settings) {
  const source = normalizeObjectKeys(settings)
  return {
    appearance: normalizeAppearanceSettings(source.appearance),
    sidebar: normalizeSidebarSettings(source.sidebar),
    mouseTrail: normalizeMouseTrailSettings(source.mouseTrail),
    gestureHint: normalizeGestureHintSettings(source.gestureHint),
    levelOsd: normalizeLevelOsdSettings(source.levelOsd),
    gestureSensitivity: normalizeGestureSensitivitySettings(source.gestureSensitivity),
    appBehavior: normalizeAppBehaviorSettings(source.appBehavior),
    webDav: normalizeWebDavSettings(source.webDav),
    update: normalizeUpdateSettings(source.update),
    onboarding: normalizeOnboardingSettings(source.onboarding)
  }
}

export function normalizeUiSettings(settings) {
  return cloneUiSettings(settings)
}

export function normalizeOnboardingSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    welcomeCompleted: Boolean(settings?.welcomeCompleted ?? DEFAULT_UI_SETTINGS.onboarding.welcomeCompleted)
  }
}
