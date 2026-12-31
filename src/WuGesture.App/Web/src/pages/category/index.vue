<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import AppShell from '@/components/layout/AppShell.vue'
import GestureRuleList from '@/components/gesture/GestureRuleList.vue'
import SearchField from '@/components/form/SearchField.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import ApplicationListItem from '@/components/scope/ApplicationListItem.vue'
import RulesSection from '@/components/rules/RulesSection.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorNavigation } from '@/gestureEditor/modules/useGestureEditorNavigation'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'
import { formatListCount } from '@/utils/listCount'
import { matchesSearchQuery, normalizeSearchQuery } from '@/utils/listSearch'

const editor = useGestureEditorContext()
const route = useRoute()
const navigation = useGestureEditorNavigation()
const scopeKind = SCOPE_KINDS.category
const selectedName = computed(() => editor.getSelectedName(scopeKind))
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
      [editor.getActionDisplayName(rule), editor.getGestureMnemonic(rule), editor.getActionLabel(rule)],
      searchQuery.value
    )
  )
})
// 「程序」「手势列表」不与页面标题重复，保留标题并在其后附小号次要色计数。
const applicationCountSummary = computed(() =>
  formatListCount({ total: editor.getApplicationsForCategory().length, unit: '个', inline: true })
)
const ruleCountSummary = computed(() =>
  formatListCount({
    total: scopeRules.value.length,
    shown: filteredRules.value.length,
    unit: '条',
    inline: true
  })
)

editor.setActiveScope(scopeKind)

watch(
  () => [String(route.params.name ?? ''), editor.categoryItems.map(item => item.name).join('\u0000')],
  ([requestedName]) => {
    const names = editor.categoryItems.map(item => item.name)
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

function addApplication() {
  if (selectedName.value) {
    editor.openApplicationPicker(selectedName.value, scopeKind)
  }
}
</script>

<template>
  <AppShell
    :title="selectedName || '分类'"
    description="分类下的关联程序与手势规则"
    layout-class="page-shell__grid--single page-shell__grid--editor"
  >
    <template #right>
      <section
        v-if="selectedName"
        class="rules-panel"
      >
        <RulesSection
          title="程序"
          :summary="applicationCountSummary"
          compact
        >
          <template #actions>
            <AppButton
              variant="filled"
              @click="addApplication"
            >
              <template #leading>
                <AppIcon name="add" />
              </template>
              添加程序
            </AppButton>
          </template>

          <EmptyState
            v-if="editor.getApplicationsForCategory().length === 0"
            variant="compact"
            description="当前分类还没有关联程序。"
          />
          <div
            v-else
            class="list-stack"
          >
            <ApplicationListItem
              v-for="app in editor.getApplicationsForCategory()"
              :key="app.name"
              :app="app"
              removable
              @open-path="editor.openApplicationFolder"
              @remove="editor.removeAppFromCategory($event.name)"
            />
          </div>
        </RulesSection>

        <RulesSection
          title="手势列表"
          :summary="ruleCountSummary"
          flex
        >
          <template #actions>
            <SearchField
              v-model="searchValue"
              aria-label="搜索分类手势"
              placeholder="搜索手势或动作"
            />
            <AppButton
              variant="filled"
              @click="editor.openAddRule(scopeKind)"
            >
              <template #leading>
                <AppIcon name="add" />
              </template>
              添加手势
            </AppButton>
          </template>

          <GestureRuleList
            :rules="filteredRules"
            :get-gesture-mnemonic="editor.getGestureMnemonic"
            :get-action-label="editor.getActionLabel"
            :get-action-display-name="editor.getActionDisplayName"
            :key-display-names="editor.keyDisplayNames"
            :mouse-trail="editor.state.uiSettings?.mouseTrail"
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
        <h2>分类</h2>
        <p>还没有分类，请从左侧菜单新增一个分类。</p>
      </div>
    </template>
  </AppShell>
</template>

<style scoped lang="scss">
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
</style>
