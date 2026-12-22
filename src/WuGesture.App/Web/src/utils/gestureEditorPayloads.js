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
  parsePattern
} from './gestureEditorNormalizers'
import { getGestureMnemonic } from './gestureEditorFormatters'
import { normalizeTrajectory } from './gestureTrajectory'
import { ACTION_TYPES } from '@/constants/gestureEditorOptions'

export function toPayloadRule(rule) {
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

export function toPayloadAction(rule) {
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
        .map(argument => String(argument ?? '').trim())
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

export function toPayloadApplication(application) {
  const name = String(application?.name ?? '').trim()
  const displayName = String(application?.displayName ?? '').trim()
  return {
    name,
    displayName: displayName || name,
    path: String(application?.path ?? '').trim(),
    categories: Array.isArray(application?.categories)
      ? application.categories.map(category => String(category ?? '').trim()).filter(Boolean)
      : []
  }
}

export function toPayloadEdgeAction(action) {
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

export function toPayloadUiSettings(settings) {
  const payload = normalizeUiSettings(settings)
  // 系统强调色由宿主每次读取，只参与前端配色，不写入配置文件。
  delete payload.appearance.systemAccent
  // 排除项图标同样是宿主的运行态信息；保存时只写身份字段。
  payload.appBehavior.excludedApplications = /** @type {any} */ (
    payload.appBehavior.excludedApplications.map(application => ({
      name: application.name,
      displayName: application.displayName,
      path: application.path,
      disableGestures: application.disableGestures,
      disableEdgeActions: application.disableEdgeActions
    }))
  )
  return payload
}

/**
 * Serialises one reusable action. `id` and `name` are the library fields; the rest is the shared
 * command shape used by rules and edge bindings.
 */
export function toPayloadActionDefinition(action) {
  return {
    id: String(action?.id ?? '').trim(),
    name: String(action?.name ?? '').trim(),
    ...toPayloadAction(action)
  }
}

/**
 * @param {{
 *   rules: any[],
 *   applications: any[],
 *   categories?: string[],
 *   edgeActions: any[],
 *   actions?: any[],
 *   uiSettings: any
 * }} config
 */
export function buildConfigPayload({ rules, applications, categories, edgeActions, actions = [], uiSettings }) {
  return {
    rules: rules.map(toPayloadRule),
    actions: actions.map(toPayloadActionDefinition),
    applications: applications.map(toPayloadApplication),
    categories: [...new Set((categories ?? []).map(category => String(category ?? '').trim()).filter(Boolean))],
    edgeActions: edgeActions.map(toPayloadEdgeAction),
    uiSettings: toPayloadUiSettings(uiSettings)
  }
}

export function getWebDavSignature(settings) {
  return JSON.stringify(normalizeWebDavSettings(settings))
}
