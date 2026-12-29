<script setup>
import { computed, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import { getCategoryIcon } from '@/pages/category/composables/useCategoryPage'
import { isSidebarLinkActive } from './sidebarSelection'

const emit = defineEmits(['open-create', 'open-rename', 'delete'])
const route = useRoute()
const router = useRouter()
const rulesStore = useGestureEditorContext()
const searchValue = ref('')
const items = computed(() => rulesStore.categoryItems)
const filteredItems = computed(() => {
  const query = searchValue.value.trim().toLowerCase()
  return query ? items.value.filter(item => item.name.toLowerCase().includes(query)) : items.value
})

function isCategoryActive(name) {
  return isSidebarLinkActive(route, router, { name: 'category-scope', params: { name } })
}
</script>

<template>
  <div class="sidebar-group__body">
    <div class="sidebar-group__toolbar">
      <div class="sidebar-group__search">
        <AppIcon
          name="search"
          aria-hidden="true"
        /><input
          v-model="searchValue"
          type="search"
          aria-label="搜索分类"
          placeholder="搜索分类"
        />
      </div>
      <HoverBubble text="新增"
        ><IconActionButton
          icon="add"
          label="新增"
          size="compact"
          :show-tooltip="false"
          class="sidebar-group__action"
          @click="emit('open-create')"
      /></HoverBubble>
    </div>
    <div
      v-if="items.length"
      class="sidebar-group__children"
    >
      <template v-if="filteredItems.length">
        <div
          v-for="item in filteredItems"
          :key="item.name"
          class="sidebar-child sidebar-category-child"
          @dblclick.prevent="emit('open-rename', item)"
        >
          <RouterLink
            :to="{ name: 'category-scope', params: { name: item.name } }"
            class="sidebar-child__link"
            exact-active-class="is-active"
            title="双击重命名"
          >
            <AppIcon
              :name="getCategoryIcon(item.name)"
              :selected="isCategoryActive(item.name)"
              class="sidebar-child__icon sidebar-child__svg-icon"
              aria-hidden="true"
            />
            <span class="sidebar-child__copy"
              ><span class="sidebar-child__label">{{ item.name }}</span></span
            >
          </RouterLink>
          <IconActionButton
            icon="delete"
            label="删除分类"
            size="compact"
            class="sidebar-child__delete"
            @click="emit('delete', item.name)"
          />
        </div>
      </template>
      <span
        v-else
        class="sidebar-group__empty"
        >没有匹配项</span
      >
    </div>
    <span
      v-else
      class="sidebar-group__empty"
      >暂无分类</span
    >
  </div>
</template>
