<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'

export interface ProgramPickerItem {
  name: string
  displayName?: string
  path?: string
  icon?: string
}

const props = withDefaults(
  defineProps<{
    open: boolean
    programs: ProgramPickerItem[]
    disabledNames?: string[]
    disabledLabel?: string
    selectedName?: string
  }>(),
  {
    disabledNames: () => [],
    disabledLabel: '已添加',
    selectedName: ''
  }
)

const emit = defineEmits<{
  close: []
  select: [program: ProgramPickerItem]
}>()

const query = ref('')
const input = ref<HTMLInputElement | null>(null)
const results = ref<HTMLElement | null>(null)
const highlightedIndex = ref(0)

const disabledNames = computed(() => new Set(props.disabledNames))
const normalizedQuery = computed(() => query.value.trim().toLocaleLowerCase())
const filteredPrograms = computed(() => {
  if (!normalizedQuery.value) {
    return props.programs
  }

  return props.programs.filter(program => {
    const texts = [String(program.name ?? ''), String(program.displayName ?? ''), String(program.path ?? '')]
    return texts.some(text => text.toLocaleLowerCase().includes(normalizedQuery.value))
  })
})

const firstEnabledIndex = computed(() =>
  filteredPrograms.value.findIndex(program => !disabledNames.value.has(program.name))
)

watch(
  () => props.open,
  open => {
    if (!open) {
      query.value = ''
      highlightedIndex.value = 0
      return
    }

    highlightedIndex.value = selectedIndex()
    nextTick(() => input.value?.focus())
  },
  { immediate: true }
)

watch(normalizedQuery, () => {
  // 搜索后默认落在第一个可选程序上，避免回车选中被禁用的条目。
  highlightedIndex.value = Math.max(firstEnabledIndex.value, 0)
})

function displayName(program: ProgramPickerItem) {
  return String(program.displayName ?? '').trim() || program.name
}

function fallbackGlyph(program: ProgramPickerItem) {
  return (displayName(program) || '?').slice(0, 1).toUpperCase()
}

function isDisabled(program: ProgramPickerItem) {
  return disabledNames.value.has(program.name)
}

function selectedIndex() {
  const index = filteredPrograms.value.findIndex(program => program.name === props.selectedName && !isDisabled(program))
  return index >= 0 ? index : Math.max(firstEnabledIndex.value, 0)
}

function optionId(index: number) {
  return `program-picker-option-${index}`
}

function setHighlightedIndex(index: number) {
  highlightedIndex.value = index

  nextTick(() => {
    results.value?.querySelector(`#${optionId(index)}`)?.scrollIntoView({ block: 'nearest' })
  })
}

function highlight(program: ProgramPickerItem, index: number) {
  if (isDisabled(program)) {
    return
  }

  setHighlightedIndex(index)
}

function moveHighlight(step: number) {
  const count = filteredPrograms.value.length

  if (!count) {
    highlightedIndex.value = -1
    return
  }

  let next = highlightedIndex.value

  for (let attempt = 0; attempt < count; attempt += 1) {
    next = (next + step + count) % count

    if (!isDisabled(filteredPrograms.value[next])) {
      setHighlightedIndex(next)
      return
    }
  }
}

function choose(program: ProgramPickerItem | undefined) {
  if (!program || isDisabled(program)) {
    return
  }

  emit('select', program)
}

function handleKeydown(event: KeyboardEvent) {
  // 输入法组词时方向键和回车交给输入法处理。
  if (event.isComposing || event.target !== input.value) {
    return
  }

  if (event.key === 'ArrowDown') {
    event.preventDefault()
    moveHighlight(1)
    return
  }

  if (event.key === 'ArrowUp') {
    event.preventDefault()
    moveHighlight(-1)
    return
  }

  if (event.key === 'Enter') {
    event.preventDefault()
    choose(filteredPrograms.value[highlightedIndex.value])
  }
}
</script>

<template>
  <div class="program-picker">
    <BaseDialog
      :open="open"
      title="选择已有程序"
      description="从已添加的程序中选择一个"
      title-id="program-picker-title"
      :show-close="true"
      :show-actions="false"
      backdrop-class="program-picker-backdrop"
      panel-class="program-picker-dialog"
      @close="emit('close')"
    >
      <div class="program-picker__search">
        <AppIcon
          name="search"
          class="program-picker__search-icon"
          aria-hidden="true"
        />
        <input
          ref="input"
          v-model="query"
          class="program-picker__input"
          type="search"
          placeholder="搜索程序名称或路径..."
          aria-label="搜索程序"
          role="combobox"
          aria-autocomplete="list"
          aria-controls="program-picker-results"
          aria-expanded="true"
          :aria-activedescendant="filteredPrograms[highlightedIndex] ? optionId(highlightedIndex) : undefined"
          @keydown="handleKeydown"
        />
        <span class="program-picker__esc">Esc</span>
      </div>

      <div
        id="program-picker-results"
        ref="results"
        class="program-picker__results"
        role="listbox"
        aria-label="已有程序"
      >
        <button
          v-for="(program, index) in filteredPrograms"
          :id="optionId(index)"
          :key="program.name"
          type="button"
          class="program-picker__item"
          :class="{
            'is-highlighted': highlightedIndex === index,
            'is-selected': program.name === selectedName,
            'is-disabled': isDisabled(program)
          }"
          role="option"
          :aria-selected="highlightedIndex === index"
          :aria-disabled="isDisabled(program)"
          :disabled="isDisabled(program)"
          @click="choose(program)"
          @mouseenter="highlight(program, index)"
        >
          <span
            class="program-picker__icon"
            aria-hidden="true"
          >
            <img
              v-if="program.icon"
              class="program-picker__icon-image"
              :src="program.icon"
              alt=""
            />
            <span
              v-else
              class="program-picker__glyph"
            >
              {{ fallbackGlyph(program) }}
            </span>
          </span>
          <span class="program-picker__text">
            <strong>{{ displayName(program) }}</strong>
            <span>{{ program.path || '未设置路径' }}</span>
          </span>
          <span
            v-if="isDisabled(program)"
            class="program-picker__state"
          >
            {{ disabledLabel }}
          </span>
          <AppIcon
            v-else-if="program.name === selectedName"
            name="check"
            class="program-picker__check"
            aria-hidden="true"
          />
        </button>

        <p
          v-if="filteredPrograms.length === 0"
          class="program-picker__empty"
        >
          没有匹配的程序。
        </p>
      </div>
    </BaseDialog>
  </div>
</template>

<style scoped lang="scss">
:deep(.program-picker-backdrop) {
  z-index: 40;
  place-items: start center;
  padding: min(12vh, 96px) var(--md-sys-spacing-xl) var(--md-sys-spacing-xl);
  background: var(--md-sys-color-scrim);
}

:deep(.program-picker-dialog) {
  width: min(560px, 100%);
  min-height: 0;
  max-height: min(72vh, 640px);
  padding: 0;
  overflow: hidden;
}

:deep(.program-picker-dialog .base-dialog__head) {
  padding: var(--md-sys-spacing-lg) var(--md-sys-spacing-lg) 0;
}

:deep(.program-picker-dialog .base-dialog__body) {
  min-height: 0;
  margin-top: 0;
  overflow: hidden;
}

.program-picker__search {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-height: 56px;
  padding: 0 var(--md-sys-spacing-lg);
  border-bottom: 1px solid var(--md-sys-color-outline-variant);
  color: var(--md-sys-color-on-surface-variant);
}

.program-picker__search-icon {
  flex: 0 0 auto;
  width: 20px;
  height: 20px;
}

.program-picker__input {
  flex: 1;
  min-width: 0;
  min-height: 44px;
  padding: 0;
  border: 0;
  outline: 0;
  background: transparent;
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-body-large-size);
  line-height: var(--md-sys-typescale-body-large-line-height);

  &::placeholder {
    color: var(--md-sys-color-on-surface-variant);
  }
}

.program-picker__esc {
  flex: 0 0 auto;
  padding: 2px 6px;
  border: 1px solid var(--md-sys-color-outline-variant);
  border-radius: var(--md-sys-shape-corner-extra-small);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
}

.program-picker__results {
  display: grid;
  gap: 2px;
  max-height: min(56vh, 480px);
  overflow-y: auto;
  overscroll-behavior: contain;
  padding: var(--md-sys-spacing-sm);
}

.program-picker__item {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  gap: var(--md-sys-spacing-md);
  min-height: 56px;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  align-items: center;
  border: 0;
  border-radius: var(--md-sys-shape-corner-small);
  background: transparent;
  color: var(--md-sys-color-on-surface);
  text-align: left;
  cursor: pointer;
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover:not(:disabled),
  &.is-highlighted:not(:disabled) {
    background: var(--md-sys-color-surface-container-high);
  }

  &.is-selected {
    background: var(--md-sys-color-secondary-container);
  }

  &.is-disabled {
    cursor: default;
    opacity: 0.55;
  }
}

.program-picker__icon {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  overflow: hidden;
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container-high);
  color: var(--md-sys-color-primary);
}

.program-picker__icon-image {
  width: 24px;
  height: 24px;
  object-fit: contain;
}

.program-picker__glyph {
  font-size: var(--md-sys-typescale-title-small-size);
  font-weight: var(--md-sys-typescale-title-small-weight);
}

.program-picker__text {
  display: grid;
  min-width: 0;
  gap: 2px;

  strong,
  span {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  strong {
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
    font-weight: 500;
  }

  span {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }
}

.program-picker__state {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
  white-space: nowrap;
}

.program-picker__check {
  width: 20px;
  height: 20px;
  color: var(--md-sys-color-primary);
}

.program-picker__empty {
  padding: var(--md-sys-spacing-xl);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  text-align: center;
}
</style>
