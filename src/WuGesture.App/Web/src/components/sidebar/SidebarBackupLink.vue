<script setup>
import { RouterLink } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import { SIDEBAR_SETTINGS_LINKS } from './settingsNavigation'

defineProps({
  isSidebarHidden: { type: Boolean, default: false }
})

const link = SIDEBAR_SETTINGS_LINKS[0]
</script>

<template>
  <HoverBubble :text="isSidebarHidden ? link.label : ''">
    <RouterLink
      :to="link.to"
      class="app-sidebar__item"
      exact-active-class="is-active"
      :aria-label="isSidebarHidden ? link.label : undefined"
    >
      <AppIcon
        :name="link.icon"
        class="app-sidebar__item-icon"
        aria-hidden="true"
      />
      <span>{{ link.label }}</span>
    </RouterLink>
  </HoverBubble>
</template>
