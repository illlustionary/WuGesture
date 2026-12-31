import {
  buildActionKey,
  copyActionCommand,
  createActionFromCommand,
  createActionId,
  isActionCommandEmpty
} from '@/utils/gestureActionLibrary'
import { getDefaultActionName } from '@/utils/gestureEditorFormatters'

/**
 * Owns the reusable action library in the editor state and keeps every binding's inline command in
 * sync with the entry it references.
 *
 * @param {{
 *   state: any
 *   scheduleSaveRules: () => void
 *   saveRules?: (options?: { notifyPreview?: boolean }) => void
 * }} options
 */
export function useGestureActionLibrary({ state, scheduleSaveRules, saveRules }) {
  function listActions() {
    return state.actions
  }

  function getAction(actionId) {
    const id = String(actionId ?? '').trim()
    if (!id) {
      return null
    }

    return state.actions.find(action => action.id === id) ?? null
  }

  function getBindingReferences(actionId) {
    const id = String(actionId ?? '').trim()
    if (!id) {
      return { rules: [], edgeActions: [] }
    }

    return {
      rules: state.rules.filter(rule => rule.actionId === id),
      edgeActions: state.edgeActions.filter(action => action.actionId === id)
    }
  }

  function getUsageCount(actionId) {
    const { rules, edgeActions } = getBindingReferences(actionId)
    return rules.length + edgeActions.length
  }

  /**
   * Replaces the binding's inline command with the library entry so the flat fields shown by the
   * list, the dialog and the payload builder stay correct without a host round-trip.
   */
  function applyActionToBinding(binding, action) {
    if (!binding || !action) {
      return
    }

    binding.actionId = action.id
    copyActionCommand(action, binding)
  }

  function detachBinding(binding) {
    if (binding) {
      binding.actionId = ''
    }
  }

  function syncReferences(action) {
    if (!action) {
      return
    }

    const { rules, edgeActions } = getBindingReferences(action.id)
    for (const rule of rules) {
      copyActionCommand(action, rule)
    }

    for (const edgeAction of edgeActions) {
      copyActionCommand(action, edgeAction)
    }
  }

  function insertAction(action) {
    state.actions.push(action)
    return action
  }

  /**
   * Called when a rule/edge dialog is committed. An existing reference keeps the dialog's command
   * as the shared truth and mirrors it to every reference; a new command joins an identical library
   * entry or creates one, using the same "name + command" identity as the host normaliser.
   */
  function resolveActionForBinding(binding, name) {
    if (!binding) {
      return ''
    }

    const detached = Boolean(binding.actionDetached)
    binding.actionDetached = false

    // 清空命令视为“解除引用”，不要用空命令覆盖仍被其它位置共用的动作库条目。
    if (isActionCommandEmpty(binding)) {
      binding.actionId = ''
      return ''
    }

    const resolvedName =
      String(name ?? '').trim() || getDefaultActionName(binding, state.keyDisplayNames ?? {}, state.extensions ?? [])

    const referenced = getAction(binding.actionId)
    if (referenced && !detached) {
      copyActionCommand(binding, referenced)
      syncReferences(referenced)
      return referenced.id
    }

    const key = buildActionKey(binding, resolvedName)
    const existing = state.actions.find(action => buildActionKey(action, action.name) === key)
    if (existing) {
      copyActionCommand(existing, binding)
      applyActionToBinding(binding, existing)
      syncReferences(existing)
      return existing.id
    }

    const action = insertAction(createActionFromCommand(binding, resolvedName, createActionId(state.actions.length)))
    applyActionToBinding(binding, action)
    return action.id
  }

  function persistActionChange(options = {}) {
    if (options.immediate && typeof saveRules === 'function') {
      saveRules({ notifyPreview: false })
      return
    }

    scheduleSaveRules()
  }

  /**
   * Saves the action-library dialog. The binding names are never touched, only the command is
   * propagated to every reference.
   */
  function saveAction(draft, options = {}) {
    if (!draft) {
      return null
    }

    const name =
      String(draft.name ?? '').trim() ||
      getDefaultActionName(draft, state.keyDisplayNames ?? {}, state.extensions ?? [])
    draft.name = name
    let action = getAction(draft.id)
    if (action) {
      action.name = name
      copyActionCommand(draft, action)
    } else {
      action = insertAction(createActionFromCommand(draft, name, String(draft.id ?? '').trim() || createActionId()))
    }

    syncReferences(action)
    persistActionChange(options)
    return action
  }

  function removeAction(actionOrId) {
    const id = typeof actionOrId === 'string' ? actionOrId : actionOrId?.id
    const index = state.actions.findIndex(action => action.id === id)
    if (index < 0) {
      return false
    }

    if (getUsageCount(id) > 0) {
      return false
    }

    state.actions.splice(index, 1)
    scheduleSaveRules()
    return true
  }

  return {
    applyActionToBinding,
    detachBinding,
    getAction,
    getBindingReferences,
    getUsageCount,
    listActions,
    removeAction,
    resolveActionForBinding,
    saveAction,
    syncReferences
  }
}
