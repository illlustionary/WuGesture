import { MOUSE_BUTTONS, SCOPE_KINDS, WHEEL_DIRECTIONS } from '@/constants/gestureEditorOptions'

export function normalizeMouseButton(button: unknown): string {
  return String(button ?? '').toLowerCase() === MOUSE_BUTTONS.middle ? MOUSE_BUTTONS.middle : MOUSE_BUTTONS.right
}

// 修饰键按集合处理：白名单、去重、去掉触发键，并固定为 left,right,middle 顺序。
export function normalizeModifierButtons(buttons: unknown, triggerButton: unknown): string[] {
  const trigger = normalizeMouseButton(triggerButton)
  const allowed = [MOUSE_BUTTONS.left, MOUSE_BUTTONS.right, MOUSE_BUTTONS.middle]
  const values = new Set(
    (Array.isArray(buttons) ? buttons : [])
      .map(button =>
        String(button ?? '')
          .trim()
          .toLowerCase()
      )
      .filter(button => allowed.includes(button) && button !== trigger)
  )

  return allowed.filter(button => values.has(button))
}

export function normalizeWheelModifier(value: unknown): string {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  return normalized === WHEEL_DIRECTIONS.up || normalized === WHEEL_DIRECTIONS.down ? normalized : ''
}

export function normalizeWheelTrigger(value: unknown): string {
  return String(value ?? '').toLowerCase() === 'once' ? 'once' : 'repeat'
}

export function parseScope(scope: unknown): { kind: string; name: string } {
  const normalized = String(scope ?? '').trim()
  if (normalized.length === 0 || normalized.toLowerCase() === SCOPE_KINDS.global) {
    return { kind: SCOPE_KINDS.global, name: '' }
  }

  const colonIndex = normalized.indexOf(':')
  if (colonIndex === -1) {
    return { kind: SCOPE_KINDS.global, name: '' }
  }

  const kind = normalized.slice(0, colonIndex).trim().toLowerCase()
  const name = normalized.slice(colonIndex + 1).trim()
  if ((kind === SCOPE_KINDS.category || kind === SCOPE_KINDS.app) && name.length > 0) {
    return { kind, name }
  }

  return { kind: SCOPE_KINDS.global, name: '' }
}

export function buildScope(kind: unknown, name: unknown): string {
  if (kind === SCOPE_KINDS.category || kind === SCOPE_KINDS.app) {
    const trimmed = String(name ?? '').trim()
    return trimmed ? `${kind}:${trimmed}` : ''
  }

  return SCOPE_KINDS.global
}

export function parsePattern(text: unknown): string[] {
  return String(text ?? '')
    .split(/[\s,，]+/)
    .map(part => part.trim())
    .filter(Boolean)
}

export function parseKeys(text: unknown): string[] {
  return String(text ?? '')
    .split('+')
    .map(part => part.trim())
    .filter(Boolean)
}

export function toPatternText(pattern: unknown): string {
  if (!Array.isArray(pattern) || pattern.length === 0) {
    return ''
  }

  return pattern.join(', ')
}
