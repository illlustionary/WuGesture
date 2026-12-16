import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { normalizeObjectKeys } from './primitives.js'

export function normalizeWebDavSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    address: String(settings?.address ?? DEFAULT_UI_SETTINGS.webDav.address).trim(),
    userName: String(settings?.userName ?? DEFAULT_UI_SETTINGS.webDav.userName).trim(),
    password: String(settings?.password ?? DEFAULT_UI_SETTINGS.webDav.password),
    remotePath: String(settings?.remotePath ?? DEFAULT_UI_SETTINGS.webDav.remotePath).trim()
  }
}
