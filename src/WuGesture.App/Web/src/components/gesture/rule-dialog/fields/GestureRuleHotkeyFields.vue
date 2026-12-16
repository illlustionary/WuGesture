<script setup>
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import GestureRuleField from './GestureRuleField.vue'
import { formatHotkeyKeysText } from '@/utils/hotkeyFormatter'

defineProps({
  draft: { type: Object, required: true },
  isRecording: { type: Boolean, default: false },
  keyDisplayNames: { type: Object, default: () => ({}) }
})

defineEmits(['record'])
</script>

<template>
  <GestureRuleField label="快捷键">
    <HoverBubble
      style="display: block; width: 100%"
      :text="formatHotkeyKeysText(draft.keysText, keyDisplayNames)"
      :disabled="isRecording || !draft.keysText"
    >
      <button
        type="button"
        class="gesture-rule-hotkey-fields__record"
        :class="{ 'is-recording': isRecording }"
        @click="$emit('record')"
      >
        <AppIcon
          name="keyboard"
          class="gesture-rule-hotkey-fields__icon"
          aria-hidden="true"
        />
        <span class="gesture-rule-hotkey-fields__text">
          {{ isRecording ? '录制中...' : draft.keysText || '点击录制快捷键' }}
        </span>
      </button>
    </HoverBubble>
  </GestureRuleField>
</template>

<style scoped lang="scss">
@use '../../../../styles/tokens/control' as *;

.gesture-rule-hotkey-fields__record {
  @include control-field;

  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  align-items: center;
  gap: var(--md-sys-spacing-md);
  width: 100%;
  min-height: var(--wg-field-height);
  padding: 0 var(--wg-field-padding-inline);
  overflow: hidden;
  text-align: left;
  cursor: pointer;

  &.is-recording {
    border-color: transparent;
    color: var(--md-sys-color-on-tertiary-container);
    background: var(--md-sys-color-tertiary-container);
  }
}

.gesture-rule-hotkey-fields__text {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.gesture-rule-hotkey-fields__icon {
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
  flex: 0 0 auto;
  color: var(--md-sys-color-primary);
}

.gesture-rule-hotkey-fields__record.is-recording .gesture-rule-hotkey-fields__icon {
  color: var(--md-sys-color-on-tertiary-container);
}
</style>
