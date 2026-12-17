<script setup lang="ts">
import { computed } from 'vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import { formatHotkeyKeysText, getHotkeyKeyList } from '@/utils/hotkeyFormatter'

const props = withDefaults(
  defineProps<{
    keysText?: string
    keyDisplayNames?: Record<string, string>
    mode?: 'text' | 'keycaps'
    emptyText?: string
    disabled?: boolean
  }>(),
  {
    keysText: '',
    keyDisplayNames: () => ({}),
    mode: 'text',
    emptyText: '',
    disabled: false
  }
)

const readable = computed(() => formatHotkeyKeysText(props.keysText, props.keyDisplayNames))
const keys = computed(() => getHotkeyKeyList(props.keysText, props.keyDisplayNames))
</script>

<template>
  <HoverBubble
    v-if="readable"
    :text="readable"
    :disabled="disabled"
  >
    <span
      v-if="mode === 'keycaps'"
      class="hotkey-hint__keycaps"
    >
      <span
        v-for="(key, index) in keys"
        :key="`${key}-${index}`"
        class="keycap"
        >{{ key }}</span
      >
    </span>
    <span v-else>{{ readable }}</span>
  </HoverBubble>
  <span
    v-else-if="emptyText"
    class="hotkey-hint__empty"
    >{{ emptyText }}</span
  >
</template>

<style scoped lang="scss">
.hotkey-hint__keycaps {
  display: inline-flex;
  flex-wrap: wrap;
  gap: var(--wg-keycap-gap);
}

.hotkey-hint__empty {
  color: var(--md-sys-color-on-surface-variant);
}
</style>
