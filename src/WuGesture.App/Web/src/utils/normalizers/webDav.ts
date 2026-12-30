import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { normalizeObjectKeys } from './primitives'

const WEB_DAV_AUTO_BACKUP_INTERVALS = [6, 12, 24]

function normalizeAutoBackupIntervalHours(value: unknown): number {
  const n = Number(value)
  return WEB_DAV_AUTO_BACKUP_INTERVALS.includes(n) ? n : DEFAULT_UI_SETTINGS.webDav.autoBackupIntervalHours
}

export function normalizeWebDavSettings(rawSettings: unknown) {
  const settings = normalizeObjectKeys(rawSettings)
  const address = String(settings?.address ?? DEFAULT_UI_SETTINGS.webDav.address).trim()
  return {
    address,
    userName: String(settings?.userName ?? DEFAULT_UI_SETTINGS.webDav.userName).trim(),
    password: String(settings?.password ?? DEFAULT_UI_SETTINGS.webDav.password),
    remotePath: String(settings?.remotePath ?? DEFAULT_UI_SETTINGS.webDav.remotePath).trim(),
    autoBackupEnabled: Boolean(settings?.autoBackupEnabled) && address.length > 0,
    autoBackupIntervalHours: normalizeAutoBackupIntervalHours(settings?.autoBackupIntervalHours),
    passwordEncryptionEnabled: Boolean(settings?.passwordEncryptionEnabled),
    encryptionPassword: String(settings?.encryptionPassword ?? DEFAULT_UI_SETTINGS.webDav.encryptionPassword)
  }
}
