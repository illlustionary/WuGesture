import { buildGestureRuleIdentity } from '@/utils/gestureEditorRuleIdentity'

export function createRuleId(seed) {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID()
  }

  return `rule-${seed}-${Date.now()}-${Math.random().toString(16).slice(2)}`
}

export function createRequestId() {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID()
  }

  return `request-${Date.now()}-${Math.random().toString(16).slice(2)}`
}

export function getRuleIdentity(rule) {
  return buildGestureRuleIdentity(rule)
}
