import { computed, proxyRefs, reactive, ref } from 'vue'
import {
  BRIGHTNESS_OPERATIONS,
  EDGE_LOCATIONS,
  SCOPE_KINDS,
  VOLUME_OPERATIONS,
  WEBVIEW_MESSAGE_TYPES,
  WINDOW_OPERATIONS
} from '@/constants/gestureEditorOptions'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { PREVIEW_APPLICATIONS, PREVIEW_RULES } from '@/constants/gestureEditorBrowserPreviewData'
import {
  createDefaultUiSettings,
  isSameApplicationIdentity,
  normalizeExcludedApplication,
  normalizeExcludedApplications,
  normalizeActions,
  normalizeEdgeActions,
  normalizeUiSettings
} from '@/utils/gestureEditorNormalizers'
import { getActionLabel, getEdgeActionLabel, getGestureMnemonic } from '@/utils/gestureEditorFormatters'
import { createMessageDeduplicator, formatActionFailureMessage } from '@/utils/gestureEditorRuntimeMessages'
import {
  collectAppItems as collectAppItemsFromState,
  collectCategoryItems as collectCategoryItemsFromState
} from '@/utils/gestureEditorCollections'
import {
  createEmptyGestureDraft,
  createRuleModel,
  toViewApplication,
  toViewRule as toViewRuleModel
} from '@/utils/gestureEditorViewModels'
import { useGestureEditorApplicationPicker } from '@/gestureEditor/modules/useGestureEditorApplicationPicker'
import { useGestureActionLibrary } from '@/gestureEditor/modules/useGestureActionLibrary'
import { useCategoryApplications } from '@/gestureEditor/modules/useCategoryApplications'
import { useGestureApplications } from '@/gestureEditor/modules/useGestureApplications'
import { useGestureConfigPersistence } from '@/gestureEditor/modules/useGestureConfigPersistence'
import { useGestureEditorNotifications } from '@/gestureEditor/modules/useGestureEditorNotifications'
import { useGestureEditorWebViewBridge } from '@/gestureEditor/modules/useGestureEditorWebViewBridge'
import { useGestureRuleEditor } from '@/gestureEditor/modules/useGestureRuleEditor'
import { useGestureScopes } from '@/gestureEditor/modules/useGestureScopes'
import { useGestureUpdater } from '@/gestureEditor/modules/useGestureUpdater'

const state = reactive({
  statusText: '启动中',
  statusState: 'idle',
  appVersion: 'v0.0.0',
  configPath: '读取中',
  configMessage: '',
  configMessageState: 'idle',
  // 主机配置到达前 state 里只是默认值，首次引导必须等这个标记为 true 再判断，否则会先弹一次。
  hostConfigLoaded: false,
  rules: [],
  actions: [],
  applications: [],
  categories: [],
  edgeActions: [],
  uiSettings: createDefaultUiSettings(),
  // 主机下发的键名 → 可读文本映射，仅用于展示，不参与保存。
  keyDisplayNames: {},
  nextId: 1,
  selectedCategory: '',
  selectedApp: '',
  applicationPickerOpen: false,
  applicationPickerCategory: '',
  applicationPickerScopeKind: '',
  applicationPickerTarget: 'scope',
  pendingActionRemoval: null,
  recordingHotkeyTarget: null,
  recordingHotkeyRequestId: '',
  gestureEditorOpen: false,
  gestureEditorMode: 'add',
  gestureEditorRuleId: '',
  gestureEditorScopeKind: SCOPE_KINDS.global,
  gestureEditorScopeName: '',
  gestureDraft: createEmptyGestureDraft(),
  gestureRecognitionMessage: '',
  gestureRecordingActive: false,
  gestureRecordingRequestId: '',
  webDavOperation: '',
  webDavTestState: 'idle',
  webDavTestedSignature: '',
  updateChecking: false,
  updateStatus: 'idle',
  updateInfo: null,
  updateProgress: 0,
  updatePhase: '',
  updateError: '',
  updateDialogOpen: false
})

const activeScope = ref(SCOPE_KINDS.global)
const initialized = ref(false)
let autoSaveTimer = 0

const notifications = useGestureEditorNotifications({
  state
})

// 运行时动作失败只弹提示，不写入配置状态栏；同一动作的错误在 5 秒内只提示一次。
const shouldShowActionFailure = createMessageDeduplicator()

const webView = useGestureEditorWebViewBridge({ notifications })

const persistenceActions = useGestureConfigPersistence({
  getAutoSaveTimer: () => autoSaveTimer,
  initialized,
  setAutoSaveTimer: timer => {
    autoSaveTimer = timer
  },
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
  importConfigFromLocal,
  isWebDavTested,
  reloadRules,
  resetRules,
  resetUiSettings,
  previewLevelOsd,
  restoreConfigFromWebDav,
  saveConfigToWebDav,
  saveRules,
  saveUiSettings,
  scheduleSaveRules,
  shouldPreserveLocalEdgeActions,
  testWebDavConnection,
  updateEdgeAction
} = persistenceActions

let scopeActions
let applicationPickerContext = null
let edgeProgramDraft = null

const actionLibrary = useGestureActionLibrary({
  state,
  scheduleSaveRules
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
  getSelectedName: kind => scopeActions.getSelectedName(kind),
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
  getSelectedName: kind => scopeActions.getSelectedName(kind),
  notifications,
  scheduleSaveRules,
  setSelectedName: (kind, name) => scopeActions.setSelectedName(kind, name)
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

const applicationPicker = useGestureEditorApplicationPicker({
  state,
  closeApplicationPickerState,
  createRequestId,
  notifications,
  webView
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
    state,
    activeScope,
    globalRules,
    categoryRules,
    appRules,
    categoryItems,
    appItems,
    selectedScopeName,
    visibleRules,
    keyDisplayNames,
    actions,
    initialize,
    toggleUserPaused,
    setActiveScope,
    selectScope,
    getRulesForScope,
    getScopeItems,
    getSelectedName,
    getApplicationsForCategory,
    getCategoriesForApplication,
    getApplication,
    moveApplicationCategory,
    setApplicationCategories,
    updateApplicationDisplayName,
    updateApplicationCategory,
    assignSelectedAppToCategory,
    removeAppFromCategory,
    addRule,
    removeRule,
    updateRuleActionName,
    openAddRule,
    openEditRule,
    closeGestureEditor,
    persistGestureEditor,
    saveGestureEditor,
    createScopeTarget,
    renameSelectedScope,
    deleteSelectedScope,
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
    saveRules,
    reloadRules,
    resetRules,
    updateEdgeAction,
    updateExcludedApplication,
    removeExcludedApplication,
    startGestureRecording,
    stopGestureRecording,
    startRecording,
    stopRecording,
    isRecordingHotkey,
    getGestureMnemonic,
    getActionLabel: rule => getActionLabel(rule, state.keyDisplayNames),
    getEdgeActionLabel,
    getActionById,
    getActionReferences,
    getActionUsageCount,
    applyActionToBinding,
    detachActionBinding,
    resolveActionForBinding,
    saveAction,
    removeAction,
    getUiSettingsSnapshot,
    saveUiSettings,
    resetUiSettings,
    previewLevelOsd,
    testWebDavConnection,
    saveConfigToWebDav,
    restoreConfigFromWebDav,
    exportConfigToLocal,
    importConfigFromLocal,
    setMessage,
    notifyUiReady,
    getWebDavSignature,
    isWebDavTested,
    checkForUpdate,
    startUpdate,
    cancelUpdate,
    dismissUpdate,
    retryUpdate,
    openUpdateDialog,
    openReleasePage,
    windowOperations: WINDOW_OPERATIONS,
    volumeOperations: VOLUME_OPERATIONS,
    brightnessOperations: BRIGHTNESS_OPERATIONS,
    edgeLocations: EDGE_LOCATIONS
  })
}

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
}

function handleMessage(message) {
  if (message.type === WEBVIEW_MESSAGE_TYPES.status) {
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

  if (message.type === WEBVIEW_MESSAGE_TYPES.configResult) {
    handleConfigResult(message)
    return
  }

  if (message.type === WEBVIEW_MESSAGE_TYPES.webDavResult) {
    handleWebDavResult(message)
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

function openApplicationPicker(categoryName = '', scopeKind = SCOPE_KINDS.category) {
  const normalizedScopeKind = scopeKind === SCOPE_KINDS.app ? SCOPE_KINDS.app : SCOPE_KINDS.category
  applicationPickerContext = {
    target: 'scope',
    category: String(categoryName ?? '').trim(),
    scopeKind: normalizedScopeKind
  }
  state.applicationPickerTarget = 'scope'
  state.applicationPickerScopeKind = normalizedScopeKind
  applicationPicker.open()
}

function openApplicationFolder(path) {
  const normalizedPath = String(path ?? '').trim()
  if (!normalizedPath) {
    return
  }

  webView.postSilent({
    type: WEBVIEW_MESSAGE_TYPES.openApplicationFolder,
    path: normalizedPath
  })
}

function openExcludedApplicationPicker() {
  applicationPickerContext = { target: 'exclusion' }
  state.applicationPickerTarget = 'exclusion'
  state.applicationPickerScopeKind = ''
  applicationPicker.open()
}

function openProgramPicker() {
  edgeProgramDraft = null
  applicationPickerContext = { target: 'program' }
  state.applicationPickerTarget = 'program'
  state.applicationPickerScopeKind = ''
  applicationPicker.open()
}

/**
 * 边缘点击的「打开文件/程序」动作复用同一个应用选择器，但结果写回边缘动作草稿。
 */
function openEdgeProgramPicker(draft) {
  edgeProgramDraft = draft ?? null
  applicationPickerContext = { target: 'program' }
  state.applicationPickerTarget = 'program'
  state.applicationPickerScopeKind = ''
  applicationPicker.open()
}

function closeApplicationPicker() {
  edgeProgramDraft = null
  applicationPickerContext = null
  applicationPicker.close()
}

function closeApplicationPickerState() {
  state.applicationPickerOpen = false
  state.applicationPickerCategory = ''
  state.applicationPickerScopeKind = ''
  state.applicationPickerTarget = 'scope'
}

function selectApplication() {
  applicationPicker.selectApplication()
}

function pickApplicationWindow() {
  applicationPicker.pickApplicationWindow()
}

function addSelectedApplication(message) {
  const application = applicationPicker.takeSelectedApplication(message)
  const selection = applicationPickerContext
  applicationPickerContext = null
  const targetDraft = edgeProgramDraft
  edgeProgramDraft = null
  commitSelectedApplication(application, selection, targetDraft)
}

/**
 * 复用应用选择弹窗的第三个入口：直接选择动作库/侧栏里已经添加过的程序，不再经过宿主文件选择器。
 */
function selectExistingApplication(application) {
  const selection = applicationPickerContext
  applicationPickerContext = null
  const targetDraft = edgeProgramDraft
  edgeProgramDraft = null

  if (!application || !selection) {
    return
  }

  commitSelectedApplication(application, selection, targetDraft)
  applicationPicker.close()
}

function commitSelectedApplication(application, selection, targetDraft = null) {
  if (!application || !selection) {
    return
  }

  if (selection.target === 'program') {
    if (targetDraft) {
      targetDraft.programPath = application.path
      targetDraft.programName = application.displayName
      targetDraft.programIcon = application.icon
      targetDraft.programMissing = false
    } else {
      applySelectedProgram(application)
    }
    return
  }

  if (selection.target === 'exclusion') {
    addExcludedApplication(application)
    return
  }

  const scopedApplication = ensureApplication(application.name)
  scopedApplication.displayName = application.displayName
  scopedApplication.path = application.path
  if (selection.category) {
    scopedApplication.categories = scopedApplication.categories.filter(category => category !== selection.category)
    scopedApplication.categories.push(selection.category)
  }
  scopedApplication.icon = application.icon

  if (
    selection.scopeKind === SCOPE_KINDS.app &&
    !getScopeItems(SCOPE_KINDS.app).some(item => item.name === scopedApplication.name)
  ) {
    state.rules.push(createRule(SCOPE_KINDS.app, scopedApplication.name))
  }

  setSelectedName(SCOPE_KINDS.app, scopedApplication.name)
  if (scopedApplication.categories.length > 0) {
    setSelectedName(SCOPE_KINDS.category, scopedApplication.categories.at(-1))
  }

  notifications.show('已添加文件或程序。', 'success')
  scheduleSaveRules()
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

function setMessage(message, stateName = 'idle', options = {}) {
  notifications.show(message, stateName, options)
}

function setConfigResultMessage(message, success, notify) {
  notifications.showConfigResult(message, success, notify)
}

function postWebMessageSilently(message) {
  webView.postSilent(message)
}

/**
 * 界面已经画好第一帧，通知宿主的启动动画可以收尾。
 */
function notifyUiReady() {
  webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.uiReady })
}

function toggleUserPaused() {
  webView.postSilent({
    type: WEBVIEW_MESSAGE_TYPES.setUserPaused,
    paused: state.statusState !== 'paused'
  })
}

function setGesturePaused(paused) {
  postWebMessageSilently({
    type: WEBVIEW_MESSAGE_TYPES.setGesturePaused,
    paused
  })
}

function toViewRule(rule) {
  return toViewRuleModel(rule, createRuleId(state.nextId++))
}

function getRuleIdentity(rule) {
  return [
    String(rule?.scopeKind ?? ''),
    String(rule?.scopeName ?? ''),
    String(rule?.mouseButton ?? ''),
    Array.isArray(rule?.modifierButtons) ? [...rule.modifierButtons].map(String).sort().join(',') : '',
    String(rule?.patternText ?? ''),
    String(rule?.wheelModifier ?? '')
  ].join('\u0000')
}

function createRule(scopeKind, scopeName, values = {}) {
  if (scopeKind === SCOPE_KINDS.app) {
    ensureApplication(scopeName)
  }

  return createRuleModel(scopeKind, scopeName, values, createRuleId(state.nextId++))
}

function createRuleId(seed) {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID()
  }

  return `rule-${seed}-${Date.now()}-${Math.random().toString(16).slice(2)}`
}

function createRequestId() {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID()
  }

  return `request-${Date.now()}-${Math.random().toString(16).slice(2)}`
}
