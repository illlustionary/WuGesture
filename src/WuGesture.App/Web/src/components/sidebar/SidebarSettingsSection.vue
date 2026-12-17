<script setup>
import { computed, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import { SIDEBAR_SETTINGS_GROUPS, getSettingsGroupKeyByPath, nextExpandedSettingsGroup } from './settingsNavigation'
import { isSidebarLinkActive } from './sidebarSelection'

defineProps({
  isSidebarHidden: { type: Boolean, default: false },
  isSidebarVisible: { type: Boolean, default: true }
})

const route = useRoute()
const router = useRouter()
// 空字符串表示两个分组都收起；默认全部折叠，路由落入组内时自动展开对应分组。
const expandedGroupKey = ref('')
const activeGroupKey = computed(() => getSettingsGroupKeyByPath(route.path))

watch(
  () => route.path,
  path => {
    expandedGroupKey.value = getSettingsGroupKeyByPath(path)
  },
  { immediate: true }
)

function toggleGroup(key) {
  expandedGroupKey.value = nextExpandedSettingsGroup(expandedGroupKey.value, key)
}

function isLinkActive(to) {
  return isSidebarLinkActive(route, router, to)
}
</script>

<template>
  <section
    v-for="group in SIDEBAR_SETTINGS_GROUPS"
    :key="group.key"
    class="sidebar-group"
    :class="{
      'is-expanded': expandedGroupKey === group.key,
      'is-active': activeGroupKey === group.key
    }"
  >
    <button
      type="button"
      class="sidebar-group__head"
      :aria-expanded="isSidebarVisible && expandedGroupKey === group.key"
      :aria-label="isSidebarHidden ? group.title : undefined"
      @click="toggleGroup(group.key)"
    >
      <AppIcon
        :name="group.icon"
        :selected="activeGroupKey === group.key"
        class="app-sidebar__item-icon"
        aria-hidden="true"
      />
      <span class="sidebar-group__title">{{ group.title }}</span>
      <span
        class="sidebar-group__chevron"
        aria-hidden="true"
      />
    </button>
    <div
      v-show="expandedGroupKey === group.key"
      class="sidebar-group__body"
    >
      <div class="sidebar-group__children">
        <div
          v-for="item in group.items"
          :key="item.to"
          class="sidebar-child"
        >
          <RouterLink
            :to="item.to"
            class="sidebar-child__link"
            exact-active-class="is-active"
          >
            <AppIcon
              :name="item.icon"
              :selected="isLinkActive(item.to)"
              class="sidebar-child__icon sidebar-child__svg-icon"
              aria-hidden="true"
            />
            <span class="sidebar-child__copy"
              ><span class="sidebar-child__label">{{ item.label }}</span></span
            >
          </RouterLink>
        </div>
      </div>
    </div>
  </section>
</template>
