<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import SidebarCategoryGroupBody from './SidebarCategoryGroupBody.vue'

const props = defineProps({
  isSidebarHidden: { type: Boolean, default: false },
  isSidebarVisible: { type: Boolean, default: true },
  isRail: { type: Boolean, default: false },
  isPopoverOpen: { type: Boolean, default: false }
})

const emit = defineEmits(['open-create', 'open-rename', 'delete', 'request-rail-popover'])
const route = useRoute()
const expanded = ref(false)
const isActive = computed(() => route.path.startsWith('/category'))

function toggle(event) {
  if (props.isRail) {
    emit('request-rail-popover', event?.currentTarget ?? null)
    return
  }

  expanded.value = !expanded.value
}

watch(
  isActive,
  active => {
    if (active) expanded.value = true
  },
  { immediate: true }
)
</script>

<template>
  <section
    class="sidebar-group"
    :class="{ 'is-expanded': expanded, 'is-active': isActive }"
  >
    <HoverBubble
      :text="isRail || isSidebarHidden ? '分类' : ''"
      :disabled="isRail && isPopoverOpen"
    >
      <button
        type="button"
        class="sidebar-group__head"
        :aria-expanded="isSidebarVisible && (isRail ? isPopoverOpen : expanded)"
        :aria-haspopup="isRail ? 'dialog' : undefined"
        :aria-controls="isRail && isPopoverOpen ? 'sidebar-rail-popover' : undefined"
        :aria-label="isSidebarHidden || isRail ? '分类' : undefined"
        @click="toggle"
      >
        <AppIcon
          name="folder"
          :selected="isActive"
          class="app-sidebar__item-icon"
          aria-hidden="true"
        />
        <span class="sidebar-group__title">分类</span>
        <span
          class="sidebar-group__chevron"
          aria-hidden="true"
        />
      </button>
    </HoverBubble>
    <SidebarCategoryGroupBody
      v-show="!isRail && expanded"
      @open-create="emit('open-create')"
      @open-rename="emit('open-rename', $event)"
      @delete="emit('delete', $event)"
    />
  </section>
</template>
