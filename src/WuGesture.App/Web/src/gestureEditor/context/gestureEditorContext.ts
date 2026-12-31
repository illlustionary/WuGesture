import { computed, proxyRefs } from 'vue'
import {
  BRIGHTNESS_OPERATIONS,
  EDGE_LOCATIONS,
  SCOPE_KINDS,
  VOLUME_OPERATIONS,
  WEBVIEW_MESSAGE_TYPES,
  WINDOW_OPERATIONS
} from '@/constants/gestureEditorOptions'
import {
  getActionDisplayName,
  getActionLabel,
  getDefaultActionName,
  getEdgeActionLabel,
  getGestureMnemonic
} from '@/utils/gestureEditorFormatters'
import { normalizeOverlayEditorTarget } from '@/utils/overlayAppearanceEditor'
import { createMessageDeduplicator } from '@/utils/gestureEditorRuntimeMessages'
import {
  collectAppItems as collectAppItemsFromState,
  collectCategoryItems as collectCategoryItemsFromState
} from '@/utils/gestureEditorCollections'
import { createRuleModel, toViewRule as toViewRuleModel } from '@/utils/gestureEditorViewModels'
import { useGestureActionLibrary } from '@/gestureEditor/modules/useGestureActionLibrary'
import { useCategoryApplications } from '@/gestureEditor/modules/useCategoryApplications'
import { useGestureApplications } from '@/gestureEditor/modules/useGestureApplications'
import { useGestureConfigPersistence } from '@/gestureEditor/modules/useGestureConfigPersistence'
import { useGestureEditorNotifications } from '@/gestureEditor/modules/useGestureEditorNotifications'
import { useGestureExtensions } from '@/gestureEditor/modules/useGestureExtensions'
import { useGesturePortableMode } from '@/gestureEditor/modules/useGesturePortableMode'
import { useGestureEditorWebViewBridge } from '@/gestureEditor/modules/useGestureEditorWebViewBridge'
import { useGestureRuleEditor } from '@/gestureEditor/modules/useGestureRuleEditor'
import { useGestureScopes } from '@/gestureEditor/modules/useGestureScopes'
import { useGestureUpdater } from '@/gestureEditor/modules/useGestureUpdater'
import { createRequestId, createRuleId, getRuleIdentity } from './editorIds'
import { activeScope, editorState as state, getAutoSaveTimer, initialized, setAutoSaveTimer } from './editorState'
import { useEditorApplicationFlow } from './useEditorApplicationFlow'
import { useEditorConfigBridge } from './useEditorConfigBridge'
import { useEditorExclusions } from './useEditorExclusions'

const notifications = useGestureEditorNotifications({
  state
})

// 运行时动作失败只弹提示，不写入配置状态栏；同一动作的错误在 5 秒内只提示一次。
const shouldShowActionFailure = createMessageDeduplicator()

const webView = useGestureEditorWebViewBridge({ notifications })

const {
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
} = useGestureExtensions({
  state,
  webView,
  setMessage
})

const { openDataFolder, setPortableMode } = useGesturePortableMode({ webView })

const persistenceActions = useGestureConfigPersistence({
  getAutoSaveTimer,
  initialized,
  setAutoSaveTimer,
  setConfigResultMessage,
  setMessage,
  state,
  webView
})

const {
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
} = persistenceActions

// useGestureScopes 的回调里延迟引用 scopeActions.getRulesByKind，声明必须先于它的使用。
let scopeActions: ReturnType<typeof useGestureScopes>

const actionLibrary = useGestureActionLibrary({
  state,
  scheduleSaveRules,
  saveRules
})

const {
  applyActionToBinding,
  detachBinding: detachActionBinding,
  getAction: getActionById,
  getBindingReferences: getActionReferences,
  getUsageCount: getActionUsageCount,
  removeAction,
  resolveActionForBinding,
  saveAction
} = actionLibrary

const actions = computed(() => state.actions)

const applicationActions = useGestureApplications({
  state,
  getSelectedName: (kind: string) => scopeActions.getSelectedName(kind),
  notifications,
  scheduleSaveRules
})

scopeActions = useGestureScopes({
  state,
  activeScope,
  collectAppItems: () => collectAppItemsFromState(scopeActions.getRulesByKind(SCOPE_KINDS.app), state.applications),
  collectCategoryItems: () =>
    collectCategoryItemsFromState(
      scopeActions.getRulesByKind(SCOPE_KINDS.category),
      state.applications,
      state.categories
    ),
  createRule,
  notifications,
  scheduleSaveRules
})

const categoryApplicationActions = useCategoryApplications({
  state,
  ensureApplication: applicationActions.ensureApplication,
  getSelectedName: (kind: string) => scopeActions.getSelectedName(kind),
  notifications,
  scheduleSaveRules,
  setSelectedName: (kind: string, name: string) => scopeActions.setSelectedName(kind, name)
})

const {
  createScopeTarget,
  deleteSelectedScope,
  ensureSelection,
  getFirstScopeName,
  getRulesByKind,
  getRulesForScope,
  getScopeItems,
  getSelectedName,
  getVisibleRules,
  renameSelectedScope,
  selectScope,
  setActiveScope,
  setSelectedName
} = scopeActions

const {
  ensureApplication,
  getApplication,
  getApplicationsForCategory,
  getCategoriesForApplication,
  moveApplicationCategory,
  setApplicationCategories,
  updateApplicationCategory,
  updateApplicationDisplayName
} = applicationActions

const { assignSelectedAppToCategory, removeAppFromCategory } = categoryApplicationActions

const collectCategoryItems = () => getScopeItems(SCOPE_KINDS.category)
const collectAppItems = () => getScopeItems(SCOPE_KINDS.app)

const ruleEditorActions = useGestureRuleEditor({
  actionLibrary,
  activeScope,
  createRequestId,
  createRule,
  ensureSelection,
  getFirstScopeName,
  getSelectedName,
  scheduleSaveRules,
  setGesturePaused,
  setMessage,
  setSelectedName,
  state,
  webView
})

const {
  addRule,
  applyRecordedGesture,
  applyRecordedHotkey,
  applySelectedProgram,
  closeGestureEditor,
  isRecordingHotkey,
  openAddRule,
  openEditRule,
  persistGestureEditor,
  removeRule,
  saveGestureEditor,
  startGestureRecording,
  startRecording,
  stopGestureRecording,
  stopRecording,
  updateRuleActionName
} = ruleEditorActions

const {
  addExcludedApplication,
  confirmPendingActionRemoval,
  dismissPendingActionRemoval,
  removeExcludedApplication,
  updateExcludedApplication
} = useEditorExclusions({
  state,
  removeAction,
  saveRules,
  setMessage
})

const {
  addSelectedApplication,
  closeApplicationPicker,
  openApplicationFolder,
  openApplicationPicker,
  openEdgeProgramPicker,
  openExcludedApplicationPicker,
  openProgramPicker,
  pickApplicationWindow,
  selectApplication,
  selectExistingApplication
} = useEditorApplicationFlow({
  state,
  notifications,
  webView,
  createRequestId,
  ensureApplication,
  getScopeItems,
  setSelectedName,
  createRule,
  applySelectedProgram,
  addExcludedApplication,
  scheduleSaveRules
})

const {
  checkForUpdate,
  startUpdate,
  cancelUpdate,
  dismissUpdate,
  retryUpdate,
  openUpdateDialog,
  openReleasePage,
  handleUpdateMessage
} = useGestureUpdater({
  state,
  setMessage,
  webView
})

const { initialize, notifyUiReady, toggleUserPaused } = useEditorConfigBridge({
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
})

export function useGestureEditorContext() {
  const globalRules = computed(() => getRulesForScope(SCOPE_KINDS.global))
  const categoryRules = computed(() => getRulesByKind(SCOPE_KINDS.category))
  const appRules = computed(() => getRulesByKind(SCOPE_KINDS.app))
  const categoryItems = computed(() => collectCategoryItems())
  const appItems = computed(() => collectAppItems())

  const selectedScopeName = computed(() => getSelectedName(activeScope.value))
  const visibleRules = computed(() => getVisibleRules(activeScope.value))
  const keyDisplayNames = computed(() => state.keyDisplayNames)

  return proxyRefs({
    // 状态与生命周期
    state,
    activeScope,
    initialize,
    toggleUserPaused,
    notifyUiReady,
    keyDisplayNames,

    // 作用域与规则列表
    globalRules,
    categoryRules,
    appRules,
    categoryItems,
    appItems,
    selectedScopeName,
    visibleRules,
    setActiveScope,
    selectScope,
    getRulesForScope,
    getScopeItems,
    getSelectedName,
    createScopeTarget,
    renameSelectedScope,
    deleteSelectedScope,

    // 应用与分类管理
    getApplicationsForCategory,
    getCategoriesForApplication,
    getApplication,
    moveApplicationCategory,
    setApplicationCategories,
    updateApplicationDisplayName,
    updateApplicationCategory,
    assignSelectedAppToCategory,
    removeAppFromCategory,

    // 规则编辑
    addRule,
    removeRule,
    updateRuleActionName,
    openAddRule,
    openEditRule,
    closeGestureEditor,
    persistGestureEditor,
    saveGestureEditor,
    startGestureRecording,
    stopGestureRecording,
    startRecording,
    stopRecording,
    isRecordingHotkey,
    getGestureMnemonic,
    getActionLabel: (rule: Record<string, unknown>) => getActionLabel(rule, state.keyDisplayNames),
    getDefaultActionName: (rule: Record<string, unknown>) =>
      getDefaultActionName(rule, state.keyDisplayNames, state.extensions),
    getActionDisplayName: (rule: Record<string, unknown>) =>
      getActionDisplayName(rule, {
        actions: state.actions,
        extensions: state.extensions,
        keyDisplayNames: state.keyDisplayNames
      }),
    getEdgeActionLabel,

    // 应用选择流程
    openApplicationPicker,
    openProgramPicker,
    openEdgeProgramPicker,
    openApplicationFolder,
    closeApplicationPicker,
    openExcludedApplicationPicker,
    selectApplication,
    selectExistingApplication,
    pickApplicationWindow,
    pendingActionRemoval: computed(() => state.pendingActionRemoval),
    confirmPendingActionRemoval,
    dismissPendingActionRemoval,

    // 动作库
    actions,
    getActionById,
    getActionReferences,
    getActionUsageCount,
    applyActionToBinding,
    detachActionBinding,
    resolveActionForBinding,
    saveAction,
    removeAction,

    // 配置持久化与设置
    saveRules,
    reloadRules,
    resetRules,
    updateEdgeAction,
    updateExcludedApplication,
    removeExcludedApplication,
    getUiSettingsSnapshot,
    saveUiSettings,
    resetUiSettings,
    diagnoseBrightness,
    previewLevelOsd,
    previewGestureHint,
    startOverlayPositioning,
    stopOverlayPositioning,
    testWebDavConnection,
    saveConfigToWebDav,
    restoreConfigFromWebDav,
    exportConfigToLocal,
    importConfigFromLocal,
    setMessage,
    getWebDavSignature,
    isWebDavTested,
    openOverlayAppearanceEditor,
    closeOverlayAppearanceEditor,

    // 便携模式
    openDataFolder,
    setPortableMode,

    // 扩展
    requestExtensions,
    reloadExtensions,
    openExtensionsFolder,
    setExtensionEnabled,
    invokeExtensionAction,
    clearExtensionActionResult,
    requestExtensionCatalog,
    installExtension,
    uninstallExtension,
    updateExtension,
    clearExtensionOperationResult,

    // 更新
    checkForUpdate,
    startUpdate,
    cancelUpdate,
    dismissUpdate,
    retryUpdate,
    openUpdateDialog,
    openReleasePage,

    // 选项常量
    windowOperations: WINDOW_OPERATIONS,
    volumeOperations: VOLUME_OPERATIONS,
    brightnessOperations: BRIGHTNESS_OPERATIONS,
    edgeLocations: EDGE_LOCATIONS
  })
}

function openOverlayAppearanceEditor(target = 'levelOsd') {
  state.overlayAppearanceEditorTarget = normalizeOverlayEditorTarget(target)
  state.overlayAppearanceEditorOpen = true
}

function closeOverlayAppearanceEditor() {
  state.overlayAppearanceEditorOpen = false
}

function setMessage(message: string, stateName = 'idle', options: { notify?: boolean } = {}) {
  notifications.show(message, stateName, options)
}

function setConfigResultMessage(message: string, success: boolean, notify: boolean) {
  notifications.showConfigResult(message, success, notify)
}

function setGesturePaused(paused: boolean) {
  webView.postSilent({
    type: WEBVIEW_MESSAGE_TYPES.setGesturePaused,
    paused
  })
}

function toViewRule(rule: Record<string, unknown>) {
  return toViewRuleModel(rule, createRuleId(state.nextId++))
}

function createRule(scopeKind: string, scopeName: string, values: Record<string, unknown> = {}) {
  if (scopeKind === SCOPE_KINDS.app) {
    ensureApplication(scopeName)
  }

  return createRuleModel(scopeKind, scopeName, values, createRuleId(state.nextId++))
}
