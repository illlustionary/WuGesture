<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { VueDraggable } from 'vue-draggable-plus'
import AppShell from '@/components/layout/AppShell.vue'
import GestureRuleList from '@/components/gesture/GestureRuleList.vue'
import SearchField from '@/components/form/SearchField.vue'
import RulesSection from '@/components/rules/RulesSection.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import ApplicationListItem from '@/components/scope/ApplicationListItem.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorNavigation } from '@/gestureEditor/modules/useGestureEditorNavigation'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'
import { matchesSearchQuery, normalizeSearchQuery } from '@/utils/listSearch'

const editor = useGestureEditorContext()
const route = useRoute()
const navigation = useGestureEditorNavigation()
const scopeKind = SCOPE_KINDS.app
const selectedName = computed(() => editor.getSelectedName(scopeKind))
const selectedApplication = computed(() => editor.getApplication(selectedName.value))
const searchValue = ref('')
const searchQuery = computed(() => normalizeSearchQuery(searchValue.value))
const isFiltering = computed(() => searchQuery.value.length > 0)
const scopeRules = computed(() => editor.getRulesForScope(scopeKind))
const filteredRules = computed(() => {
  if (!isFiltering.value) {
    return scopeRules.value
  }

  return scopeRules.value.filter(rule =>
    matchesSearchQuery(
      [rule.actionName, editor.getGestureMnemonic(rule), editor.getActionLabel(rule)],
      searchQuery.value
    )
  )
})

editor.setActiveScope(scopeKind)

watch(
  () => [String(route.params.name ?? ''), editor.appItems.map(item => item.name).join('\u0000')],
  ([requestedName]) => {
    const names = editor.appItems.map(item => item.name)
    if (requestedName && names.includes(requestedName)) {
      editor.selectScope(scopeKind, requestedName)
      return
    }

    if (!requestedName && names.length > 0) {
      navigation.replaceScope(scopeKind, names[0])
      return
    }

    editor.selectScope(scopeKind, '')
  },
  { immediate: true }
)

const orderedCategories = computed({
  get() {
    return editor.getCategoriesForApplication()
  },
  set(categories) {
    editor.setApplicationCategories(selectedName.value, categories)
  }
})
</script>

<template>
  <AppShell
    :title="selectedApplication?.displayName || selectedName || '程序'"
    description="程序关联的分类与专属手势规则"
    layout-class="page-shell__grid--single page-shell__grid--editor"
  >
    <template #right>
      <section
        v-if="selectedName"
        class="rules-panel"
      >
        <RulesSection
          title="程序"
          compact
        >
          <ApplicationListItem
            v-if="selectedApplication"
            :app="selectedApplication"
            @open-path="editor.openApplicationFolder"
          />
        </RulesSection>

        <RulesSection
          title="关联分类"
          compact
        >
          <EmptyState
            v-if="orderedCategories.length === 0"
            variant="compact"
            description="当前程序还没有关联分类。"
          />
          <VueDraggable
            v-else
            v-model="orderedCategories"
            class="category-order-list"
            data-list-stack
            :animation="150"
            ghost-class="category-order-item--ghost"
          >
            <div
              v-for="(category, index) in orderedCategories"
              :key="category"
              class="category-order-item"
              data-list-row
            >
              <span
                class="category-order-item__drag-handle"
                title="拖动排序"
                aria-hidden="true"
                >⠿</span
              >
              <span class="category-order-item__rank">{{ index + 1 }}</span>
              <span class="category-order-item__name">{{ category }}</span>
              <span class="category-order-item__actions">
                <button
                  type="button"
                  class="category-order-item__button"
                  :disabled="index === 0"
                  aria-label="上移分类"
                  @click="editor.moveApplicationCategory(selectedName, category, 'up')"
                >
                  上移
                </button>
                <button
                  type="button"
                  class="category-order-item__button"
                  :disabled="index === orderedCategories.length - 1"
                  aria-label="下移分类"
                  @click="editor.moveApplicationCategory(selectedName, category, 'down')"
                >
                  下移
                </button>
              </span>
            </div>
          </VueDraggable>
        </RulesSection>

        <RulesSection
          title="手势列表"
          flex
        >
          <template #actions>
            <SearchField
              v-model="searchValue"
              aria-label="搜索程序手势"
              placeholder="搜索手势或动作"
            />
            <IconActionButton
              icon="add"
              label="添加手势"
              variant="filled"
              @click="editor.openAddRule(scopeKind)"
            />
          </template>

          <GestureRuleList
            :rules="filteredRules"
            :get-gesture-mnemonic="editor.getGestureMnemonic"
            :get-action-label="editor.getActionLabel"
            :key-display-names="editor.keyDisplayNames"
            :empty-title="isFiltering ? '没有匹配的手势' : '还没有手势规则'"
            :empty-text="
              isFiltering
                ? '换个名称、手势或动作关键词试试。'
                : '点击右上角的添加按钮创建第一条规则，支持方向手势、方向 + 滚轮修饰、快捷键和窗口控制。'
            "
            @remove="editor.removeRule"
            @edit="editor.openEditRule"
            @rename="editor.updateRuleActionName"
          />
        </RulesSection>
      </section>
      <div
        v-else
        class="scope-empty-page"
      >
        <h2>程序</h2>
        <p>还没有程序，请从左侧菜单新增一个程序。</p>
      </div>
    </template>
  </AppShell>
</template>

<style scoped lang="scss">
@use '../../styles/tokens/list' as *;

.rules-panel {
  display: flex;
  flex-direction: column;
  gap: 0;
  min-width: 0;
  min-height: 100%;
}

.scope-empty-page {
  display: grid;
  align-content: center;
  justify-items: center;
  min-height: 100%;
  gap: var(--md-sys-spacing-sm);
  color: var(--md-sys-color-on-surface-variant);

  h2 {
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-title-large-size);
    line-height: var(--md-sys-typescale-title-large-line-height);
  }
}

.category-order-list {
  display: grid;
  gap: 0;
  overflow: hidden;
  border: var(--wg-list-border-width) solid var(--wg-list-border-color);
  border-radius: var(--wg-list-radius);
  background: var(--wg-list-surface-lowest);
}

.category-order-item {
  @include list-row-state-layer();

  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-height: var(--wg-row-min-height);
  padding: var(--wg-sortable-item-padding-block) var(--wg-sortable-item-padding-inline);
  background: var(--wg-row-surface);

  &--ghost {
    opacity: var(--md-sys-state-disabled-content-opacity);
  }

  & + & {
    border-top: var(--wg-row-border-width) solid var(--wg-row-border-color);
  }

  &__drag-handle {
    cursor: grab;
    color: var(--wg-sortable-handle-color);
    font-size: var(--wg-sortable-handle-font-size);
    line-height: var(--wg-sortable-handle-line-height);
    user-select: none;

    &:active {
      cursor: grabbing;
    }
  }

  &__rank {
    display: grid;
    width: var(--wg-sortable-rank-size);
    height: var(--wg-sortable-rank-size);
    place-items: center;
    border-radius: var(--md-sys-shape-corner-full);
    background: var(--wg-sortable-rank-surface);
    color: var(--wg-sortable-rank-color);
    font-size: var(--md-sys-typescale-label-medium-size);
    font-weight: var(--md-sys-typescale-label-medium-weight);
  }

  &__name {
    min-width: 0;
    flex: 1;
    overflow: hidden;
    color: var(--wg-row-title-color);
    font-size: var(--wg-row-title-font-size);
    line-height: var(--wg-row-title-line-height);
    font-weight: var(--wg-row-title-font-weight);
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  &__actions {
    position: relative;
    z-index: 1;
    display: inline-flex;
    gap: var(--md-sys-spacing-xs);
  }

  &__button {
    padding: var(--wg-sortable-action-padding-block) var(--wg-sortable-action-padding-inline);
    border: var(--wg-sortable-action-border-width) solid var(--wg-sortable-action-border-color);
    border-radius: var(--wg-sortable-action-radius);
    background: transparent;
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-label-medium-size);
    line-height: var(--md-sys-typescale-label-medium-line-height);

    &:hover:not(:disabled) {
      border-color: var(--wg-sortable-action-hover-border-color);
      color: var(--wg-row-title-color);
    }

    &:disabled {
      cursor: not-allowed;
      opacity: var(--md-sys-state-disabled-content-opacity);
    }
  }
}
</style>
