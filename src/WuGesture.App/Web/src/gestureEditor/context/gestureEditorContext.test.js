import { describe, expect, it } from 'vitest'
import { activeScope, editorState } from './editorState'
import { useGestureEditorContext } from './gestureEditorContext'

const FACADE_KEYS = [
  // 状态与生命周期
  'state',
  'activeScope',
  'initialize',
  'toggleUserPaused',
  'notifyUiReady',
  'keyDisplayNames',
  // 作用域与规则列表
  'globalRules',
  'categoryRules',
  'appRules',
  'categoryItems',
  'appItems',
  'selectedScopeName',
  'visibleRules',
  'setActiveScope',
  'selectScope',
  'getRulesForScope',
  'getScopeItems',
  'getSelectedName',
  'createScopeTarget',
  'renameSelectedScope',
  'deleteSelectedScope',
  // 应用与分类管理
  'getApplicationsForCategory',
  'getCategoriesForApplication',
  'getApplication',
  'moveApplicationCategory',
  'setApplicationCategories',
  'updateApplicationDisplayName',
  'updateApplicationCategory',
  'assignSelectedAppToCategory',
  'removeAppFromCategory',
  // 规则编辑
  'addRule',
  'removeRule',
  'updateRuleActionName',
  'openAddRule',
  'openEditRule',
  'closeGestureEditor',
  'persistGestureEditor',
  'saveGestureEditor',
  'startGestureRecording',
  'stopGestureRecording',
  'startRecording',
  'stopRecording',
  'isRecordingHotkey',
  'getGestureMnemonic',
  'getActionLabel',
  'getActionDisplayName',
  'getDefaultActionName',
  'getEdgeActionLabel',
  // 应用选择流程
  'openApplicationPicker',
  'openProgramPicker',
  'openEdgeProgramPicker',
  'openApplicationFolder',
  'closeApplicationPicker',
  'openExcludedApplicationPicker',
  'selectApplication',
  'selectExistingApplication',
  'pickApplicationWindow',
  'pendingActionRemoval',
  'confirmPendingActionRemoval',
  'dismissPendingActionRemoval',
  // 动作库
  'actions',
  'getActionById',
  'getActionReferences',
  'getActionUsageCount',
  'applyActionToBinding',
  'detachActionBinding',
  'resolveActionForBinding',
  'saveAction',
  'removeAction',
  // 配置持久化与设置
  'saveRules',
  'reloadRules',
  'resetRules',
  'updateEdgeAction',
  'updateExcludedApplication',
  'removeExcludedApplication',
  'getUiSettingsSnapshot',
  'saveUiSettings',
  'resetUiSettings',
  'diagnoseBrightness',
  'previewLevelOsd',
  'previewGestureHint',
  'startOverlayPositioning',
  'stopOverlayPositioning',
  'testWebDavConnection',
  'saveConfigToWebDav',
  'restoreConfigFromWebDav',
  'exportConfigToLocal',
  'importConfigFromLocal',
  'setMessage',
  'getWebDavSignature',
  'isWebDavTested',
  'openOverlayAppearanceEditor',
  'closeOverlayAppearanceEditor',
  // 便携模式
  'openDataFolder',
  'setPortableMode',
  // 扩展
  'requestExtensions',
  'reloadExtensions',
  'openExtensionsFolder',
  'setExtensionEnabled',
  'invokeExtensionAction',
  'clearExtensionActionResult',
  'requestExtensionCatalog',
  'installExtension',
  'uninstallExtension',
  'updateExtension',
  'clearExtensionOperationResult',
  // 更新
  'checkForUpdate',
  'startUpdate',
  'cancelUpdate',
  'dismissUpdate',
  'retryUpdate',
  'openUpdateDialog',
  'openReleasePage',
  // 选项常量
  'windowOperations',
  'volumeOperations',
  'brightnessOperations',
  'edgeLocations'
]

describe('gestureEditorContext', () => {
  it('多次调用共享同一个模块级 state 与 activeScope', () => {
    const first = useGestureEditorContext()
    const second = useGestureEditorContext()

    expect(first.state).toBe(editorState)
    expect(second.state).toBe(editorState)
    expect(first.state).toBe(second.state)
    expect(activeScope.value).toBe('global')
  })

  it('facade 暴露编辑器各域的关键入口，键集合不漂移', () => {
    const editor = useGestureEditorContext()

    expect(Object.keys(editor).sort()).toEqual([...FACADE_KEYS].sort())
  })

  it('facade 返回的跨域方法都可直接调用', () => {
    const editor = useGestureEditorContext()

    for (const key of [
      'initialize',
      'notifyUiReady',
      'toggleUserPaused',
      'openApplicationPicker',
      'openProgramPicker',
      'openEdgeProgramPicker',
      'openExcludedApplicationPicker',
      'closeApplicationPicker',
      'confirmPendingActionRemoval',
      'dismissPendingActionRemoval',
      'updateExcludedApplication',
      'removeExcludedApplication',
      'getUiSettingsSnapshot',
      'saveUiSettings',
      'resetUiSettings',
      'diagnoseBrightness',
      'saveAction',
      'removeAction',
      'openAddRule',
      'removeRule',
      'requestExtensionCatalog',
      'installExtension',
      'uninstallExtension',
      'updateExtension',
      'clearExtensionOperationResult'
    ]) {
      expect(typeof editor[key]).toBe('function')
    }
  })
})
