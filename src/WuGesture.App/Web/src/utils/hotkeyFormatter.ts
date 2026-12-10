/**
 * 快捷键原始键名（Win32 虚拟键名，如 `Control`、`Oem6`、`D1`）到可读文本的转换。
 *
 * 注意：必须先按 `+` 拆分再映射。`OemPlus` 会映射成 `+`，映射后继续拆分会把单个键拆坏。
 */
export function splitHotkeyKeys(keysText: string): string[] {
  return String(keysText ?? '')
    .split('+')
    .map(key => key.trim())
    .filter(Boolean)
}

export function formatHotkeyKey(key: string, displayNames: Record<string, string> = {}): string {
  if (!key) {
    return ''
  }

  return displayNames?.[key] ?? key
}

export function getHotkeyKeyList(keysText: string, displayNames: Record<string, string> = {}): string[] {
  return splitHotkeyKeys(keysText).map(key => formatHotkeyKey(key, displayNames))
}

export function formatHotkeyKeysText(keysText: string, displayNames: Record<string, string> = {}): string {
  return getHotkeyKeyList(keysText, displayNames).join(' + ')
}
