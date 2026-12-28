import { APP_START_MODES } from '@/constants/gestureEditorOptions'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { normalizeExcludedApplications } from './applications'
import {
  normalizeAppStartMode,
  normalizeCloseButtonBehavior,
  normalizeWebViewReleaseMode,
  normalizeWindowTargetMode
} from './enums'
import { clampInteger, normalizeObjectKeys } from './primitives'

export function normalizeAppBehaviorSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  return {
    launchAtStartup: Boolean(settings?.launchAtStartup ?? DEFAULT_UI_SETTINGS.appBehavior.launchAtStartup),
    showConfigWindowOnLaunch: Boolean(
      settings?.showConfigWindowOnLaunch ?? DEFAULT_UI_SETTINGS.appBehavior.showConfigWindowOnLaunch
    ),
    startMode: normalizeAppStartMode(
      settings?.startMode ?? (settings?.runAsAdministrator ? APP_START_MODES.admin : undefined)
    ),
    disableGesturesInFullscreen: Boolean(
      settings?.disableGesturesInFullscreen ?? DEFAULT_UI_SETTINGS.appBehavior.disableGesturesInFullscreen
    ),
    disableGesturesOnDesktop: Boolean(
      settings?.disableGesturesOnDesktop ?? DEFAULT_UI_SETTINGS.appBehavior.disableGesturesOnDesktop
    ),
    disableEdgeActionsInFullscreen: Boolean(
      settings?.disableEdgeActionsInFullscreen ?? DEFAULT_UI_SETTINGS.appBehavior.disableEdgeActionsInFullscreen
    ),
    edgeClickThickness: clampInteger(
      settings?.edgeClickThickness ?? DEFAULT_UI_SETTINGS.appBehavior.edgeClickThickness,
      GESTURE_EDITOR_LIMITS.edgeClickThickness.min,
      GESTURE_EDITOR_LIMITS.edgeClickThickness.max,
      GESTURE_EDITOR_LIMITS.edgeClickThickness.fallback
    ),
    edgeClickHintEnabled: Boolean(
      settings?.edgeClickHintEnabled ?? DEFAULT_UI_SETTINGS.appBehavior.edgeClickHintEnabled
    ),
    edgeScrollHintEnabled: Boolean(
      settings?.edgeScrollHintEnabled ?? DEFAULT_UI_SETTINGS.appBehavior.edgeScrollHintEnabled
    ),
    closeButtonBehavior: normalizeCloseButtonBehavior(settings?.closeButtonBehavior),
    targetWindowMode: normalizeWindowTargetMode(settings?.targetWindowMode),
    webViewRelease: normalizeWebViewReleaseMode(settings?.webViewRelease),
    webViewReleaseMinutes: clampInteger(
      settings?.webViewReleaseMinutes ?? DEFAULT_UI_SETTINGS.appBehavior.webViewReleaseMinutes,
      GESTURE_EDITOR_LIMITS.webViewReleaseMinutes.min,
      GESTURE_EDITOR_LIMITS.webViewReleaseMinutes.max,
      GESTURE_EDITOR_LIMITS.webViewReleaseMinutes.fallback
    ),
    excludedApplications: normalizeExcludedApplications(settings?.excludedApplications)
  }
}
