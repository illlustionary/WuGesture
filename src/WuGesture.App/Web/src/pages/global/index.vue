<script setup>
import { computed, ref } from 'vue'
import AppShell from '@/components/layout/AppShell.vue'
import GestureRuleList from '@/components/gesture/GestureRuleList.vue'
import SearchField from '@/components/form/SearchField.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import RulesSection from '@/components/rules/RulesSection.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'
import { formatListCount } from '@/utils/listCount'
import { matchesSearchQuery, normalizeSearchQuery } from '@/utils/listSearch'

const rulesStore = useGestureEditorContext()
const scopeKind = SCOPE_KINDS.global
rulesStore.setActiveScope(scopeKind)

const searchValue = ref('')
const searchQuery = computed(() => normalizeSearchQuery(searchValue.value))
const isFiltering = computed(() => searchQuery.value.length > 0)
const filteredRules = computed(() => {
  if (!isFiltering.value) {
    return rulesStore.globalRules
  }

  return rulesStore.globalRules.filter(rule =>
    matchesSearchQuery(
      [rulesStore.getActionDisplayName(rule), rulesStore.getGestureMnemonic(rule), rulesStore.getActionLabel(rule)],
      searchQuery.value
    )
  )
})
// 卡片头不再重复「手势列表」：页面标题已是「全局手势」，这里只给计数摘要（过滤时显示「显示 M / N 条手势」）。
const ruleCountSummary = computed(() =>
  formatListCount({
    total: rulesStore.globalRules.length,
    shown: filteredRules.value.length,
    unit: '条手势'
  })
)
</script>

<template>
  <AppShell
    title="全局手势"
    description="对所有程序生效的手势规则"
    layout-class="page-shell__grid--single page-shell__grid--editor"
  >
    <template #actions>
      <AppButton
        variant="filled"
        @click="rulesStore.openAddRule(scopeKind)"
      >
        <template #leading>
          <AppIcon name="add" />
        </template>
        添加手势
      </AppButton>
    </template>

    <template #right>
      <section class="rules-panel">
        <RulesSection
          title=""
          :summary="ruleCountSummary"
          flex
        >
          <template #actions>
            <SearchField
              v-model="searchValue"
              aria-label="搜索全局手势"
              placeholder="搜索手势或动作"
            />
          </template>

          <GestureRuleList
            :rules="filteredRules"
            :get-gesture-mnemonic="rulesStore.getGestureMnemonic"
            :get-action-label="rulesStore.getActionLabel"
            :get-action-display-name="rulesStore.getActionDisplayName"
            :key-display-names="rulesStore.keyDisplayNames"
            :mouse-trail="rulesStore.state.uiSettings?.mouseTrail"
            :empty-title="isFiltering ? '没有匹配的手势' : '还没有手势规则'"
            :empty-text="
              isFiltering
                ? '换个名称、手势或动作关键词试试。'
                : '点击右上角的添加按钮创建第一条规则，支持方向手势、方向 + 滚轮修饰、快捷键和窗口控制。'
            "
            @remove="rulesStore.removeRule"
            @edit="rulesStore.openEditRule"
            @rename="rulesStore.updateRuleActionName"
          />
        </RulesSection>
      </section>
    </template>
  </AppShell>
</template>

<style scoped lang="scss">
.rules-panel {
  display: flex;
  flex-direction: column;
  gap: 0;
  min-height: 100%;
  min-width: 0;
}
</style>
