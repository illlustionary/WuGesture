<script setup lang="ts">
import { computed, ref } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import PickerShell from '@/components/picker/PickerShell.vue'
import { normalizePickerQuery, usePickerList } from '@/composables/usePickerList'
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
  select: [action: ActionPickerAction]
  create: []
}>()

const RECENT_STORAGE_KEY = 'wugesture.action-picker.recent'
const RECENT_LIMIT = 5

const shell = ref<InstanceType<typeof PickerShell> | null>(null)
const recentIds = ref<string[]>(readRecentIds())
const query = ref('')
const normalizedQuery = computed(() => normalizePickerQuery(query.value))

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
    detail: '打开新增动作弹窗，保存后自动选中',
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

const flatItems = computed<PickerItem[]>(() => groups.value.flatMap(group => group.items))

const { activeDescendant, handleKeydown, highlightAt, highlightedIndex, optionId } = usePickerList<PickerItem>({
  open: () => props.open,
  query,
  items: flatItems,
  idPrefix: 'action-picker-option',
  initialIndex: list => selectedHighlightIndex(list),
  queryResetIndex: (value, list) => (value ? firstActionIndex(list) : 0),
  refreshOnOpen: () => {
    recentIds.value = readRecentIds()
  },
  scrollOnOpen: (index, list) => (props.selectedId && list[index]?.action?.id === props.selectedId ? 'center' : null),
  getInputEl: () => shell.value?.inputEl ?? null,
  getResultsEl: () => shell.value?.resultsEl ?? null,
  onChoose: item => choose(item)
})

function selectedHighlightIndex(list: PickerItem[]) {
  const index = list.findIndex(item => item.action?.id === props.selectedId)
  return index >= 0 ? index : 0
}

function firstActionIndex(list: PickerItem[]) {
  // 输入搜索词后默认高亮第一个真实动作，避免回车直接命中首项“新建动作”。
  const index = list.findIndex(item => item.action)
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

function choose(item: PickerItem) {
  if (!item) {
    return
  }

  if (!item.action) {
    emit('create')
    return
  }

  rememberRecent(item.action.id)
  emit('select', item.action)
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
    <PickerShell
      ref="shell"
      :open="open"
      title="选择动作"
      title-id="action-picker-title"
      :show-head="false"
      :show-close="false"
      backdrop-class="action-picker-backdrop"
      panel-class="action-picker-dialog"
      :query="query"
      placeholder="搜索动作或新建..."
      search-label="搜索动作"
      results-id="action-picker-results"
      listbox-label="动作列表"
      :active-descendant="activeDescendant"
      :results="flatItems"
      @update:query="query = $event"
      @keydown="handleKeydown"
      @close="close"
    >
      <template #results>
        <template
          v-for="(group, groupIndex) in groups"
          :key="group.name || `group-${groupIndex}`"
        >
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
              :id="optionId(itemIndex(item))"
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
              @mouseenter="highlightAt(itemIndex(item))"
            >
              <span class="action-picker__item-text">
                <strong>{{ item.title }}</strong>
                <span v-if="item.detail">{{ item.detail }}</span>
              </span>
              <AppIcon
                v-if="item.action?.id === selectedId"
                name="check"
                selected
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
      </template>
    </PickerShell>
  </div>
</template>

<style scoped lang="scss">
:deep(.action-picker-backdrop) {
  place-items: start center;
  padding: min(12vh, 96px) var(--md-sys-spacing-xl) var(--md-sys-spacing-xl);
  background: var(--wg-dialog-scrim-subtle);
}

:deep(.action-picker-dialog) {
  width: min(620px, 100%);
  min-height: 0;
  max-height: min(72vh, 640px);
  padding: 0;
  overflow: hidden;
}

:deep(.action-picker-dialog .picker-shell__results) {
  gap: var(--md-sys-spacing-md);
  max-height: min(60vh, 520px);
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
}

.action-picker__group {
  display: grid;
  gap: var(--wg-dialog-option-gap);

  h3 {
    margin: var(--md-sys-spacing-xs) var(--wg-dialog-option-padding-inline);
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
  min-height: var(--wg-dialog-option-min-height);
  padding: var(--wg-dialog-option-padding-block) var(--wg-dialog-option-padding-inline);
  border: 0;
  border-radius: var(--wg-dialog-option-radius);
  background: var(--wg-dialog-option-surface);
  color: var(--md-sys-color-on-surface);
  text-align: left;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-dialog-option-hover-surface);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset-inset);
  }

  &.is-highlighted,
  &.is-selected {
    background: var(--wg-dialog-option-active-surface);
    color: var(--wg-dialog-option-active-color);

    .action-picker__item-text span {
      color: var(--wg-dialog-option-active-color);
    }
  }

  &.is-selected .action-picker__check {
    color: inherit;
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
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
}

.action-picker__empty {
  margin: 0;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}
</style>
