<script setup>
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import { isSidebarLinkActive } from './sidebarSelection'

defineProps({
  isSidebarHidden: { type: Boolean, default: false },
  isSidebarVisible: { type: Boolean, default: true },
  isRail: { type: Boolean, default: false }
})

const route = useRoute()
const router = useRouter()

const items = [
  { to: '/global', label: '全局', icon: 'globe' },
  { to: '/actions', label: '动作库', icon: 'database' },
  { to: '/exclusions', label: '排除项', icon: 'ban' }
]

function isActive(to) {
  return isSidebarLinkActive(route, router, to)
}
</script>

<template>
  <HoverBubble
    v-for="item in items"
    :key="item.to"
    :text="isSidebarHidden || isRail ? item.label : ''"
  >
    <RouterLink
      :to="item.to"
      class="app-sidebar__item"
      exact-active-class="is-active"
      :aria-label="isSidebarHidden || isRail ? item.label : undefined"
    >
      <AppIcon
        :name="item.icon"
        :selected="isActive(item.to)"
        class="app-sidebar__item-icon"
        aria-hidden="true"
      />
      <span>{{ item.label }}</span>
    </RouterLink>
  </HoverBubble>
</template>
