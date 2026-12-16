import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'

export function normalizeObjectKeys(source) {
  if (!source || typeof source !== 'object') {
    return {}
  }

  const normalized = {}
  for (const [key, value] of Object.entries(source)) {
    const normalizedKey = key.charAt(0).toLowerCase() + key.slice(1)
    normalized[normalizedKey] = value
  }

  return normalized
}

export function clampInteger(value, min, max, fallback) {
  const parsed = Number.parseInt(value, 10)
  if (!Number.isFinite(parsed)) {
    return fallback
  }

  return Math.min(max, Math.max(min, parsed))
}

// 步进值 0 或负数等同于“未设置”，与宿主 GestureConfigMapper.NormalizeAmount 保持一致。
export function normalizeAmount(value) {
  const parsed = Number.parseInt(value, 10)
  const candidate = Number.isFinite(parsed) && parsed <= 0 ? GESTURE_EDITOR_LIMITS.amount.fallback : value
  return clampInteger(
    candidate,
    GESTURE_EDITOR_LIMITS.amount.min,
    GESTURE_EDITOR_LIMITS.amount.max,
    GESTURE_EDITOR_LIMITS.amount.fallback
  )
}

export function clampFloat(value, min, max, fallback) {
  const parsed = Number.parseFloat(value)
  if (!Number.isFinite(parsed)) {
    return fallback
  }

  return Math.min(max, Math.max(min, parsed))
}

export function normalizeColor(value, fallback) {
  const normalized = String(value ?? '').trim()
  return normalized || fallback
}
