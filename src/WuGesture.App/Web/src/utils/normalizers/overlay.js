import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { clampInteger } from './primitives.js'

/**
 * 全屏拖拽定位的目标浮层：音量 OSD、亮度 OSD 与手势提示。
 * 字符串值与宿主 `OverlayPositionTargets` 的线协议值一致。
 */
export const OVERLAY_POSITION_TARGETS = {
  volume: 'volume',
  brightness: 'brightness',
  gestureHint: 'gestureHint'
}

const OVERLAY_OFFSET_FIELDS = {
  [OVERLAY_POSITION_TARGETS.volume]: {
    section: 'levelOsd',
    offsetX: 'volumeOffsetX',
    offsetY: 'volumeOffsetY',
    limit: 'levelOsdOffset'
  },
  [OVERLAY_POSITION_TARGETS.brightness]: {
    section: 'levelOsd',
    offsetX: 'brightnessOffsetX',
    offsetY: 'brightnessOffsetY',
    limit: 'levelOsdOffset'
  },
  [OVERLAY_POSITION_TARGETS.gestureHint]: {
    section: 'gestureHint',
    offsetX: 'offsetX',
    offsetY: 'offsetY',
    limit: 'hintOffset'
  }
}

export function normalizeOverlayPositionTarget(value) {
  return Object.values(OVERLAY_POSITION_TARGETS).includes(value) ? value : ''
}

export function resolveOverlayOffsetFields(target) {
  return OVERLAY_OFFSET_FIELDS[normalizeOverlayPositionTarget(target)] ?? null
}

/**
 * 把拖拽消息里的偏移收敛到对应浮层的偏移范围（与宿主夹紧范围一致）。
 */
export function clampOverlayOffset(value, target) {
  const fields = resolveOverlayOffsetFields(target)
  const limit = GESTURE_EDITOR_LIMITS[fields?.limit ?? 'levelOsdOffset']
  return clampInteger(value, limit.min, limit.max, 0)
}

/**
 * 把宿主拖拽回传的偏移写回 uiSettings（或设置页草稿）的对应字段；目标非法时返回 false。
 */
export function applyOverlayPositionOffsets(settings, target, offsetX, offsetY) {
  const fields = resolveOverlayOffsetFields(target)
  if (!fields || !settings?.[fields.section]) {
    return false
  }

  const section = settings[fields.section]
  section[fields.offsetX] = clampOverlayOffset(offsetX, target)
  section[fields.offsetY] = clampOverlayOffset(offsetY, target)
  return true
}
