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
.gesture-rule-hotkey-fields__record {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  align-items: center;
  gap: var(--md-sys-spacing-md);
  width: 100%;
  min-height: var(--md-sys-size-field-height);
  padding: 0 var(--md-sys-spacing-lg);
  overflow: hidden;
  border: 0;
  border-bottom: 1px solid var(--md-sys-color-on-surface-variant);
  border-radius: var(--md-sys-shape-corner-extra-small) var(--md-sys-shape-corner-extra-small) 0 0;
  color: var(--md-sys-color-on-surface);
  background: var(--md-sys-color-surface-container-highest);
  font-size: var(--md-sys-typescale-body-large-size);
  line-height: var(--md-sys-typescale-body-large-line-height);
  font-weight: var(--md-sys-typescale-body-large-weight);
  text-align: left;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    border-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    box-shadow var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: color-mix(in srgb, var(--md-sys-color-on-surface) 6%, var(--md-sys-color-surface-container-highest));
  }

  &:focus-visible {
    outline: none;
    border-bottom-color: var(--md-sys-color-primary);
    box-shadow: inset 0 -2px 0 0 var(--md-sys-color-primary);
  }

  &.is-recording {
    border-bottom-color: transparent;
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
  width: 18px;
  height: 18px;
  flex: 0 0 auto;
  color: var(--md-sys-color-primary);
}

.gesture-rule-hotkey-fields__record.is-recording .gesture-rule-hotkey-fields__icon {
  color: var(--md-sys-color-on-tertiary-container);
}
</style>
