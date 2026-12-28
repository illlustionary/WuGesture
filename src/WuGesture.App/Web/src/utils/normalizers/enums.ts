import {
  APP_START_MODES,
  CLOSE_BUTTON_BEHAVIORS,
  WEB_VIEW_RELEASE_MODES,
  WINDOW_TARGET_MODES
} from '@/constants/gestureEditorOptions'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'

export function normalizeAppStartMode(value: unknown): string {
  const normalized = String(value ?? '').trim()
  return Object.values(APP_START_MODES).includes(normalized) ? normalized : DEFAULT_UI_SETTINGS.appBehavior.startMode
}

export function normalizeCloseButtonBehavior(value: unknown): string {
  const normalized = String(value ?? '').trim()
  return Object.values(CLOSE_BUTTON_BEHAVIORS).includes(normalized)
    ? normalized
    : DEFAULT_UI_SETTINGS.appBehavior.closeButtonBehavior
}

export function normalizeWindowTargetMode(value: unknown): string {
  const normalized = String(value ?? '').trim()
  return Object.values(WINDOW_TARGET_MODES).includes(normalized)
    ? normalized
    : DEFAULT_UI_SETTINGS.appBehavior.targetWindowMode
}

export function normalizeWebViewReleaseMode(value: unknown): string {
  const normalized = String(value ?? '').trim()
  return Object.values(WEB_VIEW_RELEASE_MODES).includes(normalized)
    ? normalized
    : DEFAULT_UI_SETTINGS.appBehavior.webViewRelease
}
