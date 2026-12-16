<script setup>
import { computed } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import GestureRuleCommandFields from '@/components/gesture/rule-dialog/fields/GestureRuleCommandFields.vue'
import GestureRuleField from '@/components/gesture/rule-dialog/fields/GestureRuleField.vue'
import GestureRuleProgramFields from '@/components/gesture/rule-dialog/fields/GestureRuleProgramFields.vue'
import { ACTION_TYPES } from '@/constants/gestureEditorOptions'

const props = defineProps({
  open: { type: Boolean, required: true },
  draft: { type: Object, required: true },
  keyDisplayNames: { type: Object, default: () => ({}) },
  windowOperations: { type: Array, default: () => [] },
  volumeOperations: { type: Array, default: () => [] },
  brightnessOperations: { type: Array, default: () => [] },
  usageCount: { type: Number, default: 0 },
  isRecordingHotkey: { type: Function, default: null }
})

const emit = defineEmits(['close', 'save', 'record-hotkey', 'select-program', 'open-application-folder'])

const title = computed(() => (props.draft.id ? '编辑动作' : '新增动作'))
</script>

<template>
  <BaseDialog
    :open="open"
    :title="title"
    description="动作库中的命令可以被任意手势或边缘操作复用。"
    title-id="action-dialog-title"
    :show-close="true"
    confirm-text="保存"
    panel-class="action-dialog"
    @close="emit('close')"
    @confirm="emit('save')"
  >
    <div class="action-dialog__form">
      <GestureRuleField label="名称">
        <input
          v-model.trim="draft.name"
          class="scope-input"
          placeholder="例如：任务视图"
        />
        <span
          v-if="usageCount > 0"
          class="action-dialog__hint"
          >该动作已被 {{ usageCount }} 处引用，保存后所有引用都会使用新的命令。</span
        >
      </GestureRuleField>

      <GestureRuleProgramFields
        v-if="draft.actionType === ACTION_TYPES.program"
        :draft="draft"
        :show-picker="false"
        :show-arguments="false"
        @open-application-folder="emit('open-application-folder', $event)"
      />

      <GestureRuleCommandFields
        :draft="draft"
        :is-recording-hotkey="isRecordingHotkey?.(draft)"
        :key-display-names="keyDisplayNames"
        :window-operations="windowOperations"
        :volume-operations="volumeOperations"
        :brightness-operations="brightnessOperations"
        @record-hotkey="emit('record-hotkey', draft)"
      />

      <GestureRuleProgramFields
        v-if="draft.actionType === ACTION_TYPES.program"
        :draft="draft"
        :show-program="false"
        :show-picker="true"
        :show-arguments="false"
        @select-program="emit('select-program')"
      />

      <GestureRuleProgramFields
        v-if="draft.actionType === ACTION_TYPES.program"
        :draft="draft"
        :show-program="false"
        :show-picker="false"
        :show-arguments="true"
      />
    </div>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.action-dialog) {
  width: min(720px, calc(100vw - 36px));
}

.action-dialog__form {
  display: grid;
  gap: var(--md-sys-spacing-lg);
}

.action-dialog__hint {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  font-weight: var(--md-sys-typescale-body-small-weight);
}
</style>
