<script setup>
import { computed } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import { ACTION_TYPES, OPERATIONS } from '@/constants/gestureEditorOptions'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { formatHotkeyKeysText } from '@/utils/hotkeyFormatter'

const props = defineProps({
  draft: { type: Object, required: true },
  isRecordingHotkey: { type: Function, required: true },
  keyDisplayNames: { type: Object, default: () => ({}) },
  operationOptions: { type: Function, required: true },
  operationModel: { type: Function, required: true }
})

const emit = defineEmits(['record-hotkey', 'update-operation'])

// 只有窗口/音量/亮度才需要「操作」下拉；快捷键用录制按钮，程序用独立字段。
// 这里按类型白名单渲染，避免程序或未知类型误显示成窗口控制选项。
const operationActionTypes = [ACTION_TYPES.window, ACTION_TYPES.volume, ACTION_TYPES.brightness]
const hasOperation = computed(() => operationActionTypes.includes(props.draft.actionType))
</script>

<template>
  <div class="edge-dialog__command">
    <label
      v-if="draft.actionType === ACTION_TYPES.hotkey"
      class="edge-field"
    >
      <span>操作</span>
      <HoverBubble
        style="display: block; width: 100%"
        :text="formatHotkeyKeysText(draft.keysText, keyDisplayNames)"
        :disabled="isRecordingHotkey(draft) || !draft.keysText"
      >
        <button
          type="button"
          class="scope-input hotkey-record-button"
          :class="{ 'is-recording': isRecordingHotkey(draft) }"
          @click="emit('record-hotkey')"
        >
          <AppIcon
            name="keyboard"
            class="hotkey-record-button__icon"
            aria-hidden="true"
          />
          <span>
            {{ isRecordingHotkey(draft) ? '录制中...' : draft.keysText || '点击录制快捷键' }}
          </span>
        </button>
      </HoverBubble>
    </label>

    <label
      v-else-if="hasOperation"
      class="edge-field"
    >
      <span>操作</span>
      <CustomSelect
        :value="operationModel(draft)"
        :options="operationOptions(draft)"
        placeholder="选择操作"
        @change="emit('update-operation', $event)"
      />
    </label>

    <label
      v-if="draft.actionType === ACTION_TYPES.volume && draft.volumeOperation !== OPERATIONS.mute"
      class="edge-field"
    >
      <span>数值</span>
      <input
        v-model.number="draft.amount"
        class="scope-input"
        type="number"
        :min="GESTURE_EDITOR_LIMITS.amount.min"
        :max="GESTURE_EDITOR_LIMITS.amount.max"
      />
    </label>

    <label
      v-if="draft.actionType === ACTION_TYPES.brightness"
      class="edge-field"
    >
      <span>数值</span>
      <input
        v-model.number="draft.amount"
        class="scope-input"
        type="number"
        :min="GESTURE_EDITOR_LIMITS.amount.min"
        :max="GESTURE_EDITOR_LIMITS.amount.max"
      />
    </label>
  </div>
</template>

<style scoped lang="scss">
@use '../../../styles/tokens/state' as *;

.edge-dialog__command {
  display: grid;
  gap: var(--md-sys-spacing-lg);
  margin-top: var(--md-sys-spacing-lg);
}

.edge-field {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
}

.hotkey-record-button {
  @include state-layer(currentColor);

  display: inline-flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  overflow: hidden;
  color: var(--md-sys-color-on-surface);
  text-align: left;
  white-space: nowrap;
  text-overflow: ellipsis;
  cursor: pointer;
  background: var(--md-sys-color-surface-container-highest);

  &__icon {
    flex: 0 0 auto;
    width: var(--wg-icon-size-md);
    height: var(--wg-icon-size-md);
    color: var(--md-sys-color-primary);
  }

  &.is-recording {
    color: var(--md-sys-color-on-error-container);
    background: var(--md-sys-color-error-container);
  }

  &.is-recording &__icon {
    color: var(--md-sys-color-on-error-container);
  }
}
</style>
