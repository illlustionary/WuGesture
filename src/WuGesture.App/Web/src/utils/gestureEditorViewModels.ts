import { ACTION_TYPES, MOUSE_BUTTONS, OPERATIONS } from '@/constants/gestureEditorOptions'
import {
  normalizeActionType,
  normalizeAmount,
  normalizeBrightnessOperation,
  normalizeMouseButton,
  normalizeModifierButtons,
  normalizeProgramArguments,
  normalizeVolumeOperation,
  normalizeWheelModifier,
  normalizeWindowOperation,
  parseScope,
  toPatternText,
  type RawRecord
} from './normalizers'
import { getGestureMnemonic } from './gestureEditorFormatters'
import { normalizeTrajectory } from './gestureTrajectory'

export interface ViewRule<TId = string | number> {
  id: TId
  scopeKind: string
  scopeName: string
  patternText: string
  trajectory: number[][]
  wheelModifier: string
  executeOnWheel: boolean
  mouseButton: string
  modifierButtons: string[]
  actionId: string
  actionName: string
  keysText: string
  actionType: string
  windowOperation: string
  volumeOperation: string
  brightnessOperation: string
  amount: number
  programPath: string
  programArguments: string[]
  programName: string
  programIcon: string
  programMissing: boolean
  extensionId: string
  extensionActionId: string
}

export interface ViewApplication {
  name: string
  displayName: string
  path: string
  categories: string[]
  icon: string
}

export interface GestureDraft {
  actionId: string
  actionName: string
  patternText: string
  trajectory: number[][]
  wheelModifier: string
  executeOnWheel: boolean
  mouseButton: string
  modifierButtons: string[]
  keysText: string
  actionType: string
  windowOperation: string
  volumeOperation: string
  brightnessOperation: string
  amount: number
  programPath: string
  programArguments: string[]
  programName: string
  programIcon: string
  programMissing: boolean
  extensionId: string
  extensionActionId: string
}

export function toViewRule<TId>(rule: RawRecord, id: TId): ViewRule<TId> {
  const scope = parseScope(rule.scope)
  const wheelModifier = normalizeWheelModifier(rule.wheelModifier)
  const mouseButton = normalizeMouseButton(rule.mouseButton)
  return {
    id,
    scopeKind: scope.kind,
    scopeName: scope.name,
    patternText: toPatternText(rule.pattern),
    trajectory: normalizeTrajectory(rule.trajectory),
    wheelModifier,
    executeOnWheel: wheelModifier !== '' && Boolean(rule.executeOnWheel),
    mouseButton,
    modifierButtons: normalizeModifierButtons(rule.modifierButtons, mouseButton),
    actionId: String(rule.actionId ?? '').trim(),
    actionName: rule.actionName ?? '',
    keysText: Array.isArray(rule.keys) ? rule.keys.join(' + ') : '',
    actionType: normalizeActionType(rule.actionType),
    windowOperation: normalizeWindowOperation(rule.operation),
    volumeOperation: normalizeVolumeOperation(rule.operation),
    brightnessOperation: normalizeBrightnessOperation(rule.operation),
    amount: normalizeAmount(rule.amount),
    programPath: String(rule.path ?? '').trim(),
    programArguments: normalizeProgramArguments(rule.arguments),
    programName: String(rule.programName ?? '').trim(),
    programIcon: String(rule.programIcon ?? '').trim(),
    programMissing: Boolean(rule.programMissing),
    extensionId: String(rule.extensionId ?? rule.action?.extensionId ?? '').trim(),
    extensionActionId: String(rule.extensionActionId ?? rule.action?.extensionActionId ?? '').trim()
  }
}

export function toViewApplication(application: RawRecord): ViewApplication {
  const categories = normalizeCategories(application.categories)
  const name = String(application.name ?? '').trim()
  const displayName = String(application.displayName ?? '').trim()
  return {
    name,
    displayName: displayName || name,
    path: String(application.path ?? '').trim(),
    categories,
    icon: String(application.icon ?? '').trim()
  }
}

function normalizeCategories(categories: unknown): string[] {
  const values = Array.isArray(categories) ? categories : []
  return [...new Set(values.map(category => String(category ?? '').trim()).filter(Boolean))]
}

export function createRuleModel<TId>(
  scopeKind: string,
  scopeName: string,
  values: RawRecord = {},
  id: TId
): ViewRule<TId> {
  const wheelModifier = normalizeWheelModifier(values.wheelModifier)
  const patternText = values.patternText ?? (wheelModifier ? '' : 'Left')
  const mouseButton = normalizeMouseButton(values.mouseButton)
  return {
    id,
    scopeKind,
    scopeName,
    patternText,
    trajectory: normalizeTrajectory(values.trajectory),
    wheelModifier,
    executeOnWheel:
      values.executeOnWheel === undefined
        ? wheelModifier !== ''
        : wheelModifier !== '' && Boolean(values.executeOnWheel),
    mouseButton,
    modifierButtons: normalizeModifierButtons(values.modifierButtons, mouseButton),
    actionId: String(values.actionId ?? '').trim(),
    actionName:
      values.actionName ??
      getGestureMnemonic({
        patternText,
        wheelModifier,
        mouseButton,
        modifierButtons: values.modifierButtons
      }),
    keysText: values.keysText ?? '',
    actionType: normalizeActionType(values.actionType),
    windowOperation: normalizeWindowOperation(values.windowOperation),
    volumeOperation: normalizeVolumeOperation(values.volumeOperation),
    brightnessOperation: normalizeBrightnessOperation(values.brightnessOperation),
    amount: normalizeAmount(values.amount),
    programPath: String(values.programPath ?? '').trim(),
    programArguments: normalizeProgramArguments(values.programArguments),
    programName: String(values.programName ?? '').trim(),
    programIcon: String(values.programIcon ?? '').trim(),
    programMissing: Boolean(values.programMissing),
    extensionId: String(values.extensionId ?? '').trim(),
    extensionActionId: String(values.extensionActionId ?? '').trim()
  }
}

export function createEmptyGestureDraft(): GestureDraft {
  return {
    actionId: '',
    actionName: '',
    patternText: '',
    trajectory: [],
    wheelModifier: '',
    executeOnWheel: true,
    mouseButton: MOUSE_BUTTONS.right,
    modifierButtons: [],
    keysText: '',
    actionType: ACTION_TYPES.hotkey,
    windowOperation: OPERATIONS.toggleMaximize,
    volumeOperation: OPERATIONS.increase,
    brightnessOperation: OPERATIONS.increase,
    amount: 5,
    programPath: '',
    programArguments: [],
    programName: '',
    programIcon: '',
    programMissing: false,
    extensionId: '',
    extensionActionId: ''
  }
}
