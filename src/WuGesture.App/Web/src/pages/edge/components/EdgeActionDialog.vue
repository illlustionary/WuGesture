<script setup>
import { computed } from 'vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import GestureRuleProgramFields from '@/components/gesture/rule-dialog/fields/GestureRuleProgramFields.vue'
import ActionReferenceField from '@/components/gesture/ActionReferenceField.vue'
import EdgeActionCommandFields from './EdgeActionCommandFields.vue'
import { ACTION_TYPES, EDGE_TRIGGER_TYPES, getEdgeActionTypeOptions } from '@/constants/gestureEditorOptions'
import { getEdgeMouseButtonLabel } from '@/utils/gestureEditorFormatters'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'

const props = defineProps({
  open: { type: Boolean, required: true },
  draft: { type: Object, required: true },
  isRecordingHotkey: { type: Function, required: true },
  keyDisplayNames: { type: Object, default: () => ({}) },
  actions: { type: Array, default: () => [] },
  actionUsageCount: { type: Number, default: 0 },
  title: { type: String, required: true },
  operationOptions: { type: Function, required: true },
  operationModel: { type: Function, required: true }
})

const emit = defineEmits(['close', 'record-hotkey', 'update-operation', 'select-program', 'open-application-folder'])

const actionTypeOptions = computed(() => getEdgeActionTypeOptions(props.draft.triggerType))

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
          placeholder="留空则显示命令摘要，例如：任务视图"
        />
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

      <label class="edge-field">
        <span>命令类型</span>
        <CustomSelect
          v-model="draft.actionType"
          :options="actionTypeOptions"
          placeholder="选择命令类型"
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

    <EdgeActionCommandFields
      :draft="draft"
      :is-recording-hotkey="isRecordingHotkey"
      :key-display-names="keyDisplayNames"
      :operation-options="operationOptions"
      :operation-model="operationModel"
      @record-hotkey="emit('record-hotkey')"
      @update-operation="emit('update-operation', $event)"
    />

    <GestureRuleProgramFields
      v-if="draft.actionType === ACTION_TYPES.program"
      :draft="draft"
      class="edge-dialog__program"
      @select-program="emit('select-program')"
      @open-application-folder="emit('open-application-folder', $event)"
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

.edge-dialog__program {
  margin-top: var(--md-sys-spacing-lg);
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
