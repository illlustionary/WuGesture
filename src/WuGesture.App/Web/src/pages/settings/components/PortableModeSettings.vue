<script setup lang="ts">
import { computed, ref } from 'vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'

const props = withDefaults(
  defineProps<{
    isPortable?: boolean
    dataDirectory?: string
  }>(),
  {
    isPortable: false,
    dataDirectory: ''
  }
)

const emit = defineEmits<{
  'open-data-folder': []
  'request-switch': [enabled: boolean]
}>()

const dataPath = computed(() => props.dataDirectory || '浏览器预览中不可用')
const canToggle = computed(() => Boolean(props.dataDirectory))
const toggleKey = ref(0)

function handleToggleChange(enabled: boolean) {
  emit('request-switch', enabled)
  // Wait for the confirmation dialog: recreate the controlled switch so cancelling leaves it on
  // the current mode instead of showing a toggled state that was never applied.
  toggleKey.value += 1
}
</script>

<template>
  <section class="section-card">
    <div class="portable-mode">
      <div class="portable-mode__toggle">
        <ToggleCheckbox
          :key="toggleKey"
          :model-value="props.isPortable"
          label="启用便携模式"
          :disabled="!canToggle"
          @change="handleToggleChange"
        />
      </div>
      <button
        type="button"
        class="portable-mode__path"
        :disabled="!props.dataDirectory"
        title="在资源管理器中打开配置目录"
        @click="emit('open-data-folder')"
      >
        {{ dataPath }}
      </button>
    </div>
  </section>
</template>

<style scoped lang="scss">
.portable-mode {
  display: grid;
  gap: var(--md-sys-spacing-xs);
}

.portable-mode__toggle {
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container);
}

.portable-mode__path {
  display: block;
  width: 100%;
  padding: 0 var(--md-sys-spacing-md);
  overflow-wrap: anywhere;
  border: 0;
  border-radius: var(--md-sys-shape-corner-small);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  font-family: 'Cascadia Mono', Consolas, monospace;
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  text-align: left;
  cursor: pointer;

  &:hover {
    color: var(--md-sys-color-primary);
    text-decoration: underline;
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }

  &:disabled {
    cursor: default;
    opacity: var(--md-sys-state-disabled-content-opacity);
    text-decoration: none;
  }
}
</style>
