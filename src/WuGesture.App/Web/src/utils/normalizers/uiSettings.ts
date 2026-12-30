import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { normalizeAppBehaviorSettings } from './appBehavior'
import { normalizeAppearanceSettings, normalizeGestureSensitivitySettings } from './appearance'
import { normalizeGestureHintSettings } from './gestureHint'
import { normalizeLevelOsdSettings } from './levelOsd'
import { normalizeMouseTrailSettings } from './mouseTrail'
import { normalizeObjectKeys } from './primitives'
import { normalizeSidebarSettings } from './sidebar'
import { normalizeUpdateSettings } from './update'
import { normalizeWebDavSettings } from './webDav'

export function createDefaultUiSettings() {
  return cloneUiSettings(DEFAULT_UI_SETTINGS)
}

export function cloneUiSettings(settings: unknown) {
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

export function normalizeUiSettings(settings: unknown) {
  return cloneUiSettings(settings)
}

export function normalizeOnboardingSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  return {
    welcomeCompleted: Boolean(settings?.welcomeCompleted ?? DEFAULT_UI_SETTINGS.onboarding.welcomeCompleted)
  }
}

/** 扩展禁用列表与宿主 GestureUiSettings.Extensions 一致：trim、去空、忽略大小写去重，非数组回退空数组。 */
export function normalizeExtensionsSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  const hideTaskbarOnLaunch = Boolean(
    settings?.hideTaskbarOnLaunch ?? DEFAULT_UI_SETTINGS.extensions.hideTaskbarOnLaunch
  )
  const disabled = settings?.disabled
  if (!Array.isArray(disabled)) {
    return { disabled: [], hideTaskbarOnLaunch }
  }

  const seen = new Set<string>()
  const normalizedDisabled: string[] = []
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

  return { disabled: normalizedDisabled, hideTaskbarOnLaunch }
}
