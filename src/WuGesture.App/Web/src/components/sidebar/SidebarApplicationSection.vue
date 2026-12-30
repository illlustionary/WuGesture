<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import SidebarApplicationGroupBody from './SidebarApplicationGroupBody.vue'

const props = defineProps({
  isSidebarHidden: { type: Boolean, default: false },
  isSidebarVisible: { type: Boolean, default: true },
  isRail: { type: Boolean, default: false },
  isPopoverOpen: { type: Boolean, default: false }
})

const emit = defineEmits([
  'open-picker',
  'open-rename',
  'delete',
  'request-rail-popover',
  'hover-rail-popover',
  'leave-rail-popover'
])
const route = useRoute()
const expanded = ref(false)
const isActive = computed(() => route.path.startsWith('/app'))

function toggle(event) {
  if (props.isRail) {
    emit('request-rail-popover', event?.currentTarget ?? null)
    return
  }

  expanded.value = !expanded.value
}

function handleRailHover(event) {
  if (!props.isRail || event.pointerType !== 'mouse' || event.buttons !== 0) {
    return
  }

  emit('hover-rail-popover', event.currentTarget ?? null)
}

function handleRailLeave(event) {
  if (!props.isRail || event.pointerType !== 'mouse') {
    return
  }

  emit('leave-rail-popover')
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
      :text="isSidebarHidden ? '程序' : ''"
      :disabled="isRail && isPopoverOpen"
    >
      <button
        type="button"
        class="sidebar-group__head"
        :aria-expanded="isSidebarVisible && (isRail ? isPopoverOpen : expanded)"
        :aria-haspopup="isRail ? 'dialog' : undefined"
        :aria-controls="isRail && isPopoverOpen ? 'sidebar-rail-popover' : undefined"
        :aria-label="isSidebarHidden || isRail ? '程序' : undefined"
        @click="toggle"
        @pointerenter="handleRailHover"
        @pointerleave="handleRailLeave"
      >
        <AppIcon
          name="app-window"
          :selected="isActive"
          class="app-sidebar__item-icon"
          aria-hidden="true"
        />
        <span class="sidebar-group__title">程序</span>
        <span
          class="sidebar-group__chevron"
          aria-hidden="true"
        />
      </button>
    </HoverBubble>
    <SidebarApplicationGroupBody
      v-show="!isRail && expanded"
      @open-picker="emit('open-picker')"
      @open-rename="emit('open-rename', $event)"
      @delete="emit('delete', $event)"
    />
  </section>
</template>
