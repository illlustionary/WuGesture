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
    onboarding: normalizeOnboardingSettings(source.onboarding),
    extensions: normalizeExtensionsSettings(source.extensions)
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

/** 扩展禁用列表与宿主 GestureUiSettings.Extensions 一致：trim、去空、忽略大小写去重，非数组回退空数组。 */
export function normalizeExtensionsSettings(settings) {
  settings = normalizeObjectKeys(settings)
  const disabled = settings?.disabled
  if (!Array.isArray(disabled)) {
    return { disabled: [] }
  }

  const seen = new Set()
  const normalizedDisabled = []
  for (const value of disabled) {
    const normalized = String(value ?? '').trim()
    if (!normalized) {
      continue
    }
    const key = normalized.toLowerCase()
    if (seen.has(key)) {
      continue
    }
    seen.add(key)
    normalizedDisabled.push(normalized)
  }

  return { disabled: normalizedDisabled }
}
