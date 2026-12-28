import { useAppToast } from '@/composables/useAppToast'

export function useGestureEditorNotifications({ state }) {
  const { show: showAppToast } = useAppToast()

  function show(message, stateName = 'idle', options = {}) {
    state.configMessage = message
    state.configMessageState = stateName
    if (options.notify !== false) {
      showToast(message, stateName)
    }
  }

  function showConfigResult(message, success, notifySuccess) {
    const stateName = success ? 'success' : 'error'
    state.configMessage = message
    state.configMessageState = stateName
    if (!success || notifySuccess) {
      showToast(message, stateName)
      return
    }
  }

  function showToast(message, stateName = 'idle') {
    showAppToast(message, stateName)
  }

  return {
    show,
    showConfigResult,
    showToast
  }
}
