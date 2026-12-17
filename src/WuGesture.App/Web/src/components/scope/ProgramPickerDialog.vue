<script setup lang="ts">
import { computed, ref } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import PickerShell from '@/components/picker/PickerShell.vue'
import { usePickerList } from '@/composables/usePickerList'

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

const shell = ref<InstanceType<typeof PickerShell> | null>(null)
const query = ref('')
const disabledNames = computed(() => new Set(props.disabledNames))

const {
  activeDescendant,
  handleKeydown,
  highlightAt,
  highlightedIndex,
  optionId,
  results: filteredPrograms
} = usePickerList<ProgramPickerItem>({
  open: () => props.open,
  query,
  items: () => props.programs,
  getSearchText: program => [String(program.name ?? ''), String(program.displayName ?? ''), String(program.path ?? '')],
  isDisabled,
  idPrefix: 'program-picker-option',
  initialIndex: list => selectedIndex(list),
  queryResetIndex: (_value, list) => Math.max(firstEnabledIndex(list), 0),
  getInputEl: () => shell.value?.inputEl ?? null,
  getResultsEl: () => shell.value?.resultsEl ?? null,
  onChoose: program => choose(program)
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

function firstEnabledIndex(list: ProgramPickerItem[]) {
  return list.findIndex(program => !isDisabled(program))
}

function selectedIndex(list: ProgramPickerItem[]) {
  const index = list.findIndex(program => program.name === props.selectedName && !isDisabled(program))
  return index >= 0 ? index : Math.max(firstEnabledIndex(list), 0)
}

function choose(program: ProgramPickerItem | undefined) {
  if (!program || isDisabled(program)) {
    return
  }

  emit('select', program)
}
</script>

<template>
  <div class="program-picker">
    <PickerShell
      ref="shell"
      :open="open"
      title="选择已有程序"
      description="从已添加的程序中选择一个"
      title-id="program-picker-title"
      :show-close="true"
      backdrop-class="program-picker-backdrop"
      panel-class="program-picker-dialog"
      :query="query"
      placeholder="搜索程序名称或路径..."
      search-label="搜索程序"
      results-id="program-picker-results"
      listbox-label="已有程序"
      :active-descendant="activeDescendant"
      :results="filteredPrograms"
      @update:query="query = $event"
      @keydown="handleKeydown"
      @close="emit('close')"
    >
      <template #results>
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
          @mouseenter="highlightAt(index)"
        >
          <span
            class="program-picker__icon"
            aria-hidden="true"
          >
            <img
              v-if="program.icon"
              class="app-icon"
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
            selected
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
      </template>
    </PickerShell>
  </div>
</template>

<style scoped lang="scss">
:deep(.program-picker-backdrop) {
  z-index: 40;
  place-items: start center;
  padding: min(12vh, 96px) var(--md-sys-spacing-xl) var(--md-sys-spacing-xl);
  background: var(--wg-dialog-scrim-subtle);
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

:deep(.program-picker-dialog .picker-shell__results) {
  gap: var(--wg-dialog-option-gap);
  max-height: min(56vh, 480px);
  padding: var(--md-sys-spacing-sm);
}

.program-picker__item {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  gap: var(--md-sys-spacing-md);
  min-height: var(--wg-dialog-option-min-height);
  padding: var(--wg-dialog-option-padding-block) var(--wg-dialog-option-padding-inline);
  align-items: center;
  border: 0;
  border-radius: var(--wg-dialog-option-radius);
  background: var(--wg-dialog-option-surface);
  color: var(--md-sys-color-on-surface);
  text-align: left;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover:not(:disabled) {
    background: var(--wg-dialog-option-hover-surface);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset-inset);
  }

  &.is-highlighted:not(:disabled),
  &.is-selected:not(:disabled) {
    background: var(--wg-dialog-option-active-surface);
    color: var(--wg-dialog-option-active-color);

    .program-picker__text strong,
    .program-picker__text span {
      color: var(--wg-dialog-option-active-color);
    }
  }

  &.is-selected:not(:disabled) .program-picker__check {
    color: inherit;
  }

  &.is-disabled {
    cursor: default;
    opacity: var(--md-sys-state-disabled-content-opacity);
  }
}

/* 与列表行前置图标同一处理：32 无底色块容器 + 24 图标（.app-icon） */
.program-picker__icon {
  display: grid;
  place-items: center;
  width: var(--wg-row-icon-size);
  height: var(--wg-row-icon-size);
  overflow: hidden;
  border-radius: var(--wg-row-icon-radius);
  background: var(--wg-row-icon-surface);
  color: var(--wg-row-icon-color);
}

.program-picker__glyph {
  font-size: var(--wg-row-icon-font-size);
  font-weight: var(--wg-row-icon-font-weight);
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
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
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
