import { UPDATE_SOURCES } from '@/constants/gestureEditorOptions'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { normalizeObjectKeys } from './primitives'

export function normalizeUpdateSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  const source = String(settings?.source ?? '').toLowerCase()
  return {
    checkForUpdates: Boolean(settings?.checkForUpdates ?? DEFAULT_UI_SETTINGS.update.checkForUpdates),
    notifyOnUpdateAvailable: Boolean(
      settings?.notifyOnUpdateAvailable ?? DEFAULT_UI_SETTINGS.update.notifyOnUpdateAvailable
    ),
    source: Object.values(UPDATE_SOURCES).includes(source) ? source : DEFAULT_UI_SETTINGS.update.source
  }
}
