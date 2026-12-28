import {
  ACTION_TYPES,
  BRIGHTNESS_OPERATIONS,
  OPERATIONS,
  VOLUME_OPERATIONS,
  WINDOW_OPERATIONS
} from '@/constants/gestureEditorOptions'
import { normalizeAmount, type RawRecord } from './primitives'

export function normalizeActionType(actionType: unknown): string {
  const normalized = String(actionType ?? '').toLowerCase()
  return Object.values(ACTION_TYPES).includes(normalized) ? normalized : ACTION_TYPES.hotkey
}

export function normalizeWindowOperation(operation: unknown): string {
  const normalized = String(operation ?? '')
    .trim()
    .toLowerCase()
  return WINDOW_OPERATIONS.some(item => item.value === normalized) ? normalized : OPERATIONS.toggleMaximize
}

export function normalizeVolumeOperation(operation: unknown): string {
  const normalized = String(operation ?? '')
    .trim()
    .toLowerCase()
  return VOLUME_OPERATIONS.some(item => item.value === normalized) ? normalized : OPERATIONS.increase
}

export function normalizeBrightnessOperation(operation: unknown): string {
  const normalized = String(operation ?? '')
    .trim()
    .toLowerCase()
  return BRIGHTNESS_OPERATIONS.some(item => item.value === normalized) ? normalized : OPERATIONS.increase
}

export function normalizeProgramArguments(argumentsList: unknown): string[] {
  return (Array.isArray(argumentsList) ? argumentsList : [])
    .map(argument => String(argument ?? '').trim())
    .filter(Boolean)
}

/**
 * Normalises one reusable action from the host payload. The host sends the command fields flat
 * (`type` / `keys` / `operation` / ...) while older dumps may still nest them in `action`, so both
 * shapes are accepted.
 */
export function normalizeActionDefinition(action: RawRecord | null | undefined, fallbackId = '') {
  const command = action?.action ?? null
  return {
    id: String(action?.id ?? fallbackId ?? '').trim(),
    name: String(action?.name ?? '').trim(),
    actionType: normalizeActionType(command?.type ?? action?.type ?? action?.actionType),
    keysText: Array.isArray(command?.keys)
      ? command.keys.join(' + ')
      : Array.isArray(action?.keys)
        ? action.keys.join(' + ')
        : String(action?.keysText ?? '').trim(),
    windowOperation: normalizeWindowOperation(command?.operation ?? action?.operation ?? action?.windowOperation),
    volumeOperation: normalizeVolumeOperation(command?.operation ?? action?.operation ?? action?.volumeOperation),
    brightnessOperation: normalizeBrightnessOperation(
      command?.operation ?? action?.operation ?? action?.brightnessOperation
    ),
    amount: normalizeAmount(command?.amount ?? action?.amount),
    programPath: String(command?.path ?? action?.path ?? action?.programPath ?? '').trim(),
    programName: String(command?.programName ?? action?.programName ?? '').trim(),
    programIcon: String(command?.programIcon ?? action?.programIcon ?? '').trim(),
    programMissing: Boolean(command?.programMissing ?? action?.programMissing ?? false),
    programArguments: normalizeProgramArguments(command?.arguments ?? action?.arguments ?? action?.programArguments),
    extensionId: String(command?.extensionId ?? action?.extensionId ?? '').trim(),
    extensionActionId: String(command?.extensionActionId ?? action?.extensionActionId ?? '').trim()
  }
}

/**
 * Normalises the host action library and drops entries without an id. Duplicate ids keep the
 * first entry, matching the host normaliser.
 */
export function normalizeActions(actions: unknown) {
  const seen = new Set<string>()
  const result: ReturnType<typeof normalizeActionDefinition>[] = []
  for (const action of Array.isArray(actions) ? actions : []) {
    const normalized = normalizeActionDefinition(action)
    if (!normalized.id || seen.has(normalized.id)) {
      continue
    }

    seen.add(normalized.id)
    result.push(normalized)
  }

  return result
}
