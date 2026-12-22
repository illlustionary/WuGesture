import { ACTION_TYPES, OPERATIONS } from '@/constants/gestureEditorOptions'
import {
  normalizeActionType,
  normalizeAmount,
  normalizeBrightnessOperation,
  normalizeVolumeOperation,
  normalizeWindowOperation,
  parseKeys
} from './gestureEditorNormalizers'

export const ACTION_ID_PREFIX = 'act_'

/**
 * Creates a stable-enough id for a locally created action. The host keeps ids supplied by the
 * editor, so this value is written to disk as-is.
 */
export function createActionId(seed = 0) {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return `${ACTION_ID_PREFIX}${crypto.randomUUID().replaceAll('-', '').slice(0, 12)}`
  }

  return `${ACTION_ID_PREFIX}${Date.now().toString(16)}${seed.toString(16)}${Math.random().toString(16).slice(2, 8)}`
}

function readKeysText(source) {
  if (Array.isArray(source?.keys)) {
    return source.keys.join(' + ')
  }

  return String(source?.keysText ?? '').trim()
}

function readOperation(source) {
  return source?.operation ?? ''
}

/**
 * Copies the command part (type + payload) between flat editor models. Binding-specific fields
 * such as the display name, trigger and hint switch are intentionally left alone.
 */
export function copyActionCommand(source, target) {
  if (!source || !target) {
    return target
  }

  const actionType = normalizeActionType(source.actionType ?? source.type)
  target.actionType = actionType
  target.keysText = readKeysText(source)
  target.windowOperation = normalizeWindowOperation(source.windowOperation ?? readOperation(source))
  target.volumeOperation = normalizeVolumeOperation(source.volumeOperation ?? readOperation(source))
  target.brightnessOperation = normalizeBrightnessOperation(source.brightnessOperation ?? readOperation(source))
  target.amount = normalizeAmount(source.amount)
  target.programPath = String(source.programPath ?? source.path ?? '').trim()
  target.programArguments = (
    Array.isArray(source.programArguments)
      ? source.programArguments
      : Array.isArray(source.arguments)
        ? source.arguments
        : []
  )
    .map(argument => String(argument ?? '').trim())
    .filter(Boolean)
  target.programName = String(source.programName ?? '').trim()
  target.programIcon = String(source.programIcon ?? '').trim()
  target.programMissing = Boolean(source.programMissing ?? false)
  if (actionType === ACTION_TYPES.extension) {
    target.extensionId = String(source.extensionId ?? '').trim()
    target.extensionActionId = String(source.extensionActionId ?? '').trim()
  } else {
    target.extensionId = ''
    target.extensionActionId = ''
  }
  return target
}

/**
 * A brand-new rule keeps the default hotkey command without any keys; such an empty command must
 * not create a library entry (the host skips it too).
 */
export function isActionCommandEmpty(binding) {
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
export function buildActionKey(binding, name = '') {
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
      .map(argument => String(argument ?? '').trim())
      .filter(Boolean)
      .join('\u001e'),
    String(binding?.extensionId ?? '').trim(),
    String(binding?.extensionActionId ?? '').trim()
  ].join('\u001f')
}

export function createActionFromCommand(binding, name, id) {
  const action = { id: id ?? createActionId(), name: String(name ?? '').trim() }
  copyActionCommand(binding, action)
  return action
}

/**
 * Empty draft used by the action-library dialog and by the inline “new action” dialog opened from
 * a gesture or edge binding.
 */
export function createActionDraft() {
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
