<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import SidebarSettingsGroupBody from './SidebarSettingsGroupBody.vue'
import { SIDEBAR_SETTINGS_GROUPS, getSettingsGroupKeyByPath, nextExpandedSettingsGroup } from './settingsNavigation'

const props = defineProps({
  isSidebarHidden: { type: Boolean, default: false },
  isSidebarVisible: { type: Boolean, default: true },
  isRail: { type: Boolean, default: false },
  popoverGroupKey: { type: String, default: '' }
})

const emit = defineEmits(['request-rail-popover', 'hover-rail-popover', 'leave-rail-popover'])
const route = useRoute()
// 空字符串表示分组收起；默认全部折叠，路由落入组内时自动展开对应分组。
const expandedGroupKey = ref('')
const activeGroupKey = computed(() => getSettingsGroupKeyByPath(route.path))

watch(
  () => route.path,
  path => {
    expandedGroupKey.value = getSettingsGroupKeyByPath(path)
  },
  { immediate: true }
)

watch(
  () => props.popoverGroupKey,
  key => {
    if (key) {
      expandedGroupKey.value = key
    } else if (props.isRail) {
      expandedGroupKey.value = getSettingsGroupKeyByPath(route.path)
    }
  }
)

function toggleGroup(key, event) {
  if (props.isRail) {
    emit('request-rail-popover', key, event?.currentTarget ?? null)
    return
  }

  expandedGroupKey.value = nextExpandedSettingsGroup(expandedGroupKey.value, key)
}

function handleRailHover(key, event) {
  if (!props.isRail || event.pointerType !== 'mouse' || event.buttons !== 0) {
    return
  }

  emit('hover-rail-popover', key, event.currentTarget ?? null)
}

function handleRailLeave(key, event) {
  if (!props.isRail || event.pointerType !== 'mouse') {
    return
  }

  emit('leave-rail-popover', key)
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
    <HoverBubble
      :text="isSidebarHidden ? group.title : ''"
      :disabled="isRail && popoverGroupKey === group.key"
    >
      <button
        type="button"
        class="sidebar-group__head"
        :aria-expanded="isSidebarVisible && (isRail ? popoverGroupKey === group.key : expandedGroupKey === group.key)"
        :aria-haspopup="isRail ? 'dialog' : undefined"
        :aria-controls="isRail && popoverGroupKey === group.key ? 'sidebar-rail-popover' : undefined"
        :aria-label="isSidebarHidden || isRail ? group.title : undefined"
        @click="toggleGroup(group.key, $event)"
        @pointerenter="handleRailHover(group.key, $event)"
        @pointerleave="handleRailLeave(group.key, $event)"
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
    </HoverBubble>
    <SidebarSettingsGroupBody
      v-show="!isRail && expandedGroupKey === group.key"
      :group="group"
    />
  </section>
</template>
