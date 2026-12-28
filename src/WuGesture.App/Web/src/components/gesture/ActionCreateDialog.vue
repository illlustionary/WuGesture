<script setup lang="ts">
import { computed, reactive, watch } from 'vue'
import ActionDialog from './ActionDialog.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { createActionDraft, isActionCommandEmpty } from '@/utils/gestureActionLibrary'

interface ActionBindingDraft {
  actionId?: string
  actionName?: string
  actionDetached?: boolean
  [key: string]: unknown
}

const props = withDefaults(
  defineProps<{
    open: boolean
    draft?: ActionBindingDraft | null
  }>(),
  {
    draft: null
  }
)

const emit = defineEmits<{
  close: []
}>()

const editor = useGestureEditorContext()
const actionDraft = reactive(createActionDraft())

watch(
  () => props.open,
  open => {
    if (open) {
      Object.assign(actionDraft, createActionDraft())
    }
  }
)

const usageCount = computed(() => editor.getActionUsageCount(actionDraft.id))

function close() {
  emit('close')
}

function save() {
  if (isActionCommandEmpty(actionDraft)) {
    editor.setMessage('请先设置要执行的动作命令。', 'error')
    return
  }

  if (!String(actionDraft.name ?? '').trim()) {
    actionDraft.name = editor.getDefaultActionName(actionDraft)
  }

  const action = editor.saveAction(actionDraft)
  if (!action) {
    return
  }

  if (props.draft) {
    editor.applyActionToBinding(props.draft, action)
    props.draft.actionDetached = false
    if (!String(props.draft.actionName ?? '').trim()) {
      props.draft.actionName = String(action.name ?? '').trim()
    }
  }

  editor.setMessage('动作已保存。', 'success')
  close()
}
</script>

<template>
  <div class="action-create-host">
    <ActionDialog
      :open="open"
      :draft="actionDraft"
      :key-display-names="editor.keyDisplayNames"
      :window-operations="editor.windowOperations"
      :volume-operations="editor.volumeOperations"
      :brightness-operations="editor.brightnessOperations"
      :usage-count="usageCount"
      :is-recording-hotkey="editor.isRecordingHotkey"
      backdrop-class="action-create-backdrop"
      @close="close"
      @save="save"
      @record-hotkey="editor.startRecording(actionDraft)"
      @select-program="editor.openEdgeProgramPicker(actionDraft)"
      @open-application-folder="editor.openApplicationFolder"
    />
  </div>
</template>

<style scoped lang="scss">
:deep(.action-create-backdrop) {
  background: var(--wg-dialog-scrim-subtle);
}
</style>
