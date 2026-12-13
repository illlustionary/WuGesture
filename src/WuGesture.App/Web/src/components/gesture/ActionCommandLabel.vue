<script setup lang="ts">
import { computed } from 'vue'
import HotkeyHint from './HotkeyHint.vue'
import { ACTION_TYPES } from '@/constants/gestureEditorOptions'
import { getActionLabel } from '@/utils/gestureEditorFormatters'
import { normalizeActionType } from '@/utils/gestureEditorNormalizers'

const props = withDefaults(
  defineProps<{
    source?: Record<string, unknown> | null
    keyDisplayNames?: Record<string, string>
    emptyText?: string
  }>(),
  {
    source: null,
    keyDisplayNames: () => ({}),
    emptyText: ''
  }
)

const label = computed(() => props.emptyText || getActionLabel(props.source, props.keyDisplayNames))
const keysText = computed(() => String(props.source?.keysText ?? ''))
const isWindowAction = computed(() => normalizeActionType(props.source?.actionType) === ACTION_TYPES.window)
</script>

<template>
  <span
    v-if="isWindowAction"
    class="keycap keycap--subtle"
    >{{ label }}</span
  >
  <HotkeyHint
    v-else
    mode="keycaps"
    :keys-text="keysText"
    :key-display-names="keyDisplayNames"
    :empty-text="label"
  />
</template>
