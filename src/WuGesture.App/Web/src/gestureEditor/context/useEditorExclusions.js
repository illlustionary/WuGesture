import {
  isSameApplicationIdentity,
  normalizeExcludedApplication,
  normalizeExcludedApplications
} from '@/utils/gestureEditorNormalizers'

export function useEditorExclusions({ state, saveRules, setMessage, removeAction }) {
  function addExcludedApplication(message) {
    const exclusion = normalizeExcludedApplication(message)
    if (!exclusion.name && !exclusion.path) {
      return
    }

    const excludedApplications = state.uiSettings.appBehavior.excludedApplications
    const existing = excludedApplications.find(item => isSameApplicationIdentity(item, exclusion))
    if (existing) {
      existing.name = exclusion.name || existing.name
      existing.displayName = exclusion.displayName || existing.displayName
      existing.path = exclusion.path || existing.path
      existing.icon = exclusion.icon || existing.icon || ''
    } else {
      excludedApplications.push(exclusion)
    }

    saveRules({ notifyPreview: false })
    setMessage('已添加排除项。', 'success')
  }

  function updateExcludedApplication(application, patch = {}) {
    if (!application) {
      return
    }

    Object.assign(application, patch)
    const normalized = normalizeExcludedApplications(state.uiSettings.appBehavior.excludedApplications)
    state.uiSettings.appBehavior.excludedApplications = normalized
    saveRules({ notifyPreview: false })
  }

  function removeExcludedApplication(index) {
    if (index < 0 || index >= state.uiSettings.appBehavior.excludedApplications.length) {
      return
    }

    state.uiSettings.appBehavior.excludedApplications.splice(index, 1)
    saveRules({ notifyPreview: false })
    setMessage('已删除排除项。', 'success')
  }

  function confirmPendingActionRemoval() {
    const pending = state.pendingActionRemoval
    state.pendingActionRemoval = null

    if (!pending) {
      return
    }

    if (removeAction(pending.actionId)) {
      setMessage('已从动作库删除动作。', 'success')
      return
    }

    setMessage('动作仍被其它位置引用，已保留。', 'error')
  }

  function dismissPendingActionRemoval() {
    state.pendingActionRemoval = null
  }

  return {
    addExcludedApplication,
    confirmPendingActionRemoval,
    dismissPendingActionRemoval,
    removeExcludedApplication,
    updateExcludedApplication
  }
}
