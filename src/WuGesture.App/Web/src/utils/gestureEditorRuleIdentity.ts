import {
  normalizeModifierButtons,
  normalizeMouseButton,
  normalizeWheelModifier,
  parsePattern,
  toPatternText,
  type RawRecord
} from './normalizers'

/**
 * Builds the stable identity of one gesture binding. Both the host-config merge (rule id reuse) and
 * the editor's duplicate check must agree on what "the same gesture" means, so they share this key.
 */
export function buildGestureRuleIdentity(rule: RawRecord | null | undefined): string {
  const mouseButton = normalizeMouseButton(rule?.mouseButton)
  return [
    String(rule?.scopeKind ?? ''),
    String(rule?.scopeName ?? ''),
    mouseButton,
    normalizeModifierButtons(rule?.modifierButtons, mouseButton).join(','),
    toPatternText(parsePattern(rule?.patternText)),
    normalizeWheelModifier(rule?.wheelModifier)
  ].join('\u0000')
}
