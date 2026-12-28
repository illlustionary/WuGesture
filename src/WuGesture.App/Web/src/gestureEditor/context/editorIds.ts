import { buildGestureRuleIdentity } from '@/utils/gestureEditorRuleIdentity'
import type { RawRecord } from '@/utils/normalizers'

export function createRuleId(seed: number | string): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID()
  }

  return `rule-${seed}-${Date.now()}-${Math.random().toString(16).slice(2)}`
}

export function createRequestId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID()
  }

  return `request-${Date.now()}-${Math.random().toString(16).slice(2)}`
}

export function getRuleIdentity(rule: RawRecord | null | undefined): string {
  return buildGestureRuleIdentity(rule)
}
