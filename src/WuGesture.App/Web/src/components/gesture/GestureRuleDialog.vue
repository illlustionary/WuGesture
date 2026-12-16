<script setup>
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import ActionReferenceField from './ActionReferenceField.vue'
import GestureRuleGestureField from './rule-dialog/fields/GestureRuleGestureField.vue'
import GestureRuleNameField from './rule-dialog/fields/GestureRuleNameField.vue'

defineProps({
  open: { type: Boolean, required: true },
  draft: { type: Object, required: true },
  message: { type: String, default: '' },
  isRecordingGesture: { type: Boolean, default: false },
  keyDisplayNames: { type: Object, default: () => ({}) },
  actions: { type: Array, default: () => [] },
  actionUsageCount: { type: Number, default: 0 }
})

defineEmits(['close', 'persist', 'record'])
</script>

<template>
  <BaseDialog
    :open="open"
    title="手势"
    description="设置触发手势和执行动作。"
    title-id="gesture-dialog-title"
    :show-close="true"
    :show-actions="false"
    backdrop-class="gesture-dialog-backdrop"
    panel-class="gesture-dialog"
    @close="$emit('close')"
  >
    <div class="gesture-dialog__form">
      <GestureRuleNameField :draft="draft" />
      <GestureRuleGestureField
        :draft="draft"
        :is-recording="isRecordingGesture"
        :message="message"
        @record="$emit('record')"
      />
      <ActionReferenceField
        :draft="draft"
        :actions="actions"
        :usage-count="actionUsageCount"
        :key-display-names="keyDisplayNames"
      />
    </div>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.gesture-dialog) {
  width: min(720px, calc(100vw - 36px));
}

.gesture-dialog__form {
  display: grid;
  gap: var(--md-sys-spacing-lg);
}

:deep(.gesture-dialog-backdrop) {
  padding: 0;
  background: var(--wg-dialog-scrim-subtle);
}
</style>
