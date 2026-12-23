import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import {
  EXTENSION_ACTION_TIMEOUT_MS,
  EXTENSION_CATALOG_TIMEOUT_MS,
  EXTENSION_OPERATION_TIMEOUT_MS,
  EXTENSION_RELOAD_TIMEOUT_MS,
  EXTENSION_TOGGLE_TIMEOUT_MS,
  findCatalogEntry,
  findExtension,
  formatExtensionActionResultMessage,
  formatExtensionOperationResultMessage,
  getExtensionUnavailableReason,
  isExtensionInstalled,
  isExtensionUpdateAvailable,
  normalizeExtensionCatalogPayload,
  normalizeExtensionsPayload,
  type ExtensionActionResult,
  type ExtensionActionResultView,
  type ExtensionCatalogEntry,
  type ExtensionOperation,
  type ExtensionOperationResult,
  type ExtensionOperationResultView,
  type ExtensionSnapshot
} from '@/utils/extensions'

export const BROWSER_PREVIEW_CATALOG_ERROR = '浏览器预览中无法获取插件索引，请在 WuGesture 桌面应用中浏览插件。'

export interface PendingExtensionAction {
  extensionId: string
  actionId: string
  startedAt: number
}

export interface PendingExtensionToggle {
  extensionId: string
  enabled: boolean
}

export interface PendingExtensionOperation {
  extensionId: string
  operation: ExtensionOperation
}

export interface ExtensionsModuleState {
  extensions: ExtensionSnapshot[]
  extensionsDirectory: string
  extensionsLoaded: boolean
  pendingExtensionAction: PendingExtensionAction | null
  pendingExtensionToggle: PendingExtensionToggle | null
  extensionActionResult: ExtensionActionResultView | null
  extensionCatalog: ExtensionCatalogEntry[]
  extensionCatalogLoaded: boolean
  extensionCatalogLoading: boolean
  extensionCatalogError: string | null
  pendingExtensionOperation: PendingExtensionOperation | null
  extensionOperationResult: ExtensionOperationResultView | null
  /** 重载扩展请求进行中（等待 extension-operation-result，operation === 'reload'）。 */
  pendingExtensionReload: boolean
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

function asRecord(value: unknown): Record<string, unknown> {
  return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : {}
}

function readErrorMessage(value: unknown): string | null {
  return typeof value === 'string' && value.trim() ? value.trim() : null
}

/**
 * 扩展消息与动作封装：维护扩展列表/目录、启用开关的等待态、手动执行动作的等待态与 15 秒超时兜底；
 * 同时承接插件索引（catalog）请求与安装/卸载操作（60 秒超时兜底）。
 * 状态写入共享的 editorState，扩展页、动作选择器与动作库通过 store 读取同一份数据。
 */
export function useGestureExtensions({ state, webView, setMessage }: GestureExtensionsOptions) {
  let actionTimeout: ReturnType<typeof setTimeout> | null = null
  let toggleTimeout: ReturnType<typeof setTimeout> | null = null
  let catalogTimeout: ReturnType<typeof setTimeout> | null = null
  let catalogRequestSeq = 0
  let operationTimeout: ReturnType<typeof setTimeout> | null = null
  let reloadTimeout: ReturnType<typeof setTimeout> | null = null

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

  function clearCatalogTimeout() {
    if (catalogTimeout !== null) {
      clearTimeout(catalogTimeout)
      catalogTimeout = null
    }
  }

  function clearOperationTimeout() {
    if (operationTimeout !== null) {
      clearTimeout(operationTimeout)
      operationTimeout = null
    }
  }

  function clearReloadTimeout() {
    if (reloadTimeout !== null) {
      clearTimeout(reloadTimeout)
      reloadTimeout = null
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

    if (state.pendingExtensionReload) {
      return
    }

    state.extensionOperationResult = null
    state.pendingExtensionReload = true
    clearReloadTimeout()
    reloadTimeout = setTimeout(() => {
      if (!state.pendingExtensionReload) {
        return
      }

      clearReloadTimeout()
      state.pendingExtensionReload = false
      publishOperationResult({
        extensionId: '',
        operation: 'reload',
        success: false,
        error: '重载扩展超时，请稍后重试。',
        timedOut: true
      })
    }, EXTENSION_RELOAD_TIMEOUT_MS)

    webView.post({ type: WEBVIEW_MESSAGE_TYPES.reloadExtensions })
  }

  function openExtensionsFolder(extensionId?: string) {
    if (!webView.isAvailable()) {
      return
    }

    const id = String(extensionId ?? '').trim()
    if (id) {
      webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.openExtensionsFolder, extensionId: id })
      return
    }

    webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.openExtensionsFolder })
  }

  function requestExtensionCatalog() {
    if (!webView.isAvailable()) {
      catalogRequestSeq += 1
      clearCatalogTimeout()
      state.extensionCatalog = []
      state.extensionCatalogLoaded = true
      state.extensionCatalogLoading = false
      state.extensionCatalogError = BROWSER_PREVIEW_CATALOG_ERROR
      return
    }

    const requestId = ++catalogRequestSeq
    clearCatalogTimeout()
    state.extensionCatalogError = null
    state.extensionCatalogLoading = true
    catalogTimeout = setTimeout(() => {
      if (requestId !== catalogRequestSeq) {
        return
      }

      clearCatalogTimeout()
      state.extensionCatalogLoading = false
      state.extensionCatalogLoaded = true
      state.extensionCatalogError = '获取插件索引超时，请稍后重试。'
    }, EXTENSION_CATALOG_TIMEOUT_MS)

    webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.getExtensionCatalog })
  }

  function handleExtensionCatalogMessage(message: unknown) {
    const payload = normalizeExtensionCatalogPayload(message)
    catalogRequestSeq += 1
    clearCatalogTimeout()
    state.extensionCatalog = payload.entries
    state.extensionCatalogError = payload.error
    state.extensionCatalogLoaded = true
    state.extensionCatalogLoading = false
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
    // 安装/卸载操作以 extension-operation-result 为准，不在这里清除挂起状态。
    clearPendingToggle()
  }

  function publishActionResult(result: ExtensionActionResult) {
    const message = formatExtensionActionResultMessage(result, state.extensions)
    state.extensionActionResult = { ...result, message }
    setMessage(message, result.success ? 'success' : 'error')
  }

  function handleExtensionActionResult(message: unknown) {
    const record = asRecord(message)
    const extensionId = String(record.extensionId ?? '').trim()
    const actionId = String(record.actionId ?? '').trim()
    const pending = state.pendingExtensionAction
    if (!pending || pending.extensionId !== extensionId || pending.actionId !== actionId) {
      return
    }

    clearActionTimeout()
    state.pendingExtensionAction = null
    const error = readErrorMessage(record.error)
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

  function publishOperationResult(result: ExtensionOperationResult) {
    const message = formatExtensionOperationResultMessage(result, state.extensions, state.extensionCatalog)
    state.extensionOperationResult = { ...result, message }
    setMessage(message, result.success ? 'success' : 'error')
  }

  function startExtensionOperation(
    operation: ExtensionOperation,
    extensionId: string,
    payload: Record<string, unknown>
  ) {
    state.extensionOperationResult = null
    state.pendingExtensionOperation = { extensionId, operation }
    clearOperationTimeout()
    operationTimeout = setTimeout(() => {
      const pending = state.pendingExtensionOperation
      if (
        !pending ||
        pending.operation !== operation ||
        pending.extensionId.toLowerCase() !== extensionId.toLowerCase()
      ) {
        return
      }

      clearOperationTimeout()
      state.pendingExtensionOperation = null
      publishOperationResult({
        extensionId,
        operation,
        success: false,
        error: '未收到宿主响应。',
        timedOut: true
      })
    }, EXTENSION_OPERATION_TIMEOUT_MS)

    webView.post(payload)
  }

  function installExtension(extensionId: string) {
    const id = String(extensionId ?? '').trim()
    if (!id || state.pendingExtensionOperation) {
      return
    }

    if (!webView.isAvailable()) {
      publishOperationResult({
        extensionId: id,
        operation: 'install',
        success: false,
        error: '浏览器预览中无法安装扩展，请在 WuGesture 桌面应用中操作。'
      })
      return
    }

    const catalogEntry = findCatalogEntry(state.extensionCatalog, id)
    if (!catalogEntry) {
      publishOperationResult({
        extensionId: id,
        operation: 'install',
        success: false,
        error: '插件索引中未找到该扩展，请刷新索引后重试。'
      })
      return
    }

    if (isExtensionInstalled(state.extensions, id)) {
      publishOperationResult({
        extensionId: id,
        operation: 'install',
        success: false,
        error: '该扩展已安装。'
      })
      return
    }

    startExtensionOperation('install', id, {
      type: WEBVIEW_MESSAGE_TYPES.installExtension,
      extensionId: id
    })
  }

  function uninstallExtension(extensionId: string) {
    const id = String(extensionId ?? '').trim()
    if (!id || state.pendingExtensionOperation) {
      return
    }

    if (!webView.isAvailable()) {
      publishOperationResult({
        extensionId: id,
        operation: 'uninstall',
        success: false,
        error: '浏览器预览中无法卸载扩展，请在 WuGesture 桌面应用中操作。'
      })
      return
    }

    if (!findExtension(state.extensions, id)) {
      publishOperationResult({
        extensionId: id,
        operation: 'uninstall',
        success: false,
        error: '未找到该扩展，可能已被卸载。'
      })
      return
    }

    startExtensionOperation('uninstall', id, {
      type: WEBVIEW_MESSAGE_TYPES.uninstallExtension,
      extensionId: id,
      confirmed: true
    })
  }

  function updateExtension(extensionId: string) {
    const id = String(extensionId ?? '').trim()
    if (!id || state.pendingExtensionOperation) {
      return
    }

    if (!webView.isAvailable()) {
      publishOperationResult({
        extensionId: id,
        operation: 'update',
        success: false,
        error: '浏览器预览中无法更新扩展，请在 WuGesture 桌面应用中操作。'
      })
      return
    }

    const extension = findExtension(state.extensions, id)
    if (!extension) {
      publishOperationResult({
        extensionId: id,
        operation: 'update',
        success: false,
        error: '未找到该扩展，可能已被卸载。'
      })
      return
    }

    const catalogEntry = findCatalogEntry(state.extensionCatalog, id)
    if (!catalogEntry) {
      publishOperationResult({
        extensionId: id,
        operation: 'update',
        success: false,
        error: '插件索引中未找到该扩展，请刷新索引后重试。'
      })
      return
    }

    if (!isExtensionUpdateAvailable(extension, catalogEntry)) {
      publishOperationResult({
        extensionId: id,
        operation: 'update',
        success: false,
        error: '当前已是最新版本，无需更新。'
      })
      return
    }

    startExtensionOperation('update', id, {
      type: WEBVIEW_MESSAGE_TYPES.updateExtension,
      extensionId: id
    })
  }

  function handleExtensionOperationResult(message: unknown) {
    const record = asRecord(message)
    const rawOperation = String(record.operation ?? '')
      .trim()
      .toLowerCase()
    if (rawOperation === 'reload') {
      handleExtensionReloadResult(record)
      return
    }

    if (rawOperation !== 'install' && rawOperation !== 'uninstall' && rawOperation !== 'update') {
      return
    }

    const operation: ExtensionOperation = rawOperation
    const extensionId = String(record.extensionId ?? '').trim()
    const pending = state.pendingExtensionOperation
    if (!extensionId || !pending) {
      return
    }

    if (pending.operation !== operation || pending.extensionId.toLowerCase() !== extensionId.toLowerCase()) {
      return
    }

    clearOperationTimeout()
    state.pendingExtensionOperation = null
    publishOperationResult({
      extensionId: pending.extensionId,
      operation,
      success: Boolean(record.success),
      error: readErrorMessage(record.error)
    })
  }

  /**
   * 重载结果不要求 extensionId 与挂起的安装/卸载操作：宿主完成重载后单独发送
   * `{ operation: 'reload', extensionId: '', success, error, changed? }`。
   * 即使 extensions 列表先到（或安装/卸载仍在进行），也按重载自身的结果提示。
   */
  function handleExtensionReloadResult(record: Record<string, unknown>) {
    clearReloadTimeout()
    state.pendingExtensionReload = false
    const success = Boolean(record.success)
    const changed = typeof record.changed === 'boolean' ? record.changed : undefined
    publishOperationResult({
      extensionId: '',
      operation: 'reload',
      success,
      error: readErrorMessage(record.error),
      changed: success ? changed : undefined
    })
  }

  function clearExtensionOperationResult() {
    state.extensionOperationResult = null
  }

  function handleExtensionConfigResult(message: unknown) {
    const record = asRecord(message)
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
    clearExtensionActionResult,
    requestExtensionCatalog,
    handleExtensionCatalogMessage,
    installExtension,
    uninstallExtension,
    updateExtension,
    handleExtensionOperationResult,
    clearExtensionOperationResult
  }
}
