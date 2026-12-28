import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'

/** 宿主配置或消息等外部原始负载：字段类型不可信，由各归一化函数收敛。 */
export type RawRecord = Record<string, any>

export function normalizeObjectKeys(source: unknown): RawRecord {
  if (!source || typeof source !== 'object') {
    return {}
  }

  const normalized: RawRecord = {}
  for (const [key, value] of Object.entries(source)) {
    const normalizedKey = key.charAt(0).toLowerCase() + key.slice(1)
    normalized[normalizedKey] = value
  }

  return normalized
}

export function clampInteger(value: unknown, min: number, max: number, fallback: number): number {
  const parsed = Number.parseInt(String(value ?? ''), 10)
  if (!Number.isFinite(parsed)) {
    return fallback
  }

  return Math.min(max, Math.max(min, parsed))
}

// 步进值 0 或负数等同于“未设置”，与宿主 GestureConfigMapper.NormalizeAmount 保持一致。
export function normalizeAmount(value: unknown): number {
  const parsed = Number.parseInt(String(value ?? ''), 10)
  const candidate = Number.isFinite(parsed) && parsed <= 0 ? GESTURE_EDITOR_LIMITS.amount.fallback : value
  return clampInteger(
    candidate,
    GESTURE_EDITOR_LIMITS.amount.min,
    GESTURE_EDITOR_LIMITS.amount.max,
    GESTURE_EDITOR_LIMITS.amount.fallback
  )
}

export function clampFloat(value: unknown, min: number, max: number, fallback: number): number {
  const parsed = Number.parseFloat(String(value ?? ''))
  if (!Number.isFinite(parsed)) {
    return fallback
  }

  return Math.min(max, Math.max(min, parsed))
}

export function normalizeColor(value: unknown, fallback: string): string {
  const normalized = String(value ?? '').trim()
  return normalized || fallback
}
