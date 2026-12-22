import { computed, reactive, ref } from 'vue'
import { ACTION_TYPES, EDGE_TRIGGER_TYPES, MOUSE_BUTTONS, OPERATIONS } from '@/constants/gestureEditorOptions'
import { getEdgeActionKey } from '@/utils/gestureEditorNormalizers'

export function useEdgeActionDraft(edgeActionsStore) {
  const editingKey = ref('')
  const draft = reactive(createEmptyDraft())

  const editingAction = computed(
    () => edgeActionsStore.edgeActions.find(action => actionKey(action) === editingKey.value) ?? null
  )

  function openEditor(action) {
    editingKey.value = actionKey(action)
    Object.assign(draft, {
      ...action,
      actionDetached: false,
      programArguments: [...(action.programArguments ?? [])]
    })
  }

  function closeEditor() {
    persistEditor()
    editingKey.value = ''
  }

  function persistEditor() {
    const action = editingAction.value
    if (!action) {
      return
    }

    edgeActionsStore.resolveActionForBinding(draft, draft.actionName)
    edgeActionsStore.updateEdgeAction(action, toCommitPatch(draft), {
      notifyPreview: false
    })
  }

  return {
    draft,
    editingAction,
    openEditor,
    closeEditor
  }
}

export function actionKey(action) {
  return getEdgeActionKey(action)
}

function createEmptyDraft() {
  return {
    enabled: false,
    triggerType: EDGE_TRIGGER_TYPES.corner,
    location: 'top-left',
    wheelDirection: '',
    mouseButton: MOUSE_BUTTONS.left,
    frictionCount: 4,
    actionName: '',
    actionId: '',
    hintEnabled: null,
    keysText: '',
    actionType: ACTION_TYPES.hotkey,
    windowOperation: OPERATIONS.toggleMaximize,
    volumeOperation: OPERATIONS.increase,
    brightnessOperation: OPERATIONS.increase,
    amount: 5,
    programPath: '',
    programName: '',
    programIcon: '',
    programMissing: false,
    programArguments: [],
    extensionId: '',
    extensionActionId: ''
  }
}

function toCommitPatch(action) {
  return {
    enabled: action.enabled,
    mouseButton: action.mouseButton,
    frictionCount: action.frictionCount,
    actionName: action.actionName,
    actionId: action.actionId,
    hintEnabled: action.hintEnabled,
    actionType: action.actionType,
    keysText: action.keysText,
    windowOperation: action.windowOperation,
    volumeOperation: action.volumeOperation,
    brightnessOperation: action.brightnessOperation,
    amount: action.amount,
    programPath: action.programPath,
    programName: action.programName,
    programIcon: action.programIcon,
    programMissing: action.programMissing,
    programArguments: [...(action.programArguments ?? [])],
    extensionId: action.extensionId,
    extensionActionId: action.extensionActionId
  }
}
