import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampInteger, type RawRecord } from './primitives'

/**
 * 全屏拖拽定位的目标浮层：音量 OSD、亮度 OSD 与手势提示。
 * 字符串值与宿主 `OverlayPositionTargets` 的线协议值一致。
 */
export const OVERLAY_POSITION_TARGETS = {
  volume: 'volume',
  brightness: 'brightness',
  gestureHint: 'gestureHint'
} as const

export interface OverlayOffsetFields {
  section: string
  card?: string
  offsetX: string
  offsetY: string
  limit: 'levelOsdOffset' | 'hintOffset'
}

const OVERLAY_OFFSET_FIELDS: Record<string, OverlayOffsetFields> = {
  [OVERLAY_POSITION_TARGETS.volume]: {
    section: 'levelOsd',
    card: 'volume',
    offsetX: 'offsetX',
    offsetY: 'offsetY',
    limit: 'levelOsdOffset'
  },
  [OVERLAY_POSITION_TARGETS.brightness]: {
    section: 'levelOsd',
    card: 'brightness',
    offsetX: 'offsetX',
    offsetY: 'offsetY',
    limit: 'levelOsdOffset'
  },
  [OVERLAY_POSITION_TARGETS.gestureHint]: {
    section: 'gestureHint',
    offsetX: 'offsetX',
    offsetY: 'offsetY',
    limit: 'hintOffset'
  }
}

const OVERLAY_POSITION_TARGET_VALUES: readonly string[] = Object.values(OVERLAY_POSITION_TARGETS)

export function normalizeOverlayPositionTarget(value: unknown): string {
  return typeof value === 'string' && OVERLAY_POSITION_TARGET_VALUES.includes(value) ? value : ''
}

export function resolveOverlayOffsetFields(target: unknown): OverlayOffsetFields | null {
  return OVERLAY_OFFSET_FIELDS[normalizeOverlayPositionTarget(target)] ?? null
}

/**
 * 把拖拽消息里的偏移收敛到对应浮层的偏移范围（与宿主夹紧范围一致）。
 */
export function clampOverlayOffset(value: unknown, target: unknown): number {
  const fields = resolveOverlayOffsetFields(target)
  const limit = GESTURE_EDITOR_LIMITS[fields?.limit ?? 'levelOsdOffset']
  return clampInteger(value, limit.min, limit.max, 0)
}

/**
 * 把宿主拖拽回传的偏移写回 uiSettings（或设置页草稿）的对应字段；目标非法时返回 false。
 */
export function applyOverlayPositionOffsets(
  settings: RawRecord | null | undefined,
  target: unknown,
  offsetX: unknown,
  offsetY: unknown
): boolean {
  let normalizedTarget = normalizeOverlayPositionTarget(target)
  if (normalizedTarget === OVERLAY_POSITION_TARGETS.brightness && settings?.levelOsd?.shareConfig !== false) {
    normalizedTarget = OVERLAY_POSITION_TARGETS.volume
  }
  const fields = resolveOverlayOffsetFields(normalizedTarget)
  if (!fields) {
    return false
  }

  const section = fields.card ? settings?.[fields.section]?.[fields.card] : settings?.[fields.section]
  if (!section) {
    return false
  }

  section[fields.offsetX] = clampOverlayOffset(offsetX, normalizedTarget)
  section[fields.offsetY] = clampOverlayOffset(offsetY, normalizedTarget)
  return true
}
