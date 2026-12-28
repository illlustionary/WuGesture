import {
  buildScope,
  normalizeActionType,
  normalizeAmount,
  normalizeBrightnessOperation,
  normalizeEdgeAction,
  normalizeFrictionCount,
  normalizeModifierButtons,
  normalizeMouseButton,
  normalizeUiSettings,
  normalizeWebDavSettings,
  normalizeVolumeOperation,
  normalizeWheelModifier,
  normalizeWindowOperation,
  parseKeys,
  parsePattern,
  type RawRecord
} from './normalizers'
import { getGestureMnemonic } from './gestureEditorFormatters'
import { normalizeTrajectory } from './gestureTrajectory'
import { ACTION_TYPES } from '@/constants/gestureEditorOptions'

export interface PayloadWindowAction {
  type: string
  operation: string
}

export interface PayloadVolumeAction {
  type: string
  operation: string
  amount: number
}

export interface PayloadBrightnessAction {
  type: string
  operation: string
  amount: number
}

export interface PayloadProgramAction {
  type: string
  path: string
  arguments: string[]
}

export interface PayloadExtensionAction {
  type: string
  extensionId: string
  extensionActionId: string
}

export interface PayloadHotkeyAction {
  type: string
  keys: string[]
}

export type PayloadAction =
  | PayloadWindowAction
  | PayloadVolumeAction
  | PayloadBrightnessAction
  | PayloadProgramAction
  | PayloadExtensionAction
  | PayloadHotkeyAction

export interface PayloadRule {
  scope: string
  mouseButton: string
  modifierButtons: string[]
  pattern: string[]
  trajectory: number[][]
  wheelModifier: string
  executeOnWheel: boolean
  actionId: string
  actionName: string
  action: PayloadAction
}

export interface PayloadApplication {
  name: string
  displayName: string
  path: string
  categories: string[]
}

export interface PayloadEdgeAction {
  enabled: boolean
  triggerType: string
  location: string
  wheelDirection: string
  mouseButton: string
  frictionCount: number
  actionId: string
  actionName: string
  hintEnabled: boolean | null
  action: PayloadAction
}

export type PayloadActionDefinition = PayloadAction & { id: string; name: string }

export type PayloadUiSettings = ReturnType<typeof normalizeUiSettings>

export interface ConfigPayloadInput {
  rules: readonly RawRecord[]
  applications: readonly RawRecord[]
  categories?: readonly unknown[]
  edgeActions: readonly RawRecord[]
  actions?: readonly RawRecord[]
  uiSettings: unknown
}

export interface ConfigPayload {
  rules: PayloadRule[]
  actions: PayloadActionDefinition[]
  applications: PayloadApplication[]
  categories: string[]
  edgeActions: PayloadEdgeAction[]
  uiSettings: PayloadUiSettings
}

export function toPayloadRule(rule: RawRecord): PayloadRule {
  const wheelModifier = normalizeWheelModifier(rule.wheelModifier)
  return {
    scope: buildScope(rule.scopeKind, rule.scopeName),
    mouseButton: normalizeMouseButton(rule.mouseButton),
    modifierButtons: normalizeModifierButtons(rule.modifierButtons, rule.mouseButton),
    pattern: parsePattern(rule.patternText),
    trajectory: normalizeTrajectory(rule.trajectory),
    wheelModifier,
    executeOnWheel: wheelModifier !== '' && Boolean(rule.executeOnWheel),
    actionId: String(rule.actionId ?? '').trim(),
    actionName: String(rule.actionName ?? '').trim() || getGestureMnemonic(rule),
    action: toPayloadAction(rule)
  }
}

export function toPayloadAction(rule: RawRecord): PayloadAction {
  if (normalizeActionType(rule.actionType) === ACTION_TYPES.window) {
    return {
      type: ACTION_TYPES.window,
      operation: normalizeWindowOperation(rule.windowOperation)
    }
  }

  if (normalizeActionType(rule.actionType) === ACTION_TYPES.volume) {
    return {
      type: ACTION_TYPES.volume,
      operation: normalizeVolumeOperation(rule.volumeOperation),
      amount: normalizeAmount(rule.amount)
    }
  }

  if (normalizeActionType(rule.actionType) === ACTION_TYPES.brightness) {
    return {
      type: ACTION_TYPES.brightness,
      operation: normalizeBrightnessOperation(rule.brightnessOperation),
      amount: normalizeAmount(rule.amount)
    }
  }

  if (normalizeActionType(rule.actionType) === ACTION_TYPES.program) {
    return {
      type: ACTION_TYPES.program,
      path: String(rule.programPath ?? '').trim(),
      arguments: (Array.isArray(rule.programArguments) ? rule.programArguments : [])
        .map((argument: unknown) => String(argument ?? '').trim())
        .filter(Boolean)
    }
  }

  if (normalizeActionType(rule.actionType) === ACTION_TYPES.extension) {
    return {
      type: ACTION_TYPES.extension,
      extensionId: String(rule.extensionId ?? '').trim(),
      extensionActionId: String(rule.extensionActionId ?? '').trim()
    }
  }

  return {
    type: ACTION_TYPES.hotkey,
    keys: parseKeys(rule.keysText)
  }
}

export function toPayloadApplication(application: RawRecord | null | undefined): PayloadApplication {
  const name = String(application?.name ?? '').trim()
  const displayName = String(application?.displayName ?? '').trim()
  return {
    name,
    displayName: displayName || name,
    path: String(application?.path ?? '').trim(),
    categories: Array.isArray(application?.categories)
      ? application.categories.map((category: unknown) => String(category ?? '').trim()).filter(Boolean)
      : []
  }
}

export function toPayloadEdgeAction(action: RawRecord | null | undefined): PayloadEdgeAction {
  const normalized = normalizeEdgeAction(action)
  return {
    enabled: Boolean(normalized.enabled),
    triggerType: normalized.triggerType,
    location: normalized.location,
    wheelDirection: normalized.wheelDirection,
    mouseButton: normalized.mouseButton,
    frictionCount: normalizeFrictionCount(normalized.frictionCount),
    actionId: normalized.actionId,
    actionName: normalized.actionName,
    hintEnabled: normalized.hintEnabled,
    action: toPayloadAction(normalized)
  }
}

export function toPayloadUiSettings(settings: unknown): PayloadUiSettings {
  const payload = normalizeUiSettings(settings)
  // 系统强调色由宿主每次读取，只参与前端配色，不写入配置文件。
  const appearance = payload.appearance as unknown as RawRecord
  delete appearance.systemAccent
  // 排除项图标同样是宿主的运行态信息；保存时只写身份字段。
  payload.appBehavior.excludedApplications = payload.appBehavior.excludedApplications.map(application => ({
    name: application.name,
    displayName: application.displayName,
    path: application.path,
    disableGestures: application.disableGestures,
    disableEdgeActions: application.disableEdgeActions
  })) as unknown as typeof payload.appBehavior.excludedApplications
  return payload
}

/**
 * Serialises one reusable action. `id` and `name` are the library fields; the rest is the shared
 * command shape used by rules and edge bindings.
 */
export function toPayloadActionDefinition(action: RawRecord): PayloadActionDefinition {
  return {
    id: String(action?.id ?? '').trim(),
    name: String(action?.name ?? '').trim(),
    ...toPayloadAction(action)
  }
}

export function buildConfigPayload({
  rules,
  applications,
  categories,
  edgeActions,
  actions = [],
  uiSettings
}: ConfigPayloadInput): ConfigPayload {
  return {
    rules: rules.map(toPayloadRule),
    actions: actions.map(toPayloadActionDefinition),
    applications: applications.map(toPayloadApplication),
    categories: [...new Set((categories ?? []).map(category => String(category ?? '').trim()).filter(Boolean))],
    edgeActions: edgeActions.map(toPayloadEdgeAction),
    uiSettings: toPayloadUiSettings(uiSettings)
  }
}

export function getWebDavSignature(settings: unknown): string {
  return JSON.stringify(normalizeWebDavSettings(settings))
}
