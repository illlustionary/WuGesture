import { EDGE_LOCATIONS, EDGE_TRIGGER_TYPES, MOUSE_BUTTONS, WHEEL_DIRECTIONS } from '@/constants/gestureEditorOptions'
import { DEFAULT_EDGE_ACTIONS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import {
  normalizeActionType,
  normalizeBrightnessOperation,
  normalizeProgramArguments,
  normalizeVolumeOperation,
  normalizeWindowOperation
} from './actions'
import { clampInteger, normalizeAmount, type RawRecord } from './primitives'

function normalizeOptionalBoolean(value: unknown): boolean | null {
  return value === true || value === false ? value : null
}

export function normalizeFrictionCount(value: unknown): number {
  return clampInteger(
    value,
    GESTURE_EDITOR_LIMITS.frictionCount.min,
    GESTURE_EDITOR_LIMITS.frictionCount.max,
    GESTURE_EDITOR_LIMITS.frictionCount.fallback
  )
}

export type NormalizedEdgeAction = ReturnType<typeof normalizeEdgeAction>

export function normalizeEdgeActions(edgeActions: unknown): NormalizedEdgeAction[] {
  const merged = new Map<string, NormalizedEdgeAction>()
  for (const action of DEFAULT_EDGE_ACTIONS) {
    // 默认动作常量不带 actionId，保持原样合并，缺失字段由调用方按空值处理。
    merged.set(getEdgeActionKey(action), { ...action } as unknown as NormalizedEdgeAction)
  }

  for (const action of Array.isArray(edgeActions) ? edgeActions : []) {
    const normalized = normalizeEdgeAction(action)
    merged.set(getEdgeActionKey(normalized), normalized)
  }

  return [...merged.values()]
}

export function normalizeEdgeAction(action: RawRecord | null | undefined) {
  const normalized = {
    enabled: Boolean(action?.enabled ?? false),
    triggerType: normalizeEdgeTriggerType(action?.triggerType),
    location: '',
    wheelDirection: '',
    mouseButton: normalizeEdgeMouseButton(action?.mouseButton),
    frictionCount: normalizeFrictionCount(action?.frictionCount),
    actionName: String(action?.actionName ?? '').trim(),
    actionId: String(action?.actionId ?? '').trim(),
    hintEnabled: normalizeOptionalBoolean(action?.hintEnabled),
    keysText: Array.isArray(action?.action?.keys)
      ? action.action.keys.join(' + ')
      : String(action?.keysText ?? '').trim(),
    actionType: normalizeEdgeActionType(action?.action?.type ?? action?.actionType),
    windowOperation: normalizeWindowOperation(action?.action?.operation ?? action?.windowOperation),
    volumeOperation: normalizeVolumeOperation(action?.action?.operation ?? action?.volumeOperation),
    brightnessOperation: normalizeBrightnessOperation(action?.action?.operation ?? action?.brightnessOperation),
    amount: normalizeAmount(action?.action?.amount ?? action?.amount),
    programPath: String(action?.action?.path ?? action?.programPath ?? '').trim(),
    programName: String(action?.action?.programName ?? action?.programName ?? '').trim(),
    programIcon: String(action?.action?.programIcon ?? action?.programIcon ?? '').trim(),
    programMissing: Boolean(action?.action?.programMissing ?? action?.programMissing ?? false),
    programArguments: normalizeProgramArguments(action?.action?.arguments ?? action?.programArguments),
    extensionId: String(action?.action?.extensionId ?? action?.extensionId ?? '').trim(),
    extensionActionId: String(action?.action?.extensionActionId ?? action?.extensionActionId ?? '').trim()
  }
  normalized.location = normalizeEdgeLocation(action?.location, normalized.triggerType)
  normalized.wheelDirection =
    normalized.triggerType === EDGE_TRIGGER_TYPES.wheel ? normalizeWheelDirection(action?.wheelDirection) : ''
  return normalized
}

function normalizeEdgeActionType(actionType: unknown): string {
  // 所有边缘操作都继承同一套动作类型，打开文件/程序不再按触发方式限制。
  return normalizeActionType(actionType)
}

export function normalizeEdgeMouseButton(button: unknown): string {
  const normalized = String(button ?? '')
    .trim()
    .toLowerCase()
  return Object.values(MOUSE_BUTTONS).includes(normalized) ? normalized : MOUSE_BUTTONS.left
}

export function normalizeEdgeActionInPlace(action: RawRecord): void {
  Object.assign(action, normalizeEdgeAction(action))
}

export function normalizeEdgeTriggerType(triggerType: unknown): string {
  const normalized = String(triggerType ?? '').toLowerCase()
  return Object.values(EDGE_TRIGGER_TYPES).includes(normalized) ? normalized : EDGE_TRIGGER_TYPES.corner
}

export function normalizeEdgeLocation(location: unknown, triggerType: unknown): string {
  const locations = triggerType === EDGE_TRIGGER_TYPES.corner ? EDGE_LOCATIONS.corner : EDGE_LOCATIONS.edge
  const normalized = String(location ?? '').trim()
  return locations.some(item => item.value === normalized) ? normalized : locations[0].value
}

export function normalizeWheelDirection(direction: unknown): string {
  return String(direction ?? '').toLowerCase() === WHEEL_DIRECTIONS.down ? WHEEL_DIRECTIONS.down : WHEEL_DIRECTIONS.up
}

export function getEdgeActionKey(action: {
  triggerType?: unknown
  location?: unknown
  wheelDirection?: unknown
  mouseButton?: unknown
}): string {
  const base = `${String(action.triggerType)}:${String(action.location)}:${String(action.wheelDirection || '')}`
  return action.triggerType === EDGE_TRIGGER_TYPES.click ? `${base}:${String(action.mouseButton || '')}` : base
}
