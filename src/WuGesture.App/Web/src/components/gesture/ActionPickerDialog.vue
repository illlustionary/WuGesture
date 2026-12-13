<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import { getActionLabel } from '@/utils/gestureEditorFormatters'

export interface ActionPickerAction {
  id: string
  name?: string
  [key: string]: unknown
}

interface PickerItem {
  key: string
  action: ActionPickerAction | null
  title: string
  detail: string
  searchText: string
}

interface PickerGroup {
  name: string
  items: PickerItem[]
}

const props = withDefaults(
  defineProps<{
    open: boolean
    actions: ActionPickerAction[]
    keyDisplayNames?: Record<string, string>
    selectedId?: string
  }>(),
  {
    keyDisplayNames: () => ({}),
    selectedId: ''
  }
)

const emit = defineEmits<{
  close: []
  select: [action: ActionPickerAction | null]
}>()

const RECENT_STORAGE_KEY = 'wugesture.action-picker.recent'
const RECENT_LIMIT = 5

const query = ref('')
const input = ref<HTMLInputElement | null>(null)
const results = ref<HTMLElement | null>(null)
const highlightedIndex = ref(0)
const recentIds = ref<string[]>(readRecentIds())

const normalizedQuery = computed(() => query.value.trim().toLocaleLowerCase())
const actionMap = computed(() => new Map(props.actions.map(action => [action.id, action])))
const recentActions = computed(() =>
  recentIds.value
    .map(id => actionMap.value.get(id))
    .filter((action): action is ActionPickerAction => Boolean(action))
    .slice(0, RECENT_LIMIT)
)

const filteredActions = computed(() => {
  if (!normalizedQuery.value) {
    return props.actions
  }

  return props.actions.filter(action => {
    const name = String(action.name ?? '')
    const label = getActionLabel(action, props.keyDisplayNames)
    return (
      name.toLocaleLowerCase().includes(normalizedQuery.value) ||
      label.toLocaleLowerCase().includes(normalizedQuery.value)
    )
  })
})

const groups = computed<PickerGroup[]>(() => {
  const newItem: PickerItem = {
    key: '__new__',
    action: null,
    title: '＋ 新建动作',
    detail: '修改名称或命令后保存，会作为新动作加入动作库',
    searchText: '新建动作 新动作'
  }

  if (normalizedQuery.value) {
    return [
      { name: '', items: [newItem] },
      { name: '动作库', items: filteredActions.value.map(toPickerItem) }
    ]
  }

  const recent = recentActions.value
  const recentKeys = new Set(recent.map(action => action.id))
  return [
    { name: '', items: [newItem] },
    ...(recent.length > 0 ? [{ name: '最近使用', items: recent.map(toPickerItem) }] : []),
    {
      name: '全部动作',
      items: filteredActions.value.filter(action => !recentKeys.has(action.id)).map(toPickerItem)
    }
  ]
})

const flatItems = computed(() => groups.value.flatMap(group => group.items))
const highlightedItem = computed(() => flatItems.value[highlightedIndex.value] ?? null)
const activeDescendant = computed(() => (highlightedItem.value ? optionId(highlightedItem.value) : undefined))

watch(
  () => props.open,
  open => {
    if (!open) {
      query.value = ''
      highlightedIndex.value = 0
      return
    }

    recentIds.value = readRecentIds()
    highlightedIndex.value = selectedHighlightIndex()
    nextTick(() => input.value?.focus())
  },
  { immediate: true }
)

watch(normalizedQuery, () => {
  // 输入搜索词后默认高亮第一个真实动作，避免回车直接命中首项“新建动作”。
  highlightedIndex.value = normalizedQuery.value ? firstActionIndex() : 0
})

function selectedHighlightIndex() {
  const index = flatItems.value.findIndex(item => item.action?.id === props.selectedId)
  return index >= 0 ? index : 0
}

function firstActionIndex() {
  const index = flatItems.value.findIndex(item => item.action)
  return index >= 0 ? index : 0
}

function toPickerItem(action: ActionPickerAction): PickerItem {
  const label = getActionLabel(action, props.keyDisplayNames)
  const name = String(action.name ?? '').trim()
  return {
    key: action.id,
    action,
    title: name || label,
    detail: name && label !== name ? label : '',
    searchText: `${name} ${label}`
  }
}

function itemIndex(item: PickerItem) {
  return flatItems.value.indexOf(item)
}

function optionId(item: PickerItem) {
  return `action-picker-option-${itemIndex(item)}`
}

function setHighlightedIndex(index: number) {
  highlightedIndex.value = index

  nextTick(() => {
    const item = flatItems.value[index]

    if (item) {
      results.value?.querySelector(`#${optionId(item)}`)?.scrollIntoView({ block: 'nearest' })
    }
  })
}

function moveHighlight(step: number) {
  const count = flatItems.value.length

  if (!count) {
    highlightedIndex.value = -1
    return
  }

  const current = highlightedIndex.value
  const next = current < 0 ? (step > 0 ? 0 : count - 1) : (current + step + count) % count
  setHighlightedIndex(next)
}

function highlightItem(item: PickerItem) {
  const index = itemIndex(item)

  if (index < 0 || index === highlightedIndex.value) {
    return
  }

  setHighlightedIndex(index)
}

function choose(item: PickerItem) {
  if (!item) {
    return
  }

  if (!item.action) {
    emit('select', null)
    return
  }

  rememberRecent(item.action.id)
  emit('select', item.action)
}

function handleKeydown(event: KeyboardEvent) {
  // 输入法组词时方向键和回车交给输入法处理。
  if (event.isComposing) {
    return
  }

  if (event.target !== input.value) {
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
    const item = highlightedItem.value

    if (!item) {
      return
    }

    event.preventDefault()
    choose(item)
  }
}

function rememberRecent(actionId: string) {
  const next = [actionId, ...recentIds.value.filter(id => id !== actionId)].slice(0, RECENT_LIMIT)
  recentIds.value = next
  writeRecentIds(next)
}

function close() {
  emit('close')
}

function readRecentIds(): string[] {
  if (typeof localStorage === 'undefined') {
    return []
  }

  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(RECENT_STORAGE_KEY) ?? '[]')
    return Array.isArray(parsed) ? parsed.map(value => String(value ?? '').trim()).filter(Boolean) : []
  } catch {
    return []
  }
}

function writeRecentIds(ids: string[]) {
  if (typeof localStorage === 'undefined') {
    return
  }

  try {
    localStorage.setItem(RECENT_STORAGE_KEY, JSON.stringify(ids))
  } catch {
    // localStorage 不可写（隐私模式/配额）时只影响“最近使用”，不影响选择动作。
  }
}
</script>

<template>
  <div class="action-picker">
    <BaseDialog
      :open="open"
      title="选择动作"
      title-id="action-picker-title"
      :show-close="false"
      :show-actions="false"
      backdrop-class="action-picker-backdrop"
      panel-class="action-picker-dialog"
      @close="close"
    >
      <div class="action-picker__search">
        <AppIcon
          name="search"
          class="action-picker__search-icon"
          aria-hidden="true"
        />
        <input
          ref="input"
          v-model="query"
          class="action-picker__input"
          type="search"
          placeholder="搜索动作或新建..."
          aria-label="搜索动作"
          role="combobox"
          aria-autocomplete="list"
          aria-controls="action-picker-results"
          aria-expanded="true"
          :aria-activedescendant="activeDescendant"
          @keydown="handleKeydown"
        />
        <span class="action-picker__esc">Esc</span>
      </div>

      <div
        id="action-picker-results"
        ref="results"
        class="action-picker__results"
        role="listbox"
        aria-label="动作列表"
      >
        <template
          v-for="(group, groupIndex) in groups"
          :key="group.name || `group-${groupIndex}`"
        >
          <div
            v-if="groupIndex > 0"
            class="action-picker__divider"
            role="separator"
          />
          <section
            v-if="group.items.length > 0 || group.name"
            class="action-picker__group"
            role="group"
            :aria-labelledby="group.name ? `action-picker-group-${groupIndex}` : undefined"
          >
            <h3
              v-if="group.name"
              :id="`action-picker-group-${groupIndex}`"
            >
              {{ group.name }}
            </h3>
            <button
              v-for="item in group.items"
              :id="optionId(item)"
              :key="item.key"
              type="button"
              class="action-picker__item"
              :class="{
                'is-highlighted': highlightedIndex === itemIndex(item),
                'action-picker__item--new': !item.action,
                'is-selected': item.action?.id === selectedId
              }"
              role="option"
              :aria-selected="highlightedIndex === itemIndex(item)"
              @click="choose(item)"
              @mouseenter="highlightItem(item)"
            >
              <span class="action-picker__item-text">
                <strong>{{ item.title }}</strong>
                <span v-if="item.detail">{{ item.detail }}</span>
              </span>
              <AppIcon
                v-if="item.action?.id === selectedId"
                name="check"
                class="action-picker__check"
                aria-hidden="true"
              />
            </button>
            <p
              v-if="group.name && group.items.length === 0"
              class="action-picker__empty"
            >
              没有匹配的动作。
            </p>
          </section>
        </template>
      </div>
    </BaseDialog>
  </div>
</template>

<style scoped lang="scss">
:deep(.action-picker-backdrop) {
  place-items: start center;
  padding: min(12vh, 96px) var(--md-sys-spacing-xl) var(--md-sys-spacing-xl);
  background: var(--md-sys-color-scrim);
}

:deep(.action-picker-dialog) {
  width: min(620px, 100%);
  min-height: 0;
  max-height: min(72vh, 640px);
  padding: 0;
  overflow: hidden;
}

:deep(.action-picker-dialog .base-dialog__head) {
  display: none;
}

:deep(.action-picker-dialog .base-dialog__body) {
  min-height: 0;
  margin-top: 0;
  overflow: hidden;
}

.action-picker__search {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-height: 56px;
  padding: 0 var(--md-sys-spacing-lg);
  border-bottom: 1px solid var(--md-sys-color-outline-variant);
  color: var(--md-sys-color-on-surface-variant);
}

.action-picker__search-icon {
  flex: 0 0 auto;
  width: 20px;
  height: 20px;
}

.action-picker__input {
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

.action-picker__esc {
  flex: 0 0 auto;
  padding: 2px 6px;
  border: 1px solid var(--md-sys-color-outline-variant);
  border-radius: var(--md-sys-shape-corner-extra-small);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
}

.action-picker__results {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  max-height: min(60vh, 520px);
  overflow-y: auto;
  overscroll-behavior: contain;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
}

.action-picker__divider {
  height: 1px;
  margin: var(--md-sys-spacing-xs) var(--md-sys-spacing-sm);
  background: var(--md-sys-color-outline-variant);
}

.action-picker__group {
  display: grid;
  gap: 2px;

  h3 {
    margin: var(--md-sys-spacing-xs) var(--md-sys-spacing-sm);
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-label-medium-size);
    line-height: var(--md-sys-typescale-label-medium-line-height);
    font-weight: var(--md-sys-typescale-label-medium-weight);
  }
}

.action-picker__item {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
  width: 100%;
  min-height: 48px;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border: 0;
  border-radius: var(--md-sys-shape-corner-small);
  background: transparent;
  color: var(--md-sys-color-on-surface);
  text-align: left;
  cursor: pointer;
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--md-sys-color-surface-container);
  }

  &:focus-visible {
    outline: 2px solid var(--md-sys-color-primary);
    outline-offset: -2px;
  }

  &.is-highlighted {
    background: var(--md-sys-color-secondary-container);
    color: var(--md-sys-color-on-secondary-container);

    .action-picker__item-text span {
      color: var(--md-sys-color-on-secondary-container);
    }
  }

  &.is-selected .action-picker__check {
    color: var(--md-sys-color-primary);
  }
}

.action-picker__item--new {
  color: var(--md-sys-color-primary);
}

.action-picker__item-text {
  display: grid;
  min-width: 0;
  gap: 2px;

  strong,
  span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  strong {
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

.action-picker__check {
  flex: 0 0 auto;
  width: 18px;
  height: 18px;
}

.action-picker__empty {
  margin: 0;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}
</style>
