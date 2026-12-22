import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import {
  EXTENSION_ACTION_TIMEOUT_MS,
  EXTENSION_TOGGLE_TIMEOUT_MS,
  formatExtensionActionResultMessage,
  getExtensionUnavailableReason,
  normalizeExtensionsPayload,
  type ExtensionActionResult,
  type ExtensionActionResultView,
  type ExtensionSnapshot
} from '@/utils/extensions'

export interface PendingExtensionAction {
  extensionId: string
  actionId: string
  startedAt: number
}

export interface PendingExtensionToggle {
  extensionId: string
  enabled: boolean
}

export interface ExtensionsModuleState {
  extensions: ExtensionSnapshot[]
  extensionsDirectory: string
  extensionsLoaded: boolean
  pendingExtensionAction: PendingExtensionAction | null
  pendingExtensionToggle: PendingExtensionToggle | null
  extensionActionResult: ExtensionActionResultView | null
}

export interface ExtensionsWebViewBridge {
  isAvailable: () => boolean
  post: (message: Record<string, unknown>) => void
  postSilent: (message: Record<string, unknown>) => void
}

export interface GestureExtensionsOptions {
  state: ExtensionsModuleState
  webView: ExtensionsWebViewBridge
  setMessage: (message: string, stateName?: string) => void
}

/**
 * 扩展消息与动作封装：维护扩展列表/目录、启用开关的等待态、手动执行动作的等待态与 15 秒超时兜底。
 * 状态写入共享的 editorState，扩展页、动作选择器与动作库通过 store 读取同一份数据。
 */
export function useGestureExtensions({ state, webView, setMessage }: GestureExtensionsOptions) {
  let actionTimeout: ReturnType<typeof setTimeout> | null = null
  let toggleTimeout: ReturnType<typeof setTimeout> | null = null

  function clearActionTimeout() {
    if (actionTimeout !== null) {
      clearTimeout(actionTimeout)
      actionTimeout = null
    }
  }

  function clearToggleTimeout() {
    if (toggleTimeout !== null) {
      clearTimeout(toggleTimeout)
      toggleTimeout = null
    }
  }

  function requestExtensions() {
    if (!webView.isAvailable()) {
      state.extensions = []
      state.extensionsDirectory = ''
      state.extensionsLoaded = true
      return
    }

    webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.getExtensions })
  }

  function reloadExtensions() {
    if (!webView.isAvailable()) {
      setMessage('浏览器预览中无法重载扩展，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    webView.post({ type: WEBVIEW_MESSAGE_TYPES.reloadExtensions })
  }

  function openExtensionsFolder() {
    if (!webView.isAvailable()) {
      return
    }

    webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.openExtensionsFolder })
  }

  function clearPendingToggle() {
    clearToggleTimeout()
    state.pendingExtensionToggle = null
  }

  function setExtensionEnabled(extensionId: string, enabled: boolean) {
    const id = String(extensionId ?? '').trim()
    if (!id) {
      return
    }

    if (!webView.isAvailable()) {
      setMessage('浏览器预览中无法切换扩展启用状态，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    if (state.pendingExtensionToggle) {
      return
    }

    const targetEnabled = Boolean(enabled)
    state.pendingExtensionToggle = { extensionId: id, enabled: targetEnabled }
    clearToggleTimeout()
    toggleTimeout = setTimeout(() => {
      const pending = state.pendingExtensionToggle
      if (!pending || pending.extensionId !== id || pending.enabled !== targetEnabled) {
        return
      }

      clearPendingToggle()
      setMessage('切换扩展启用状态超时，请稍后重试。', 'error')
    }, EXTENSION_TOGGLE_TIMEOUT_MS)

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.setExtensionEnabled,
      extensionId: id,
      enabled: targetEnabled
    })
  }

  function handleExtensionsMessage(message: unknown) {
    const payload = normalizeExtensionsPayload(message)
    state.extensions = payload.extensions
    state.extensionsDirectory = payload.extensionsDirectory
    state.extensionsLoaded = true
    // 宿主在启用/禁用/重载后都会推送最新列表，收到列表即代表挂起的开关请求已处理完毕。
    clearPendingToggle()
  }

  function publishActionResult(result: ExtensionActionResult) {
    const message = formatExtensionActionResultMessage(result, state.extensions)
    state.extensionActionResult = { ...result, message }
    setMessage(message, result.success ? 'success' : 'error')
  }

  function handleExtensionActionResult(message: unknown) {
    const record =
      message && typeof message === 'object' && !Array.isArray(message) ? (message as Record<string, unknown>) : {}
    const extensionId = String(record.extensionId ?? '').trim()
    const actionId = String(record.actionId ?? '').trim()
    const pending = state.pendingExtensionAction
    if (!pending || pending.extensionId !== extensionId || pending.actionId !== actionId) {
      return
    }

    clearActionTimeout()
    state.pendingExtensionAction = null
    const error = typeof record.error === 'string' && record.error.trim() ? record.error.trim() : null
    publishActionResult({
      extensionId,
      actionId,
      success: Boolean(record.success),
      error
    })
  }

  function invokeExtensionAction(extensionId: string, actionId: string) {
    const extId = String(extensionId ?? '').trim()
    const actId = String(actionId ?? '').trim()
    if (!extId || !actId) {
      return
    }

    if (state.pendingExtensionAction) {
      return
    }

    const extension = state.extensions.find(item => item.id === extId) ?? null
    const reason = extension ? getExtensionUnavailableReason(extension) : '未找到扩展。'
    if (!extension || reason) {
      publishActionResult({
        extensionId: extId,
        actionId: actId,
        success: false,
        error: reason || '扩展当前不可用。'
      })
      return
    }

    if (!webView.isAvailable()) {
      setMessage('浏览器预览中无法执行扩展动作，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    state.extensionActionResult = null
    state.pendingExtensionAction = {
      extensionId: extId,
      actionId: actId,
      startedAt: Date.now()
    }
    clearActionTimeout()
    actionTimeout = setTimeout(() => {
      const pending = state.pendingExtensionAction
      if (!pending || pending.extensionId !== extId || pending.actionId !== actId) {
        return
      }

      clearActionTimeout()
      state.pendingExtensionAction = null
      publishActionResult({
        extensionId: extId,
        actionId: actId,
        success: false,
        error: '执行超时，未收到宿主响应。',
        timedOut: true
      })
    }, EXTENSION_ACTION_TIMEOUT_MS)

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.invokeExtensionAction,
      extensionId: extId,
      actionId: actId
    })
  }

  function handleExtensionConfigResult(message: unknown) {
    const record =
      message && typeof message === 'object' && !Array.isArray(message) ? (message as Record<string, unknown>) : {}
    if (record.operation !== 'extension-toggle') {
      return
    }

    clearPendingToggle()
  }

  function clearExtensionActionResult() {
    state.extensionActionResult = null
  }

  return {
    requestExtensions,
    reloadExtensions,
    openExtensionsFolder,
    setExtensionEnabled,
    invokeExtensionAction,
    handleExtensionsMessage,
    handleExtensionActionResult,
    handleExtensionConfigResult,
    clearExtensionActionResult
  }
}
