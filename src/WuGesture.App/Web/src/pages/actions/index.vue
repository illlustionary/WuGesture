<script setup>
import { computed, nextTick, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import AppShell from '@/components/layout/AppShell.vue'
import ActionCommandLabel from '@/components/gesture/ActionCommandLabel.vue'
import ActionDialog from '@/components/gesture/ActionDialog.vue'
import SearchField from '@/components/form/SearchField.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import RulesSection from '@/components/rules/RulesSection.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorNavigation } from '@/gestureEditor/modules/useGestureEditorNavigation'
import { EDGE_TRIGGER_TYPES, SCOPE_KINDS } from '@/constants/gestureEditorOptions'
import { getEdgeActionKey } from '@/utils/gestureEditorNormalizers'
import { getEdgeActionLabel } from '@/utils/gestureEditorFormatters'
import { isActionCommandEmpty, createActionDraft } from '@/utils/gestureActionLibrary'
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
    matchesSearchQuery([action.name, editor.getActionLabel(action)], searchQuery.value)
  )
})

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
      title: rule.actionName || editor.getActionLabel(rule) || '未命名规则',
      detail: `${scopeLabel(rule)} · ${editor.getGestureMnemonic(rule) || '未录制手势'}`
    })),
    ...edgeActions.map(action => ({
      key: `edge:${getEdgeActionKey(action)}`,
      type: 'edge',
      target: action,
      title: action.actionName || editor.getActionLabel(action) || getEdgeActionLabel(action),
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

function closeDialog() {
  dialogOpen.value = false
}

function commit() {
  if (!String(draft.name ?? '').trim()) {
    editor.setMessage('请填写动作名称。', 'error')
    return
  }

  if (isActionCommandEmpty(draft)) {
    editor.setMessage('请为动作设置快捷键或要打开的文件。', 'error')
    return
  }

  editor.saveAction(draft)
  dialogOpen.value = false
  editor.setMessage('动作已保存。', 'success')
}

function rename(action, event) {
  const value = String(event.target.value ?? '').trim()
  if (!value || value === action.name) {
    event.target.value = action.name
    return
  }

  action.name = value
  editor.saveAction(action)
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
      <IconActionButton
        icon="add"
        label="新增动作"
        variant="filled"
        @click="openCreate"
      />
    </template>

    <template #right>
      <section class="rules-panel">
        <RulesSection
          title="动作列表"
          flex
        >
          <template #actions>
            <SearchField
              v-model="searchValue"
              aria-label="搜索动作"
              placeholder="搜索动作或命令"
            />
          </template>

          <div class="action-table">
            <header class="action-table__head">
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
                  @dblclick="openEdit(action)"
                >
                  <input
                    :value="action.name"
                    class="action-table__cell action-table__cell--name"
                    placeholder="名称"
                    spellcheck="false"
                    @blur="rename(action, $event)"
                  />
                  <button
                    type="button"
                    class="action-table__cell command-button"
                    @click="openEdit(action)"
                  >
                    <ActionCommandLabel
                      :source="action"
                      :key-display-names="editor.keyDisplayNames"
                    />
                  </button>
                  <button
                    type="button"
                    class="action-table__cell action-table__usage action-table__usage-button"
                    :disabled="editor.getActionUsageCount(action.id) === 0"
                    :title="editor.getActionUsageCount(action.id) > 0 ? '查看引用位置' : '尚未被引用'"
                    @click.stop="openUsage(action)"
                  >
                    {{ editor.getActionUsageCount(action.id) }} 处
                  </button>
                  <div class="action-table__cell action-table__actions">
                    <IconActionButton
                      icon="delete"
                      label="删除动作"
                      tone="danger"
                      @click.stop="remove(action)"
                    />
                  </div>
                </div>
              </div>

              <div
                v-else-if="isFiltering"
                class="action-table__empty empty-state empty-state--compact"
              >
                <strong>没有匹配的动作</strong>
                <span>换个名称或命令关键词试试。</span>
              </div>

              <div
                v-else
                class="action-table__empty empty-state empty-state--compact"
              >
                <strong>动作库还是空的</strong>
                <span>保存手势或边缘操作后会自动加入动作库，也可以点击右上角手动新增。</span>
              </div>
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
    @save="commit"
    @record-hotkey="recordHotkey"
    @select-program="editor.openEdgeProgramPicker(draft)"
    @open-application-folder="editor.openApplicationFolder"
  />

  <ActionUsageDialog
    :open="usageDialogOpen"
    :action="usageAction"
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
  border: 1px solid var(--md-sys-color-outline-variant);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-surface-container-low);

  &__head,
  &__row,
  &__empty {
    margin: 0;
    min-width: 560px;
    padding: 0 var(--md-sys-spacing-md);
  }

  &__head,
  &__row {
    display: grid;
    grid-template-columns: minmax(150px, 1fr) minmax(200px, 1.4fr) 90px 88px;
    gap: var(--md-sys-spacing-sm);
    align-items: center;
  }

  &__head {
    min-height: 40px;
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-label-medium-size);
    line-height: var(--md-sys-typescale-label-medium-line-height);
    font-weight: var(--md-sys-typescale-label-medium-weight);
    background: var(--md-sys-color-surface-container);
    border-bottom: 1px solid var(--md-sys-color-outline-variant);
  }

  &__body {
    padding: 0;
  }

  &__rows {
    display: grid;
    gap: 0;
  }

  &__row {
    min-height: var(--md-sys-size-row-single);
    border-bottom: 1px solid var(--md-sys-color-outline-variant);
    transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

    &:hover {
      background: color-mix(in srgb, var(--md-sys-color-on-surface) 6%, transparent);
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
    width: min(100%, 220px);
    padding: 4px 8px;
    border: 1px solid transparent;
    border-radius: var(--md-sys-shape-corner-extra-small);
    background: transparent;
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
    font-weight: var(--md-sys-typescale-body-medium-weight);

    &:hover {
      border-color: var(--md-sys-color-outline-variant);
    }

    &:focus {
      outline: none;
      border-color: var(--md-sys-color-primary);
      background: var(--md-sys-color-surface-container-lowest);
    }
  }

  &__usage {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }

  &__usage-button {
    justify-self: start;
    padding: 4px 8px;
    border: 1px solid transparent;
    border-radius: var(--md-sys-shape-corner-extra-small);
    background: transparent;
    text-align: left;
    cursor: pointer;
    transition:
      color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
      background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
      border-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

    &:hover:not(:disabled) {
      border-color: var(--md-sys-color-outline-variant);
      color: var(--md-sys-color-primary);
      background: var(--md-sys-color-surface-container-high);
    }

    &:focus-visible {
      outline: 2px solid var(--md-sys-color-primary);
      outline-offset: -2px;
    }

    &:disabled {
      color: var(--md-sys-color-on-surface-variant);
      cursor: default;
      opacity: 0.7;
    }
  }

  &__actions {
    display: flex;
    justify-content: flex-end;
    gap: 4px;
  }

  &__empty {
    display: grid;
    gap: 4px;
    padding-block: 20px;
  }
}

.command-button {
  display: flex;
  align-items: center;
  justify-content: flex-start;
  gap: 6px;
  min-height: 40px;
  padding: 0 var(--md-sys-spacing-sm);
  overflow: hidden;
  border: none;
  border-radius: var(--md-sys-shape-corner-small);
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
    background: color-mix(in srgb, var(--md-sys-color-on-surface) 6%, transparent);
  }
}
</style>
