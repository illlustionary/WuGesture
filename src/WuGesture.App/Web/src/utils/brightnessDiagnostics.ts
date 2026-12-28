// 「亮度调节检测」结果的归一化与展示文案，纯函数便于单测；字段与宿主
// WebViewOutboundPayloadFactory.BrightnessDiagnostic / BrightnessDiagnosticFailed 保持一致。

import type { RawRecord } from './normalizers/primitives'

export type BrightnessChannel = 'wmi' | 'ddc' | 'unsupported'
export type BrightnessDdcOutcome = 'writable' | 'readonly' | 'unusable'
export type BrightnessWmiOutcome = 'writable' | 'unmatched' | 'unreadable' | 'write-failed'

export interface BrightnessDisplay {
  deviceName: string
  deviceId: string
  modelId: string
  displayName: string
  isPrimary: boolean
  isWmiMatched: boolean
  wmiOutcome: BrightnessWmiOutcome
  ddcOutcome: BrightnessDdcOutcome
  channel: BrightnessChannel
  currentBrightness: number | null
  supported: boolean
  reason: string
}

export interface BrightnessDisplayLike {
  deviceName?: string | null
  modelId?: string | null
  displayName?: string | null
  isWmiMatched?: unknown
  wmiOutcome?: unknown
  supported?: unknown
}

export interface BrightnessDiagnostics {
  ok: boolean
  error: string
  displays: BrightnessDisplay[]
}

const CHANNEL_VALUES = ['wmi', 'ddc', 'unsupported'] as const
const DDC_OUTCOME_VALUES = ['writable', 'readonly', 'unusable'] as const
const WMI_OUTCOME_VALUES = ['writable', 'unmatched', 'unreadable', 'write-failed'] as const

export const BRIGHTNESS_CHANNEL_LABELS: Record<BrightnessChannel, string> = {
  wmi: 'WMI',
  ddc: 'DDC/CI',
  unsupported: '不支持'
}

export const BRIGHTNESS_DDC_OUTCOME_LABELS: Record<BrightnessDdcOutcome, string> = {
  writable: '可写',
  readonly: '只读',
  unusable: '不可用'
}

export const BRIGHTNESS_WMI_OUTCOME_LABELS: Record<BrightnessWmiOutcome, string> = {
  writable: '可写',
  unmatched: '实例不匹配',
  unreadable: '读取失败',
  'write-failed': '写入校验失败'
}

export function normalizeBrightnessDiagnostics(message: RawRecord | null | undefined): BrightnessDiagnostics {
  const error = trimmed(message?.error)
  if (message?.ok !== true) {
    return {
      ok: false,
      error: error || '亮度检测失败，请查看日志了解详情。',
      displays: []
    }
  }

  const displays = Array.isArray(message.displays)
    ? message.displays.map(normalizeDisplay).filter((display): display is BrightnessDisplay => Boolean(display))
    : []
  return { ok: true, error: '', displays }
}

export function getBrightnessDisplayTitle(display: BrightnessDisplayLike | null | undefined): string {
  return trimmed(display?.modelId) || trimmed(display?.displayName) || trimmed(display?.deviceName) || '未知显示器'
}

export function getBrightnessDisplaySubtitle(display: BrightnessDisplayLike | null | undefined): string {
  const title = getBrightnessDisplayTitle(display)
  const parts: string[] = []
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

export function getBrightnessChannelLabel(channel: unknown): string {
  return BRIGHTNESS_CHANNEL_LABELS[channel as BrightnessChannel] ?? BRIGHTNESS_CHANNEL_LABELS.unsupported
}

export function getBrightnessStatusLabel(display: BrightnessDisplayLike | null | undefined): string {
  return display?.supported ? '正常' : '不支持'
}

export function formatBrightnessLevel(value: unknown): string {
  if (typeof value !== 'number' || !Number.isFinite(value)) {
    return '不可用'
  }
  return `${Math.max(0, Math.min(100, Math.round(value)))}%`
}

export function describeBrightnessDdcOutcome(outcome: unknown): string {
  return `DDC/CI 自检：${BRIGHTNESS_DDC_OUTCOME_LABELS[outcome as BrightnessDdcOutcome] ?? BRIGHTNESS_DDC_OUTCOME_LABELS.unusable}`
}

export function describeBrightnessWmiOutcome(display: BrightnessDisplayLike | null | undefined): string {
  if (!display?.isWmiMatched) {
    return 'WMI：实例不匹配内置屏'
  }
  return `WMI：${BRIGHTNESS_WMI_OUTCOME_LABELS[display.wmiOutcome as BrightnessWmiOutcome] ?? '不可用'}`
}

function normalizeDisplay(source: unknown): BrightnessDisplay | null {
  if (!source || typeof source !== 'object') {
    return null
  }

  const record = source as RawRecord
  return {
    deviceName: trimmed(record.deviceName),
    deviceId: trimmed(record.deviceId),
    modelId: trimmed(record.modelId),
    displayName: trimmed(record.displayName),
    isPrimary: record.isPrimary === true,
    isWmiMatched: record.isWmiMatched === true,
    wmiOutcome: pickEnum(record.wmiOutcome, WMI_OUTCOME_VALUES, 'unmatched'),
    ddcOutcome: pickEnum(record.ddcOutcome, DDC_OUTCOME_VALUES, 'unusable'),
    channel: pickEnum(record.channel, CHANNEL_VALUES, 'unsupported'),
    currentBrightness: normalizeBrightness(record.currentBrightness),
    supported: record.supported === true,
    reason: trimmed(record.reason)
  }
}

function normalizeBrightness(value: unknown): number | null {
  if (typeof value !== 'number' || !Number.isFinite(value) || value < 0 || value > 100) {
    return null
  }
  return Math.round(value)
}

function pickEnum<T extends string>(value: unknown, values: readonly T[], fallback: T): T {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  return (values as readonly string[]).includes(normalized) ? (normalized as T) : fallback
}

function trimmed(value: unknown): string {
  return typeof value === 'string' ? value.trim() : ''
}
