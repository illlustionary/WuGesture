import { SCOPE_KINDS, WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { useGestureEditorApplicationPicker } from '@/gestureEditor/modules/useGestureEditorApplicationPicker'

export function useEditorApplicationFlow({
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
}) {
  // 应用选择器流程的上下文与边缘程序草稿：一次只会有一个选择流程在途。
  let applicationPickerContext = null
  let edgeProgramDraft = null

  const applicationPicker = useGestureEditorApplicationPicker({
    state,
    closeApplicationPickerState,
    createRequestId,
    notifications,
    webView
  })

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

  return {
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
  }
}
