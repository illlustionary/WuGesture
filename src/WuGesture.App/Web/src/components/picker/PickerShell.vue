<script setup lang="ts">
import { ref } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'

type ClassBinding = string | unknown[] | Record<string, unknown>

const props = withDefaults(
  defineProps<{
    open: boolean
    title: string
    description?: string
    titleId: string
    showHead?: boolean
    showClose?: boolean
    backdropClass?: ClassBinding
    panelClass?: ClassBinding
    query?: string
    placeholder?: string
    searchLabel: string
    resultsId: string
    listboxLabel: string
    activeDescendant?: string
    results?: unknown[]
    emptyText?: string
  }>(),
  {
    description: '',
    showHead: true,
    showClose: true,
    backdropClass: '',
    panelClass: '',
    query: '',
    placeholder: '',
    activeDescendant: undefined,
    results: () => [],
    emptyText: ''
  }
)

const emit = defineEmits<{
  close: []
  'update:query': [value: string]
  keydown: [event: KeyboardEvent]
}>()

const inputEl = ref<HTMLInputElement | null>(null)
const resultsEl = ref<HTMLElement | null>(null)

function handleInput(event: Event) {
  emit('update:query', (event.target as HTMLInputElement).value)
}

defineExpose({
  inputEl,
  resultsEl
})
</script>

<template>
  <BaseDialog
    :open="props.open"
    :title="props.title"
    :description="props.description"
    :title-id="props.titleId"
    :show-head="props.showHead"
    :show-close="props.showClose"
    :show-actions="false"
    :backdrop-class="props.backdropClass"
    :panel-class="props.panelClass"
    @close="emit('close')"
  >
    <div class="picker-shell__search">
      <AppIcon
        name="search"
        class="picker-shell__search-icon"
        aria-hidden="true"
      />
      <input
        ref="inputEl"
        :value="props.query"
        class="picker-shell__input"
        type="search"
        :placeholder="props.placeholder"
        :aria-label="props.searchLabel"
        role="combobox"
        aria-autocomplete="list"
        :aria-controls="props.resultsId"
        aria-expanded="true"
        :aria-activedescendant="props.activeDescendant"
        @input="handleInput"
        @keydown="emit('keydown', $event)"
      />
      <span class="picker-shell__esc">Esc</span>
    </div>

    <div
      :id="props.resultsId"
      ref="resultsEl"
      class="picker-shell__results"
      role="listbox"
      :aria-label="props.listboxLabel"
    >
      <slot name="results" />
      <p
        v-if="props.emptyText && props.results.length === 0"
        class="picker-shell__empty"
      >
        {{ props.emptyText }}
      </p>
    </div>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.base-dialog__body) {
  min-height: 0;
  margin-top: 0;
  overflow: hidden;
}

.picker-shell__search {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-height: calc(var(--wg-field-height) + 2 * var(--md-sys-spacing-sm));
  padding: 0 var(--wg-field-padding-inline);
  border-bottom: 1px solid var(--md-sys-color-outline-variant);
  color: var(--md-sys-color-on-surface-variant);
}

.picker-shell__search-icon {
  flex: 0 0 auto;
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
}

.picker-shell__input {
  flex: 1;
  min-width: 0;
  min-height: var(--wg-field-height);
  padding: 0;
  border: 0;
  outline: 0;
  background: transparent;
  color: var(--wg-field-color);
  font-size: var(--wg-field-font-size);
  line-height: var(--wg-field-line-height);

  &::placeholder {
    color: var(--wg-field-placeholder-color);
  }
}

.picker-shell__esc {
  flex: 0 0 auto;
  padding: 2px 6px;
  border: 1px solid var(--md-sys-color-outline-variant);
  border-radius: var(--md-sys-shape-corner-extra-small);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
}

.picker-shell__results {
  display: grid;
  overflow-y: auto;
  overscroll-behavior: contain;
}

.picker-shell__empty {
  margin: 0;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}
</style>
