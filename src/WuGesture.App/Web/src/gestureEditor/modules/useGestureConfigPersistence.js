import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { normalizeBrightnessDiagnostics } from '@/utils/brightnessDiagnostics'
import {
  cloneUiSettings,
  createDefaultUiSettings,
  normalizeEdgeActionInPlace,
  normalizeUiSettings
} from '@/utils/normalizers'
import { buildConfigPayload, getWebDavSignature as createWebDavSignature } from '@/utils/gestureEditorPayloads'

export function useGestureConfigPersistence({
  getAutoSaveTimer,
  setAutoSaveTimer,
  state,
  initialized,
  setConfigResultMessage,
  setMessage,
  webView
}) {
  let pendingAutoSaveOptions = {}
  let preserveLocalEdgeActions = false
  let pendingWebDavTestSignature = ''

  function saveRules(options = {}) {
    if (getAutoSaveTimer()) {
      clearTimeout(getAutoSaveTimer())
      setAutoSaveTimer(0)
      pendingAutoSaveOptions = {}
    }

    const payload = getConfigPayload()

    if (payload.rules.length === 0) {
      setMessage('至少保留一条规则。', 'error')
      return
    }

    webView.post(
      {
        type: WEBVIEW_MESSAGE_TYPES.saveRules,
        ...payload
      },
      { notifyPreview: options.notifyPreview !== false }
    )
  }

  function scheduleSaveRules(options = {}) {
    if (!initialized.value) {
      return
    }

    if (!webView.isAvailable()) {
      return
    }

    pendingAutoSaveOptions = {
      ...pendingAutoSaveOptions,
      ...options
    }

    if (getAutoSaveTimer()) {
      clearTimeout(getAutoSaveTimer())
    }

    setAutoSaveTimer(
      window.setTimeout(() => {
        const options = pendingAutoSaveOptions
        setAutoSaveTimer(0)
        pendingAutoSaveOptions = {}
        saveRules(options)
      }, 250)
    )
  }

  function reloadRules() {
    preserveLocalEdgeActions = false
    webView.post({ type: WEBVIEW_MESSAGE_TYPES.reloadRules })
  }

  function resetRules() {
    preserveLocalEdgeActions = false
    webView.post({ type: WEBVIEW_MESSAGE_TYPES.resetRules })
  }

  function exportConfigToLocal() {
    const payload = getConfigPayload()
    if (payload.rules.length === 0) {
      setMessage('至少保留一条规则。', 'error')
      return
    }

    if (!webView.isAvailable()) {
      setMessage('浏览器预览不支持导出本地配置，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.exportConfig,
      ...payload
    })
  }

  function importConfigFromLocal() {
    if (!webView.isAvailable()) {
      setMessage('浏览器预览不支持导入本地配置，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    preserveLocalEdgeActions = false
    webView.post({ type: WEBVIEW_MESSAGE_TYPES.importConfig })
  }

  function getUiSettingsSnapshot() {
    return cloneUiSettings(state.uiSettings)
  }

  function saveUiSettings(nextSettings) {
    state.uiSettings = normalizeUiSettings(nextSettings)
    saveRules({ notifyPreview: false })
    // 加密密码只随本次保存发送给宿主，发送后立即清除，避免明文继续留在前端状态和后续负载里。
    if (state.uiSettings.webDav?.encryptionPassword) {
      state.uiSettings.webDav.encryptionPassword = ''
    }
  }

  function resetUiSettings() {
    state.uiSettings = createDefaultUiSettings()
    state.webDavOperation = ''
    state.webDavTestState = 'idle'
    state.webDavTestedSignature = ''
    pendingWebDavTestSignature = ''
    saveRules({ notifyPreview: false })
    setMessage('已恢复默认设置，手势和边缘操作未改变。', 'success')
  }

  function previewLevelOsd(kind) {
    if (!webView.isAvailable()) {
      setMessage('浏览器预览中无法显示系统 OSD。', 'error')
      return
    }

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.previewLevelOsd,
      kind
    })
  }

  function previewGestureHint() {
    if (!webView.isAvailable()) {
      setMessage('浏览器预览中无法显示系统手势提示。', 'error')
      return
    }

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.previewGestureHint
    })
  }

  function diagnoseBrightness() {
    if (state.brightnessDiagnosing) {
      return
    }

    if (!webView.isAvailable()) {
      state.brightnessDiagnostics = {
        ok: false,
        error: '浏览器预览中无法检测显示器亮度，请在 WuGesture 桌面应用中操作。',
        displays: []
      }
      return
    }

    state.brightnessDiagnosing = true
    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.diagnoseBrightness
    })
  }

  function handleBrightnessDiagnostic(message) {
    state.brightnessDiagnosing = false
    state.brightnessDiagnostics = normalizeBrightnessDiagnostics(message)
  }

  function startOverlayPositioning(target) {
    if (!webView.isAvailable()) {
      setMessage('浏览器预览中无法在屏幕上定位浮层。', 'error')
      return
    }

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.startOverlayPositioning,
      target
    })
  }

  function stopOverlayPositioning() {
    if (!webView.isAvailable()) {
      return
    }

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.stopOverlayPositioning
    })
  }

  function testWebDavConnection() {
    const payload = getConfigPayload()
    const signature = getWebDavSignature(payload.uiSettings.webDav)
    if (!payload.uiSettings.webDav.address) {
      setMessage('请先填写 WebDAV 地址，再测试连接。', 'error')
      return
    }

    if (!webView.isAvailable()) {
      setMessage('浏览器预览不支持测试 WebDAV 连接，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    state.webDavOperation = 'test'
    state.webDavTestState = 'idle'
    state.webDavTestedSignature = ''
    pendingWebDavTestSignature = signature
    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.webDavTest,
      ...payload
    })
  }

  function saveConfigToWebDav() {
    if (state.webDavOperation) {
      return
    }

    const payload = getConfigPayload()
    if (payload.rules.length === 0) {
      setMessage('至少保留一条规则。', 'error')
      return
    }

    if (!String(payload.uiSettings.webDav?.address ?? '').trim()) {
      setMessage('请先填写 WebDAV 地址。', 'error')
      return
    }

    if (!webView.isAvailable()) {
      setMessage('浏览器预览不支持备份到 WebDAV，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    state.webDavOperation = 'save'
    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.webDavSave,
      ...payload
    })
  }

  function restoreConfigFromWebDav() {
    if (state.webDavOperation) {
      return
    }

    const payload = getConfigPayload()
    if (!String(payload.uiSettings.webDav?.address ?? '').trim()) {
      setMessage('请先填写 WebDAV 地址。', 'error')
      return
    }

    if (!webView.isAvailable()) {
      setMessage('浏览器预览不支持从 WebDAV 恢复配置，请在 WuGesture 桌面应用中操作。', 'error')
      return
    }

    state.webDavOperation = 'restore'
    preserveLocalEdgeActions = false
    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.webDavRestore,
      ...payload
    })
  }

  function updateEdgeAction(action, patch = {}, options = {}) {
    if (!action) {
      return
    }

    // 边缘动作只在弹窗关闭时提交一次，属于离散操作。这里直接保存，避免用户紧接着
    // 隐藏窗口（会释放 WebView2）时，250ms 防抖还没触发就丢掉这次修改。
    preserveLocalEdgeActions = true
    Object.assign(action, patch)
    normalizeEdgeActionInPlace(action)

    if (!webView.isAvailable()) {
      return
    }

    saveRules(options)
  }

  function handleConfigResult(message) {
    // 保存成功后不再用计时器解除本地边缘动作保护：宿主可能在稍后才把启动时的
    // rules 快照送到前端，如果此时已经解除保护，旧快照会把刚保存的边缘动作覆盖回
    // 默认值。只有 reload/reset/import/WebDAV 恢复这些明确替换配置的入口才会解除。
    setConfigResultMessage(message.message, message.success, message.operation !== 'save')
  }

  function handleWebDavResult(message) {
    if (message.operation === 'test') {
      if (message.success) {
        state.webDavTestedSignature = pendingWebDavTestSignature
        state.webDavTestState = 'success'
      } else {
        state.webDavTestedSignature = ''
        state.webDavTestState = 'error'
      }
      pendingWebDavTestSignature = ''
    }

    state.webDavOperation = ''
    setMessage(message.message, message.success ? 'success' : 'error')
  }

  function shouldPreserveLocalEdgeActions() {
    return preserveLocalEdgeActions
  }

  function getConfigPayload() {
    return buildConfigPayload(state)
  }

  function isWebDavTested(settings = state.uiSettings.webDav) {
    const signature = getWebDavSignature(settings)
    return Boolean(signature && signature === state.webDavTestedSignature)
  }

  function getWebDavSignature(settings = state.uiSettings.webDav) {
    return createWebDavSignature(settings)
  }

  return {
    exportConfigToLocal,
    getUiSettingsSnapshot,
    getWebDavSignature,
    handleConfigResult,
    handleWebDavResult,
    handleBrightnessDiagnostic,
    importConfigFromLocal,
    isWebDavTested,
    reloadRules,
    resetRules,
    resetUiSettings,
    diagnoseBrightness,
    previewLevelOsd,
    previewGestureHint,
    startOverlayPositioning,
    stopOverlayPositioning,
    restoreConfigFromWebDav,
    saveConfigToWebDav,
    saveRules,
    saveUiSettings,
    scheduleSaveRules,
    shouldPreserveLocalEdgeActions,
    testWebDavConnection,
    updateEdgeAction
  }
}
