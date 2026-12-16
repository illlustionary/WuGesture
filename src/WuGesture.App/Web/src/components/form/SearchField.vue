<script setup lang="ts">
import { computed, ref } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'

const props = withDefaults(
  defineProps<{
    modelValue?: string
    placeholder?: string
    ariaLabel?: string
  }>(),
  {
    modelValue: '',
    placeholder: '搜索',
    ariaLabel: '搜索'
  }
)

const emit = defineEmits<{
  'update:modelValue': [value: string]
}>()

const input = ref<HTMLInputElement | null>(null)
const hovered = ref(false)
const focused = ref(false)
const hasValue = computed(() => String(props.modelValue ?? '').length > 0)
const expanded = computed(() => hovered.value || focused.value || hasValue.value)

function update(event: Event) {
  emit('update:modelValue', (event.target as HTMLInputElement).value)
}

function focusInput() {
  input.value?.focus()
}

function clear() {
  emit('update:modelValue', '')
  focusInput()
}

function handleEscape() {
  emit('update:modelValue', '')
  input.value?.blur()
}
</script>

<template>
  <div
    class="list-search"
    :class="{ 'is-expanded': expanded }"
    role="search"
    @mouseenter="hovered = true"
    @mouseleave="hovered = false"
    @click="focusInput"
  >
    <AppIcon
      name="search"
      class="list-search__icon"
      aria-hidden="true"
    />
    <input
      ref="input"
      class="list-search__input"
      type="search"
      :value="modelValue"
      :placeholder="placeholder"
      :aria-label="ariaLabel"
      @input="update"
      @focus="focused = true"
      @blur="focused = false"
      @keydown.esc.prevent="handleEscape"
    />
    <button
      v-if="hasValue"
      type="button"
      class="list-search__clear"
      aria-label="清空搜索"
      @mousedown.prevent
      @click.stop="clear"
    >
      <AppIcon
        name="close-alt"
        aria-hidden="true"
      />
    </button>
  </div>
</template>

<style scoped lang="scss">
.list-search {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: var(--md-sys-spacing-sm);
  width: var(--wg-field-height);
  min-height: var(--wg-field-height);
  overflow: hidden;
  border: var(--wg-field-border-width) solid transparent;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  cursor: text;
  transition:
    width var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard),
    padding var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard),
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    border-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    box-shadow var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &.is-expanded {
    justify-content: flex-start;
    width: 260px;
    max-width: 46vw;
    padding: 0 var(--wg-field-padding-inline);
    border-color: var(--wg-field-border-color);
    background: var(--wg-field-surface);
  }

  &.is-expanded:hover {
    background: var(--wg-field-surface-hover);
  }

  &.is-expanded:focus-within {
    border-color: var(--wg-field-border-color-focus);
    box-shadow: var(--wg-field-focus-ring);
  }

  &:hover {
    color: var(--md-sys-color-on-surface);
  }
}

.list-search__icon {
  flex: 0 0 auto;
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
}

.list-search__input {
  flex: 1 1 auto;
  width: 0;
  min-width: 0;
  padding: 0;
  border: 0;
  outline: none;
  opacity: 0;
  background: transparent;
  color: var(--wg-field-color);
  font-family: inherit;
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  transition: opacity var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &::placeholder {
    color: var(--wg-field-placeholder-color);
  }

  &::-webkit-search-cancel-button,
  &::-webkit-search-decoration {
    display: none;
  }
}

.list-search.is-expanded .list-search__input {
  opacity: 1;
}

.list-search__clear {
  display: grid;
  flex: 0 0 auto;
  width: var(--md-sys-spacing-xl);
  height: var(--md-sys-spacing-xl);
  place-items: center;
  padding: 0;
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  cursor: pointer;

  &:hover {
    background: var(--wg-control-hover-surface);
    color: var(--md-sys-color-on-surface);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset-inset);
  }

  svg {
    width: var(--wg-icon-size-sm);
    height: var(--wg-icon-size-sm);
  }
}
</style>
