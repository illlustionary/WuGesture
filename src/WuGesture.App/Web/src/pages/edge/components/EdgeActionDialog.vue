<script setup>
import { computed } from 'vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import ActionReferenceField from '@/components/gesture/ActionReferenceField.vue'
import { EDGE_TRIGGER_TYPES } from '@/constants/gestureEditorOptions'
import { getEdgeMouseButtonLabel } from '@/utils/gestureEditorFormatters'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'

const props = defineProps({
  open: { type: Boolean, required: true },
  draft: { type: Object, required: true },
  keyDisplayNames: { type: Object, default: () => ({}) },
  actions: { type: Array, default: () => [] },
  actionUsageCount: { type: Number, default: 0 },
  title: { type: String, required: true }
})

const emit = defineEmits(['close'])

const hintModeOptions = [
  { value: 'inherit', label: '跟随全局' },
  { value: 'always', label: '始终显示' },
  { value: 'never', label: '不显示' }
]

const hintMode = computed({
  get() {
    if (props.draft.hintEnabled === true) {
      return 'always'
    }

    return props.draft.hintEnabled === false ? 'never' : 'inherit'
  },
  set(value) {
    props.draft.hintEnabled = value === 'always' ? true : value === 'never' ? false : null
  }
})
</script>

<template>
  <BaseDialog
    :open="open"
    :title="title"
    description="关闭弹窗后自动保存。"
    title-id="edge-dialog-title"
    :show-close="true"
    :show-actions="false"
    :keep-mounted="true"
    panel-class="edge-dialog"
    @close="emit('close')"
  >
    <div class="edge-dialog__grid">
      <label class="edge-field edge-dialog__name">
        <span>动作名称</span>
        <input
          v-model.trim="draft.actionName"
          class="scope-input"
          placeholder="留空则跟随动作库名称或动作默认名"
        />
        <span class="edge-field__note">留空则跟随动作库名称或动作默认名。</span>
      </label>

      <div class="edge-field edge-dialog__enabled">
        <span>是否启用</span>
        <ToggleCheckbox
          v-model="draft.enabled"
          label="启用"
        />
      </div>

      <label
        v-if="draft.triggerType === EDGE_TRIGGER_TYPES.friction"
        class="edge-field"
      >
        <span>摩擦次数</span>
        <input
          v-model.number="draft.frictionCount"
          class="scope-input"
          type="number"
          :min="GESTURE_EDITOR_LIMITS.frictionCount.min"
          :max="GESTURE_EDITOR_LIMITS.frictionCount.max"
        />
      </label>

      <label
        v-if="draft.triggerType === EDGE_TRIGGER_TYPES.click"
        class="edge-field"
      >
        <span>触发按键</span>
        <div class="scope-input edge-dialog__readonly">{{ getEdgeMouseButtonLabel(draft.mouseButton) }}</div>
      </label>

      <label
        v-if="draft.triggerType === EDGE_TRIGGER_TYPES.click || draft.triggerType === EDGE_TRIGGER_TYPES.wheel"
        class="edge-field"
      >
        <span>{{ draft.triggerType === EDGE_TRIGGER_TYPES.wheel ? '滚动提示' : '按下提示' }}</span>
        <CustomSelect
          v-model="hintMode"
          :options="hintModeOptions"
          placeholder="选择提示方式"
        />
      </label>
    </div>

    <ActionReferenceField
      :draft="draft"
      :actions="actions"
      :usage-count="actionUsageCount"
      :key-display-names="keyDisplayNames"
      class="edge-dialog__reference"
    />
  </BaseDialog>
</template>

<style scoped lang="scss">
.edge-dialog__grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--md-sys-spacing-lg);
}

:deep(.edge-dialog) {
  width: min(620px, calc(100vw - 36px));
}

.edge-field {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
}

.edge-field__note {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  font-weight: var(--md-sys-typescale-body-small-weight);
}

.edge-dialog__name {
  grid-column: 1 / -1;
}

.edge-dialog__enabled {
  align-content: start;
}

.edge-dialog__readonly {
  display: flex;
  align-items: center;
  color: var(--md-sys-color-on-surface);
  background: var(--md-sys-color-surface-container-highest);
}

.edge-dialog__reference {
  margin-top: var(--md-sys-spacing-lg);
}

@media (max-width: 920px) {
  .edge-dialog__grid {
    grid-template-columns: 1fr;
  }
}
</style>
