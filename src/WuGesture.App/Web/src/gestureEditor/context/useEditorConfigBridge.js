import { SCOPE_KINDS, WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { PREVIEW_APPLICATIONS, PREVIEW_RULES } from '@/constants/gestureEditorBrowserPreviewData'
import {
  applyOverlayPositionOffsets,
  clampOverlayOffset,
  normalizeOverlayPositionTarget,
  normalizeActions,
  normalizeEdgeActions,
  normalizeUiSettings
} from '@/utils/gestureEditorNormalizers'
import { formatActionFailureMessage } from '@/utils/gestureEditorRuntimeMessages'
import { toViewApplication } from '@/utils/gestureEditorViewModels'

export function useEditorConfigBridge({
  state,
  initialized,
  webView,
  notifications,
  shouldShowActionFailure,
  getRuleIdentity,
  toViewRule,
  ensureSelection,
  shouldPreserveLocalEdgeActions,
  handleConfigResult,
  handleWebDavResult,
  handleBrightnessDiagnostic,
  addSelectedApplication,
  applyRecordedGesture,
  applyRecordedHotkey,
  handleUpdateMessage,
  requestExtensions,
  handleExtensionsMessage,
  handleExtensionActionResult,
  handleExtensionConfigResult,
  handleExtensionCatalogMessage,
  handleExtensionOperationResult
}) {
  function initialize() {
    if (initialized.value) {
      return
    }

    initialized.value = true

    if (!webView.isAvailable()) {
      state.statusText = '浏览器预览'
      state.statusState = 'idle'
      state.configPath = '内置默认规则'
      replaceConfig(PREVIEW_RULES, PREVIEW_APPLICATIONS, [], DEFAULT_UI_SETTINGS, [], [])
      // 浏览器预览没有宿主，预览数据就是最终配置；标记为已加载，主题/引导等依赖它的逻辑才有机会执行。
      state.hostConfigLoaded = true
      return
    }

    webView.addMessageListener(event => {
      handleMessage(event.data)
    })
    webView.postSilent(WEBVIEW_MESSAGE_TYPES.getStatus)
    requestExtensions?.()
  }

  function handleMessage(message) {
    if (message.type === WEBVIEW_MESSAGE_TYPES.status) {
      state.isPortable = Boolean(message.isPortable)
      state.isWindowMaximized = Boolean(message.windowMaximized)
      state.dataDirectory = typeof message.dataDirectory === 'string' ? message.dataDirectory : ''
      if (message.status === 'running') {
        state.statusText = '运行中'
        state.statusState = 'running'
      } else if (message.status === 'paused') {
        state.statusText = '已暂停'
        state.statusState = 'paused'
      } else {
        state.statusText = message.status
        state.statusState = 'idle'
      }
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.windowState) {
      state.isWindowMaximized = Boolean(message.maximized)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.rules) {
      state.appVersion = message.appVersion ?? 'v0.0.0'
      state.configPath = message.configPath
      state.keyDisplayNames = message.keyDisplayNames ?? {}
      replaceConfig(
        message.rules ?? [],
        message.applications ?? [],
        message.categories ?? [],
        message.uiSettings ?? DEFAULT_UI_SETTINGS,
        message.edgeActions ?? [],
        message.actions ?? [],
        { preserveEdgeActions: shouldPreserveLocalEdgeActions() }
      )
      state.hostConfigLoaded = true
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.extensions) {
      handleExtensionsMessage?.(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.extensionActionResult) {
      handleExtensionActionResult?.(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.extensionCatalog) {
      handleExtensionCatalogMessage?.(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.extensionOperationResult) {
      handleExtensionOperationResult?.(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.configResult) {
      handleExtensionConfigResult?.(message)
      handleConfigResult(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.webDavResult) {
      handleWebDavResult(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.overlayPositioning) {
      applyOverlayPositioning(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.brightnessDiagnostic) {
      handleBrightnessDiagnostic(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.applicationSelected) {
      addSelectedApplication(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.gestureRecorded) {
      applyRecordedGesture(message)
      return
    }

    if (message.type === WEBVIEW_MESSAGE_TYPES.hotkeyRecorded) {
      applyRecordedHotkey(message)
      return
    }

    if (
      message.type === WEBVIEW_MESSAGE_TYPES.gestureActionFailed ||
      message.type === WEBVIEW_MESSAGE_TYPES.edgeActionFailed
    ) {
      const text = formatActionFailureMessage(message.action, message.error)
      if (shouldShowActionFailure(text)) {
        notifications.showToast(text, 'error')
      }
      return
    }

    if (
      message.type === WEBVIEW_MESSAGE_TYPES.updateAvailable ||
      message.type === WEBVIEW_MESSAGE_TYPES.updateNone ||
      message.type === WEBVIEW_MESSAGE_TYPES.updateError ||
      message.type === WEBVIEW_MESSAGE_TYPES.updateProgress ||
      message.type === WEBVIEW_MESSAGE_TYPES.updateFailed ||
      message.type === WEBVIEW_MESSAGE_TYPES.updateRestarting ||
      message.type === WEBVIEW_MESSAGE_TYPES.updateCompleted
    ) {
      handleUpdateMessage(message)
    }
  }

  function replaceConfig(
    rules,
    applications,
    categories = [],
    uiSettings = DEFAULT_UI_SETTINGS,
    edgeActions = [],
    actions = [],
    options = {}
  ) {
    const currentRuleIds = new Map(state.rules.map(rule => [getRuleIdentity(rule), rule.id]))

    state.rules = rules.map(sourceRule => {
      const rule = toViewRule(sourceRule)
      return {
        ...rule,
        id: currentRuleIds.get(getRuleIdentity(rule)) ?? rule.id
      }
    })
    state.applications = applications.map(application => toViewApplication(application))
    state.categories = [...new Set(categories.map(category => String(category ?? '').trim()).filter(Boolean))]
    if (!options.preserveEdgeActions) {
      state.edgeActions = normalizeEdgeActions(edgeActions)
      // The host `rules` snapshot can lag behind an in-flight save that created a library entry;
      // keeping the local library in that window prevents dangling `actionId` references.
      state.actions = normalizeActions(actions)
    }
    state.uiSettings = normalizeUiSettings(uiSettings)
    ensureSelection(SCOPE_KINDS.category)
    ensureSelection(SCOPE_KINDS.app)
  }

  /**
   * 界面已经画好第一帧，通知宿主的启动动画可以收尾。
   */
  function applyOverlayPositioning(message) {
    const target = normalizeOverlayPositionTarget(message?.target)
    const phase = String(message?.phase ?? '')
    if (!target || !['started', 'moved', 'ended', 'canceled'].includes(phase)) {
      return
    }

    const offsetX = clampOverlayOffset(message?.offsetX, target)
    const offsetY = clampOverlayOffset(message?.offsetY, target)
    // 实时把宿主拖拽回传的偏移写回配置状态，供设置页草稿与按钮状态使用；落盘由宿主在松手时完成。
    applyOverlayPositionOffsets(state.uiSettings, target, offsetX, offsetY)
    state.overlayPositioning = { target, phase, offsetX, offsetY }
  }

  function notifyUiReady() {
    webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.uiReady })
  }

  function toggleUserPaused() {
    webView.postSilent({
      type: WEBVIEW_MESSAGE_TYPES.setUserPaused,
      paused: state.statusState !== 'paused'
    })
  }

  return {
    initialize,
    handleMessage,
    notifyUiReady,
    replaceConfig,
    toggleUserPaused
  }
}
