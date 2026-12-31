<script setup>
import { computed, nextTick, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import AppShell from '@/components/layout/AppShell.vue'
import ActionCommandLabel from '@/components/gesture/ActionCommandLabel.vue'
import ActionDialog from '@/components/gesture/ActionDialog.vue'
import SearchField from '@/components/form/SearchField.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import RulesSection from '@/components/rules/RulesSection.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorNavigation } from '@/gestureEditor/modules/useGestureEditorNavigation'
import { ACTION_TYPES, EDGE_TRIGGER_TYPES, SCOPE_KINDS } from '@/constants/gestureEditorOptions'
import { normalizeActionType, getEdgeActionKey } from '@/utils/normalizers'
import { getEdgeActionLabel } from '@/utils/gestureEditorFormatters'
import { findExtension, getExtensionDisplayName } from '@/utils/extensions'
import { isActionCommandEmpty, createActionDraft } from '@/utils/gestureActionLibrary'
import { formatListCount } from '@/utils/listCount'
import { matchesSearchQuery, normalizeSearchQuery } from '@/utils/listSearch'
import ActionUsageDialog from './components/ActionUsageDialog.vue'

const editor = useGestureEditorContext()
const navigation = useGestureEditorNavigation()
const router = useRouter()
const dialogOpen = ref(false)
const draft = reactive(createActionDraft())
const usageDialogOpen = ref(false)
const usageAction = ref(null)
const searchValue = ref('')
const searchQuery = computed(() => normalizeSearchQuery(searchValue.value))
const isFiltering = computed(() => searchQuery.value.length > 0)
const filteredActions = computed(() => {
  if (!isFiltering.value) {
    return editor.state.actions
  }

  return editor.state.actions.filter(action =>
    matchesSearchQuery(
      [
        editor.getActionDisplayName(action),
        editor.getActionLabel(action),
        isExtensionAction(action) ? extensionSourceName(action) : ''
      ],
      searchQuery.value
    )
  )
})

function isExtensionAction(action) {
  return normalizeActionType(action?.actionType) === ACTION_TYPES.extension
}

function extensionSourceName(action) {
  const extension = findExtension(editor.state.extensions, action?.extensionId)
  return extension ? getExtensionDisplayName(extension) : String(action?.extensionId ?? '').trim() || '未知扩展'
}
// 卡片头不再重复「动作列表」：页面标题已是「动作库」，这里只给计数摘要。
const actionCountSummary = computed(() =>
  formatListCount({
    total: editor.state.actions.length,
    shown: filteredActions.value.length,
    unit: '个动作'
  })
)

const usageItems = computed(() => {
  if (!usageAction.value) {
    return []
  }

  const { rules, edgeActions } = editor.getActionReferences(usageAction.value.id)
  return [
    ...rules.map(rule => ({
      key: `rule:${rule.id}`,
      type: 'rule',
      target: rule,
      title: editor.getActionDisplayName(rule) || '未命名规则',
      detail: `${scopeLabel(rule)} · ${editor.getGestureMnemonic(rule) || '未录制手势'}`
    })),
    ...edgeActions.map(action => ({
      key: `edge:${getEdgeActionKey(action)}`,
      type: 'edge',
      target: action,
      title: editor.getActionDisplayName(action) || getEdgeActionLabel(action),
      detail: getEdgeActionLabel(action)
    }))
  ]
})

function openCreate() {
  Object.assign(draft, createActionDraft())
  dialogOpen.value = true
}

function openEdit(action) {
  Object.assign(draft, createActionDraft(), action, {
    programArguments: [...(action.programArguments ?? [])]
  })
  dialogOpen.value = true
}

function commitDraft() {
  if (isActionCommandEmpty(draft)) {
    return null
  }

  const action = editor.saveAction(draft, { immediate: true })
  if (action) {
    draft.id = action.id
    draft.name = String(action.name ?? '')
  }
  return action
}

function closeDialog() {
  commitDraft()
  dialogOpen.value = false
}

function rename(action, event) {
  const value = String(event.target.value ?? '').trim()
  const currentName = String(action.name ?? '').trim()
  if (value && value === currentName) {
    event.target.value = currentName
    return
  }

  const resolvedName = value || editor.getDefaultActionName(action)
  action.name = resolvedName
  event.target.value = resolvedName
  editor.saveAction(action, { immediate: true })
}

function remove(action) {
  if (editor.removeAction(action)) {
    editor.setMessage('已删除动作。', 'success')
    return
  }

  editor.setMessage('该动作仍被手势或边缘操作引用，请先解除引用后再删除。', 'error')
}

function recordHotkey(target) {
  editor.startRecording(target)
}

function openUsage(action) {
  if (editor.getActionUsageCount(action.id) === 0) {
    return
  }

  usageAction.value = action
  usageDialogOpen.value = true
}

function closeUsage() {
  usageDialogOpen.value = false
  usageAction.value = null
}

async function openUsageItem(item) {
  closeUsage()

  if (item.type === 'rule') {
    editor.setActiveScope(item.target.scopeKind)
    if (item.target.scopeKind !== SCOPE_KINDS.global) {
      editor.selectScope(item.target.scopeKind, item.target.scopeName)
    }
    await navigation.navigateToScope(item.target.scopeKind, item.target.scopeName)
    await nextTick()
    editor.openEditRule(item.target.id)
    return
  }

  const routeName = {
    [EDGE_TRIGGER_TYPES.corner]: 'edge-corner',
    [EDGE_TRIGGER_TYPES.friction]: 'edge-friction',
    [EDGE_TRIGGER_TYPES.wheel]: 'edge-wheel',
    [EDGE_TRIGGER_TYPES.click]: 'edge-click'
  }[item.target.triggerType]

  if (!routeName) {
    return
  }

  await router.push({
    name: routeName,
    query: { open: getEdgeActionKey(item.target) }
  })
}

function scopeLabel(rule) {
  if (rule.scopeKind === SCOPE_KINDS.category) {
    return `分类 · ${rule.scopeName}`
  }

  if (rule.scopeKind === SCOPE_KINDS.app) {
    return `程序 · ${rule.scopeName}`
  }

  return '全局'
}
</script>

<template>
  <AppShell
    title="动作库"
    description="集中管理可被手势和边缘操作复用的命令"
    layout-class="page-shell__grid--single page-shell__grid--editor"
  >
    <template #actions>
      <AppButton
        variant="filled"
        @click="openCreate"
      >
        <template #leading>
          <AppIcon name="add" />
        </template>
        添加动作
      </AppButton>
    </template>

    <template #right>
      <section class="rules-panel">
        <RulesSection
          title=""
          :summary="actionCountSummary"
          flex
        >
          <template #actions>
            <SearchField
              v-model="searchValue"
              aria-label="搜索动作"
              placeholder="搜索动作或命令"
            />
          </template>

          <div
            class="action-table"
            data-list-table
          >
            <header
              class="action-table__head"
              data-list-head
            >
              <span class="action-table__head-name">名称</span>
              <span class="action-table__head-command">命令</span>
              <span class="action-table__head-usage">引用</span>
              <span class="action-table__head-actions" />
            </header>

            <div class="action-table__body">
              <div
                v-if="filteredActions.length > 0"
                class="action-table__rows"
              >
                <div
                  v-for="action in filteredActions"
                  :key="action.id"
                  class="action-table__row"
                  data-list-row
                  @dblclick="openEdit(action)"
                >
                  <input
                    :value="editor.getActionDisplayName(action)"
                    class="action-table__cell--name inline-name-field"
                    placeholder="名称"
                    spellcheck="false"
                    @blur="rename(action, $event)"
                  />
                  <button
                    type="button"
                    class="action-table__cell command-button"
                    data-list-command
                    @click="openEdit(action)"
                  >
                    <span
                      v-if="isExtensionAction(action)"
                      class="action-table__source"
                      data-action-source="extension"
                    >
                      <span class="action-table__source-badge">扩展</span>
                      <span class="action-table__source-name">{{ extensionSourceName(action) }}</span>
                    </span>
                    <ActionCommandLabel
                      :source="action"
                      :key-display-names="editor.keyDisplayNames"
                    />
                  </button>
                  <AppButton
                    variant="tonal"
                    size="sm"
                    class="action-table__usage"
                    :disabled="editor.getActionUsageCount(action.id) === 0"
                    :title="editor.getActionUsageCount(action.id) > 0 ? '查看引用位置' : '尚未被引用'"
                    @click.stop="openUsage(action)"
                  >
                    {{ editor.getActionUsageCount(action.id) }} 处
                  </AppButton>
                  <div class="action-table__cell action-table__actions">
                    <IconActionButton
                      icon="delete"
                      label="删除动作"
                      tone="danger"
                      data-row-action="danger"
                      @click.stop="remove(action)"
                    />
                  </div>
                </div>
              </div>

              <EmptyState
                v-else-if="isFiltering"
                variant="compact"
                class="action-table__empty"
                title="没有匹配的动作"
                description="换个名称或命令关键词试试。"
              />

              <EmptyState
                v-else
                variant="compact"
                class="action-table__empty"
                title="动作库还是空的"
                description="新建手势或边缘操作时会自动保存动作，也可以点击右上角手动新增。"
              />
            </div>
          </div>
        </RulesSection>
      </section>
    </template>
  </AppShell>

  <ActionDialog
    :open="dialogOpen"
    :draft="draft"
    :key-display-names="editor.keyDisplayNames"
    :window-operations="editor.windowOperations"
    :volume-operations="editor.volumeOperations"
    :brightness-operations="editor.brightnessOperations"
    :usage-count="editor.getActionUsageCount(draft.id)"
    :is-recording-hotkey="editor.isRecordingHotkey"
    @close="closeDialog"
    @save="commitDraft"
    @record-hotkey="recordHotkey"
    @select-program="editor.openEdgeProgramPicker(draft)"
    @open-application-folder="editor.openApplicationFolder"
  />

  <ActionUsageDialog
    :open="usageDialogOpen"
    :action="usageAction"
    :display-name="usageAction ? editor.getActionDisplayName(usageAction) : ''"
    :items="usageItems"
    @close="closeUsage"
    @select="openUsageItem"
  />
</template>

<style scoped lang="scss">
.rules-panel {
  display: flex;
  flex-direction: column;
  gap: 0;
  min-height: 100%;
  min-width: 0;
}

.action-table {
  display: flex;
  flex-direction: column;
  gap: 0;
  overflow-x: auto;
  overflow-y: hidden;
  border: var(--wg-list-border-width) solid var(--wg-list-border-color);
  border-radius: var(--wg-list-radius);
  background: var(--wg-list-surface);

  &__head,
  &__row {
    margin: 0;
    min-width: var(--wg-list-action-min-width);
    padding: 0 var(--wg-list-padding-inline);
  }

  &__head,
  &__row {
    display: grid;
    grid-template-columns: var(--wg-list-action-columns);
    gap: var(--wg-list-column-gap);
    align-items: center;
  }

  &__head {
    min-height: var(--wg-list-header-height);
    color: var(--wg-list-header-color);
    font-size: var(--wg-list-header-font-size);
    line-height: var(--wg-list-header-line-height);
    font-weight: var(--wg-list-header-font-weight);
    background: var(--wg-list-header-surface);
    border-bottom: var(--wg-list-border-width) solid var(--wg-list-header-border-color);
  }

  &__head-name,
  &__head-command {
    padding-inline: var(--wg-list-header-padding-inline);
  }

  &__head-usage {
    padding-inline: var(--wg-list-cell-padding-inline-compact);
  }

  &__body {
    padding: 0;
  }

  &__rows {
    display: grid;
    gap: var(--wg-list-row-gap);
  }

  &__row {
    min-height: var(--wg-list-row-height);
    border-bottom: var(--wg-list-border-width) solid var(--wg-list-row-border-color);
    border-radius: var(--wg-list-row-radius);
    background: var(--wg-list-body-surface);
    transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

    &:hover {
      background: var(--wg-list-row-hover-surface);
    }

    &:focus-within {
      background: var(--wg-list-row-focus-surface);
    }

    &:last-child {
      border-bottom: 0;
    }
  }

  &__cell {
    min-width: 0;
  }

  &__cell--name {
    justify-self: start;
    width: min(100%, var(--wg-list-inline-field-max-width));
  }

  /* 引用入口统一为 AppButton tonal sm（32 高胶囊），行内左对齐；无引用时沿用按钮 disabled 态 */
  &__usage {
    justify-self: start;
  }

  &__actions {
    display: flex;
    justify-content: flex-end;
    gap: var(--wg-row-action-gap);
  }

  &__empty {
    min-width: var(--wg-list-action-min-width);
  }
}

.command-button {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: flex-start;
  gap: var(--wg-list-inline-gap);
  min-height: var(--wg-list-cell-height);
  padding: 0 var(--wg-list-cell-padding-inline);
  overflow: hidden;
  border: none;
  border-radius: var(--wg-list-cell-radius);
  appearance: none;
  background: transparent;
  color: var(--md-sys-color-on-surface);
  text-align: left;
  white-space: normal;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-list-row-hover-surface);
  }
}

.action-table__source {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  min-width: 0;
}

.action-table__source-badge {
  display: inline-flex;
  align-items: center;
  min-height: var(--md-sys-size-chip);
  padding: 0 var(--md-sys-spacing-sm);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-secondary-container);
  color: var(--md-sys-color-on-secondary-container);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
  font-weight: var(--md-sys-typescale-label-medium-weight);
}

.action-table__source-name {
  overflow: hidden;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  text-overflow: ellipsis;
  white-space: nowrap;
}
</style>
