import { ACTION_TYPES, OPERATIONS } from '@/constants/gestureEditorOptions'
import {
  normalizeActionType,
  normalizeAmount,
  normalizeBrightnessOperation,
  normalizeVolumeOperation,
  normalizeWindowOperation,
  parseKeys,
  type RawRecord
} from './normalizers'

export interface ActionCommandDraft {
  id: string
  name: string
  actionType: string
  keysText: string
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

export const ACTION_ID_PREFIX = 'act_'

/**
 * Creates a stable-enough id for a locally created action. The host keeps ids supplied by the
 * editor, so this value is written to disk as-is.
 */
export function createActionId(seed = 0): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return `${ACTION_ID_PREFIX}${crypto.randomUUID().replaceAll('-', '').slice(0, 12)}`
  }

  return `${ACTION_ID_PREFIX}${Date.now().toString(16)}${seed.toString(16)}${Math.random().toString(16).slice(2, 8)}`
}

function readKeysText(source: RawRecord | null | undefined): string {
  if (Array.isArray(source?.keys)) {
    return source.keys.join(' + ')
  }

  return String(source?.keysText ?? '').trim()
}

function readOperation(source: RawRecord | null | undefined): unknown {
  return source?.operation ?? ''
}

/**
 * Copies the command part (type + payload) between flat editor models. Binding-specific fields
 * such as the display name, trigger and hint switch are intentionally left alone.
 */
export function copyActionCommand<T extends object>(
  source: RawRecord | null | undefined,
  target: T | null | undefined
): T | null | undefined {
  if (!source || !target) {
    return target
  }

  const destination = target as RawRecord
  const actionType = normalizeActionType(source.actionType ?? source.type)
  destination.actionType = actionType
  destination.keysText = readKeysText(source)
  destination.windowOperation = normalizeWindowOperation(source.windowOperation ?? readOperation(source))
  destination.volumeOperation = normalizeVolumeOperation(source.volumeOperation ?? readOperation(source))
  destination.brightnessOperation = normalizeBrightnessOperation(source.brightnessOperation ?? readOperation(source))
  destination.amount = normalizeAmount(source.amount)
  destination.programPath = String(source.programPath ?? source.path ?? '').trim()
  destination.programArguments = (
    Array.isArray(source.programArguments)
      ? source.programArguments
      : Array.isArray(source.arguments)
        ? source.arguments
        : []
  )
    .map((argument: unknown) => String(argument ?? '').trim())
    .filter(Boolean)
  destination.programName = String(source.programName ?? '').trim()
  destination.programIcon = String(source.programIcon ?? '').trim()
  destination.programMissing = Boolean(source.programMissing ?? false)
  if (actionType === ACTION_TYPES.extension) {
    destination.extensionId = String(source.extensionId ?? '').trim()
    destination.extensionActionId = String(source.extensionActionId ?? '').trim()
  } else {
    destination.extensionId = ''
    destination.extensionActionId = ''
  }
  return target
}

/**
 * A brand-new rule keeps the default hotkey command without any keys; such an empty command must
 * not create a library entry (the host skips it too).
 */
export function isActionCommandEmpty(binding: RawRecord | null | undefined): boolean {
  const actionType = normalizeActionType(binding?.actionType ?? binding?.type)
  if (actionType === ACTION_TYPES.hotkey) {
    return parseKeys(readKeysText(binding)).length === 0
  }

  if (actionType === ACTION_TYPES.program) {
    return String(binding?.programPath ?? binding?.path ?? '').trim().length === 0
  }

  if (actionType === ACTION_TYPES.extension) {
    return String(binding?.extensionId ?? '').trim().length === 0
  }

  return false
}

/**
 * Dedupe key for "same command under the same name", mirroring the host normaliser so the editor
 * and the host agree on when two bindings may share one library entry.
 */
export function buildActionKey(binding: RawRecord | null | undefined, name: unknown = ''): string {
  return [
    String(name ?? '').trim(),
    normalizeActionType(binding?.actionType ?? binding?.type),
    parseKeys(readKeysText(binding)).join(','),
    normalizeWindowOperation(binding?.windowOperation ?? readOperation(binding)),
    normalizeVolumeOperation(binding?.volumeOperation ?? readOperation(binding)),
    normalizeBrightnessOperation(binding?.brightnessOperation ?? readOperation(binding)),
    normalizeAmount(binding?.amount),
    String(binding?.programPath ?? binding?.path ?? '').trim(),
    (Array.isArray(binding?.programArguments)
      ? binding.programArguments
      : Array.isArray(binding?.arguments)
        ? binding.arguments
        : []
    )
      .map((argument: unknown) => String(argument ?? '').trim())
      .filter(Boolean)
      .join('\u001e'),
    String(binding?.extensionId ?? '').trim(),
    String(binding?.extensionActionId ?? '').trim()
  ].join('\u001f')
}

export function createActionFromCommand(
  binding: RawRecord | null | undefined,
  name: unknown,
  id?: string
): ActionCommandDraft {
  const action = { id: id ?? createActionId(), name: String(name ?? '').trim() } as ActionCommandDraft
  copyActionCommand(binding, action)
  return action
}

/**
 * Empty draft used by the action-library dialog and by the inline “new action” dialog opened from
 * a gesture or edge binding.
 */
export function createActionDraft(): ActionCommandDraft {
  return {
    id: '',
    name: '',
    actionType: ACTION_TYPES.hotkey,
    keysText: '',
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
