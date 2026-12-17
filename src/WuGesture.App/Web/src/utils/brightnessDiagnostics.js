// 「亮度调节检测」结果的归一化与展示文案，纯函数便于单测；字段与宿主
// WebViewOutboundPayloadFactory.BrightnessDiagnostic / BrightnessDiagnosticFailed 保持一致。

const CHANNEL_VALUES = ['wmi', 'ddc', 'unsupported']
const DDC_OUTCOME_VALUES = ['writable', 'readonly', 'unusable']
const WMI_OUTCOME_VALUES = ['writable', 'unmatched', 'unreadable', 'write-failed']

export const BRIGHTNESS_CHANNEL_LABELS = {
  wmi: 'WMI',
  ddc: 'DDC/CI',
  unsupported: '不支持'
}

export const BRIGHTNESS_DDC_OUTCOME_LABELS = {
  writable: '可写',
  readonly: '只读',
  unusable: '不可用'
}

export const BRIGHTNESS_WMI_OUTCOME_LABELS = {
  writable: '可写',
  unmatched: '实例不匹配',
  unreadable: '读取失败',
  'write-failed': '写入校验失败'
}

export function normalizeBrightnessDiagnostics(message) {
  const error = trimmed(message?.error)
  if (message?.ok !== true) {
    return {
      ok: false,
      error: error || '亮度检测失败，请查看日志了解详情。',
      displays: []
    }
  }

  const displays = Array.isArray(message.displays) ? message.displays.map(normalizeDisplay).filter(Boolean) : []
  return { ok: true, error: '', displays }
}

export function getBrightnessDisplayTitle(display) {
  return trimmed(display?.modelId) || trimmed(display?.displayName) || trimmed(display?.deviceName) || '未知显示器'
}

export function getBrightnessDisplaySubtitle(display) {
  const title = getBrightnessDisplayTitle(display)
  const parts = []
  const displayName = trimmed(display?.displayName)
  if (displayName && displayName !== title) {
    parts.push(displayName)
  }
  const deviceName = trimmed(display?.deviceName)
  if (deviceName) {
    parts.push(deviceName)
  }
  return parts.join(' · ')
}

export function getBrightnessChannelLabel(channel) {
  return BRIGHTNESS_CHANNEL_LABELS[channel] ?? BRIGHTNESS_CHANNEL_LABELS.unsupported
}

export function getBrightnessStatusLabel(display) {
  return display?.supported ? '正常' : '不支持'
}

export function formatBrightnessLevel(value) {
  if (typeof value !== 'number' || !Number.isFinite(value)) {
    return '不可用'
  }
  return `${Math.max(0, Math.min(100, Math.round(value)))}%`
}

export function describeBrightnessDdcOutcome(outcome) {
  return `DDC/CI 自检：${BRIGHTNESS_DDC_OUTCOME_LABELS[outcome] ?? BRIGHTNESS_DDC_OUTCOME_LABELS.unusable}`
}

export function describeBrightnessWmiOutcome(display) {
  if (!display?.isWmiMatched) {
    return 'WMI：实例不匹配内置屏'
  }
  return `WMI：${BRIGHTNESS_WMI_OUTCOME_LABELS[display.wmiOutcome] ?? '不可用'}`
}

function normalizeDisplay(source) {
  if (!source || typeof source !== 'object') {
    return null
  }

  return {
    deviceName: trimmed(source.deviceName),
    deviceId: trimmed(source.deviceId),
    modelId: trimmed(source.modelId),
    displayName: trimmed(source.displayName),
    isPrimary: source.isPrimary === true,
    isWmiMatched: source.isWmiMatched === true,
    wmiOutcome: pickEnum(source.wmiOutcome, WMI_OUTCOME_VALUES, 'unmatched'),
    ddcOutcome: pickEnum(source.ddcOutcome, DDC_OUTCOME_VALUES, 'unusable'),
    channel: pickEnum(source.channel, CHANNEL_VALUES, 'unsupported'),
    currentBrightness: normalizeBrightness(source.currentBrightness),
    supported: source.supported === true,
    reason: trimmed(source.reason)
  }
}

function normalizeBrightness(value) {
  if (typeof value !== 'number' || !Number.isFinite(value) || value < 0 || value > 100) {
    return null
  }
  return Math.round(value)
}

function pickEnum(value, values, fallback) {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  return values.includes(normalized) ? normalized : fallback
}

function trimmed(value) {
  return typeof value === 'string' ? value.trim() : ''
}
