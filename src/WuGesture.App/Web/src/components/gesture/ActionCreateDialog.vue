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

function commit() {
  if (isActionCommandEmpty(actionDraft)) {
    return null
  }

  const action = editor.saveAction(actionDraft, { immediate: false })
  if (!action) {
    return null
  }

  actionDraft.id = action.id
  actionDraft.name = String(action.name ?? '')
  if (props.draft) {
    editor.applyActionToBinding(props.draft, action)
    props.draft.actionDetached = false
  }

  editor.saveRules({ notifyPreview: false })
  return action
}

function close() {
  commit()
  emit('close')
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
      @save="commit"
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
