<script setup>
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import { isSidebarLinkActive } from './sidebarSelection'

const route = useRoute()
const router = useRouter()
const items = [
  { to: '/edge/corner', label: '触发角', icon: 'corner-down-right' },
  { to: '/edge/friction', label: '摩擦边', icon: 'move-horizontal' },
  { to: '/edge/wheel', label: '边缘滚动', icon: 'mouse' },
  { to: '/edge/click', label: '边缘点击', icon: 'crosshair' }
]

function isLinkActive(to) {
  return isSidebarLinkActive(route, router, to)
}
</script>

<template>
  <div class="sidebar-group__body">
    <div class="sidebar-group__children">
      <div
        v-for="item in items"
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
</template>
