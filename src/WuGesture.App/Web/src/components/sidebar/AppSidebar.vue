<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import SidebarAppStatus from '@/components/sidebar/SidebarAppStatus.vue'
import SidebarAboutLink from '@/components/sidebar/SidebarAboutLink.vue'
import SidebarApplicationSection from '@/components/sidebar/SidebarApplicationSection.vue'
import SidebarApplicationGroupBody from '@/components/sidebar/SidebarApplicationGroupBody.vue'
import SidebarCategoryGroupBody from '@/components/sidebar/SidebarCategoryGroupBody.vue'
import SidebarEdgeGroupBody from '@/components/sidebar/SidebarEdgeGroupBody.vue'
import SidebarSettingsGroupBody from '@/components/sidebar/SidebarSettingsGroupBody.vue'
import SidebarRailPopover from '@/components/sidebar/SidebarRailPopover.vue'
import SidebarSettingsLinks from '@/components/sidebar/SidebarSettingsLinks.vue'
import SidebarCategorySection from '@/components/sidebar/SidebarCategorySection.vue'
import SidebarEdgeSection from '@/components/sidebar/SidebarEdgeSection.vue'
import SidebarFixedNavigation from '@/components/sidebar/SidebarFixedNavigation.vue'
import SidebarFooter from '@/components/sidebar/SidebarFooter.vue'
import SidebarSettingsSection from '@/components/sidebar/SidebarSettingsSection.vue'
import { SIDEBAR_SETTINGS_GROUPS } from '@/components/sidebar/settingsNavigation'
import { createRailPopoverHoverTimer } from '@/components/sidebar/sidebarRailPopover'
import { useSidebarOverlay } from '@/composables/useSidebarOverlay'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import type { ThemeMode } from '@/theme/scheme'

const props = withDefaults(
  defineProps<{
    isDarkTheme?: boolean
    themeMode?: ThemeMode
  }>(),
  {
    isDarkTheme: false,
    themeMode: 'system'
  }
)

const emit = defineEmits<{
  'open-help': []
  'open-search': []
  'open-category-dialog': []
  'open-category-rename': [category: unknown]
  'delete-category': [name: string]
  'open-app-picker': []
  'open-app-rename': [app: unknown]
  'delete-app': [name: string]
  'cycle-theme': []
}>()

const route = useRoute()
const sidebarRef = ref<HTMLElement | null>(null)
const rulesStore = useGestureEditorContext()
const resizeLimits = GESTURE_EDITOR_LIMITS.sidebarWidth
const RAIL_POPOVER_ID = 'sidebar-rail-popover'
const railPopoverOpen = ref(false)
const railPopoverKey = ref('')
const railPopoverTrigger = ref<HTMLElement | null>(null)
const isResizing = ref(false)
let resizeStartX = 0
let resizeStartWidth = 0
let resizePointerId = -1
let resizing = false
let railPopoverCloseTimer = 0
let railPopoverOpenedByHover = false

const {
  isCollapsed,
  isIconOnly,
  isRail,
  sidebarMode,
  sidebarWidth,
  isInLayout,
  isCollapsing,
  isExpanding,
  isOverlayMounted,
  isOverlayVisible,
  isSidebarVisible,
  isSidebarHidden,
  showOverlay,
  hideOverlay,
  cycleSidebarMode,
  setSidebarWidth,
  persistSidebarWidth,
  completeTransition
} = useSidebarOverlay(rulesStore)

const isRailPopoverOpen = computed(() => isRail.value && railPopoverOpen.value)
const canResize = computed(() => isInLayout.value && !isCollapsed.value && !isCollapsing.value && !isIconOnly.value)
const sidebarStyle = computed(() => ({ '--wg-sidebar-width': `${sidebarWidth.value}px` }))
const railPopoverSettingsGroupKey = computed(() =>
  railPopoverKey.value.startsWith('settings:') ? railPopoverKey.value.slice('settings:'.length) : ''
)
const selectedSettingsGroup = computed(
  () => SIDEBAR_SETTINGS_GROUPS.find(group => `settings:${group.key}` === railPopoverKey.value) ?? null
)
const railPopoverTitle = computed(() => {
  if (railPopoverKey.value === 'category') {
    return '分类'
  }
  if (railPopoverKey.value === 'application') {
    return '程序'
  }
  if (railPopoverKey.value === 'edge') {
    return '边缘操作'
  }
  return selectedSettingsGroup.value?.title ?? ''
})

function clearRailPopoverCloseTimer() {
  if (railPopoverCloseTimer) {
    window.clearTimeout(railPopoverCloseTimer)
    railPopoverCloseTimer = 0
  }
}

const railPopoverHoverTimer = createRailPopoverHoverTimer(
  (key: string, trigger: HTMLElement | null) => {
    if (!isRail.value) {
      return
    }
    openRailPopover(key, trigger, true)
  },
  { delay: () => rulesStore.state.uiSettings?.sidebar?.railHoverDelay }
)

function closeRailPopover(options: { restoreFocus?: boolean } = {}) {
  if (!railPopoverOpen.value) {
    return
  }

  const trigger = railPopoverTrigger.value
  clearRailPopoverCloseTimer()
  railPopoverHoverTimer.cancel(railPopoverKey.value)
  railPopoverOpen.value = false
  railPopoverOpenedByHover = false
  if (options.restoreFocus) {
    trigger?.focus()
  }
}

function openRailPopover(key: string, trigger: HTMLElement | null, openedByHover: boolean) {
  railPopoverHoverTimer.cancel()
  clearRailPopoverCloseTimer()
  railPopoverKey.value = key
  railPopoverTrigger.value = trigger
  railPopoverOpenedByHover = openedByHover
  railPopoverOpen.value = true
}

function toggleRailPopover(key: string, trigger: HTMLElement | null) {
  if (!isRail.value || !key) {
    return
  }

  railPopoverHoverTimer.cancel()
  clearRailPopoverCloseTimer()
  if (railPopoverOpen.value && railPopoverKey.value === key) {
    closeRailPopover()
    return
  }

  openRailPopover(key, trigger, false)
}

function scheduleRailPopoverHover(key: string, trigger: HTMLElement | null) {
  if (!isRail.value || !key || !trigger) {
    return
  }

  if (railPopoverOpen.value && railPopoverKey.value === key) {
    railPopoverHoverTimer.cancel()
    clearRailPopoverCloseTimer()
    return
  }

  railPopoverHoverTimer.schedule(key, trigger)
}

function handleRailPopoverLeave(key: string) {
  railPopoverHoverTimer.cancel(key)
  if (railPopoverOpen.value && railPopoverOpenedByHover && railPopoverKey.value === key) {
    scheduleRailPopoverClose()
  }
}

function handleCategoryPopoverRequest(trigger: HTMLElement | null) {
  toggleRailPopover('category', trigger)
}

function handleApplicationPopoverRequest(trigger: HTMLElement | null) {
  toggleRailPopover('application', trigger)
}

function handleEdgePopoverRequest(trigger: HTMLElement | null) {
  toggleRailPopover('edge', trigger)
}

function handleSettingsPopoverRequest(settingsKey: string, trigger: HTMLElement | null) {
  toggleRailPopover(`settings:${settingsKey}`, trigger)
}

function handleCategoryPopoverHover(trigger: HTMLElement | null) {
  scheduleRailPopoverHover('category', trigger)
}

function handleApplicationPopoverHover(trigger: HTMLElement | null) {
  scheduleRailPopoverHover('application', trigger)
}

function handleEdgePopoverHover(trigger: HTMLElement | null) {
  scheduleRailPopoverHover('edge', trigger)
}

function handleSettingsPopoverHover(settingsKey: string, trigger: HTMLElement | null) {
  scheduleRailPopoverHover(`settings:${settingsKey}`, trigger)
}

function handleSettingsPopoverLeave(settingsKey: string) {
  handleRailPopoverLeave(`settings:${settingsKey}`)
}

function scheduleRailPopoverClose() {
  if (!isRailPopoverOpen.value) {
    return
  }

  clearRailPopoverCloseTimer()
  railPopoverCloseTimer = window.setTimeout(() => {
    railPopoverCloseTimer = 0
    closeRailPopover()
  }, 200)
}

function handleSidebarPointerEnter() {
  clearRailPopoverCloseTimer()
  showOverlay()
}

function handleSidebarPointerLeave() {
  railPopoverHoverTimer.cancel()
  hideOverlay()
  scheduleRailPopoverClose()
}

function handleDocumentPointerDown(event: PointerEvent) {
  if (!isRailPopoverOpen.value) {
    return
  }

  const target = event.target
  if (target instanceof Element) {
    if (target.closest('[data-sidebar-popover]')) {
      return
    }
    if (sidebarRef.value?.contains(target) && target.closest('.sidebar-group__head')) {
      return
    }
  }

  closeRailPopover()
}

function handleWindowKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape' && isRailPopoverOpen.value) {
    event.preventDefault()
    closeRailPopover({ restoreFocus: true })
  }
}

function closeRailPopoverThen(action: () => void) {
  closeRailPopover()
  action()
}

function handleRailCategoryRename(item: unknown) {
  closeRailPopoverThen(() => emit('open-category-rename', item))
}

function handleRailApplicationRename(app: unknown) {
  closeRailPopoverThen(() => emit('open-app-rename', app))
}

watch(isRail, active => {
  if (!active) {
    railPopoverHoverTimer.cancel()
    closeRailPopover()
  }
})

watch(isRailPopoverOpen, open => {
  if (open) {
    document.addEventListener('pointerdown', handleDocumentPointerDown, true)
    window.addEventListener('keydown', handleWindowKeydown)
  } else {
    clearRailPopoverCloseTimer()
    document.removeEventListener('pointerdown', handleDocumentPointerDown, true)
    window.removeEventListener('keydown', handleWindowKeydown)
  }
})

watch(
  () => route.path,
  () => {
    closeRailPopover()
  }
)

function clampSidebarWidth(value: number) {
  return Math.min(resizeLimits.max, Math.max(resizeLimits.min, Math.round(value)))
}

function handleResizeMove(event: PointerEvent) {
  if (!resizing || (resizePointerId !== -1 && event.pointerId !== resizePointerId)) {
    return
  }

  setSidebarWidth(clampSidebarWidth(resizeStartWidth + event.clientX - resizeStartX))
}

function stopResizeListeners() {
  window.removeEventListener('pointermove', handleResizeMove)
  window.removeEventListener('pointerup', finishResize)
  window.removeEventListener('pointercancel', finishResize)
  window.removeEventListener('blur', finishResize)
  document.body.classList.remove('is-sidebar-resizing')
}

function finishResize(event?: Event) {
  if (!resizing) {
    return
  }

  if (event instanceof PointerEvent && resizePointerId !== -1 && event.pointerId !== resizePointerId) {
    return
  }

  resizing = false
  resizePointerId = -1
  isResizing.value = false
  stopResizeListeners()
  persistSidebarWidth(sidebarWidth.value)
}

function beginResize(event: PointerEvent) {
  if (!canResize.value || (event.pointerType === 'mouse' && event.button !== 0)) {
    return
  }

  event.preventDefault()
  resizing = true
  isResizing.value = true
  resizePointerId = event.pointerId
  resizeStartX = event.clientX
  resizeStartWidth = sidebarWidth.value
  document.body.classList.add('is-sidebar-resizing')

  const handle = event.currentTarget as HTMLElement | null
  if (handle?.setPointerCapture) {
    try {
      handle.setPointerCapture(event.pointerId)
    } catch {
      // 某些合成事件没有活动指针，捕获失败不影响 window 监听兜底。
    }
  }

  window.addEventListener('pointermove', handleResizeMove)
  window.addEventListener('pointerup', finishResize)
  window.addEventListener('pointercancel', finishResize)
  window.addEventListener('blur', finishResize)
}

function adjustWidthByStep(delta: number) {
  if (!canResize.value) {
    return
  }

  persistSidebarWidth(clampSidebarWidth(sidebarWidth.value + delta))
}

function handleResizeKeydown(event: KeyboardEvent) {
  if (event.key === 'ArrowLeft') {
    event.preventDefault()
    adjustWidthByStep(-8)
  } else if (event.key === 'ArrowRight') {
    event.preventDefault()
    adjustWidthByStep(8)
  } else if (event.key === 'Home') {
    event.preventDefault()
    persistSidebarWidth(resizeLimits.min)
  } else if (event.key === 'End') {
    event.preventDefault()
    persistSidebarWidth(resizeLimits.max)
  }
}

onBeforeUnmount(() => {
  if (resizing) {
    resizing = false
    stopResizeListeners()
  }

  clearRailPopoverCloseTimer()
  railPopoverHoverTimer.cancel()
  document.removeEventListener('pointerdown', handleDocumentPointerDown, true)
  window.removeEventListener('keydown', handleWindowKeydown)
})
</script>

<template>
  <aside
    ref="sidebarRef"
    class="app-sidebar"
    :class="{
      'is-collapsed': isCollapsed,
      'is-rail': isRail,
      'is-resizing': isResizing,
      'is-collapsing': isCollapsing,
      'is-expanding': isExpanding,
      'is-detached': !isInLayout,
      'is-overlay-mounted': isOverlayMounted,
      'is-overlay-visible': isOverlayVisible
    }"
    :style="sidebarStyle"
    :aria-hidden="isSidebarHidden"
    :inert="isSidebarHidden"
    @pointerenter="handleSidebarPointerEnter"
    @pointerleave="handleSidebarPointerLeave"
    @transitionend.self="completeTransition"
  >
    <SidebarAppStatus />
    <nav
      class="app-sidebar__nav"
      aria-label="应用页面"
    >
      <SidebarFixedNavigation
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
        :is-rail="isRail"
      />
      <SidebarCategorySection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
        :is-rail="isRail"
        :is-popover-open="isRailPopoverOpen && railPopoverKey === 'category'"
        @open-create="emit('open-category-dialog')"
        @open-rename="emit('open-category-rename', $event)"
        @delete="emit('delete-category', $event)"
        @request-rail-popover="handleCategoryPopoverRequest"
        @hover-rail-popover="handleCategoryPopoverHover"
        @leave-rail-popover="handleRailPopoverLeave('category')"
      />
      <SidebarApplicationSection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
        :is-rail="isRail"
        :is-popover-open="isRailPopoverOpen && railPopoverKey === 'application'"
        @open-picker="emit('open-app-picker')"
        @open-rename="emit('open-app-rename', $event)"
        @delete="emit('delete-app', $event)"
        @request-rail-popover="handleApplicationPopoverRequest"
        @hover-rail-popover="handleApplicationPopoverHover"
        @leave-rail-popover="handleRailPopoverLeave('application')"
      />
      <SidebarEdgeSection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
        :is-rail="isRail"
        :is-popover-open="isRailPopoverOpen && railPopoverKey === 'edge'"
        @request-rail-popover="handleEdgePopoverRequest"
        @hover-rail-popover="handleEdgePopoverHover"
        @leave-rail-popover="handleRailPopoverLeave('edge')"
      />
      <SidebarSettingsSection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
        :is-rail="isRail"
        :popover-group-key="isRailPopoverOpen ? railPopoverSettingsGroupKey : ''"
        @request-rail-popover="handleSettingsPopoverRequest"
        @hover-rail-popover="handleSettingsPopoverHover"
        @leave-rail-popover="handleSettingsPopoverLeave"
      />
      <SidebarSettingsLinks
        :is-sidebar-hidden="isSidebarHidden"
        :is-rail="isRail"
      />
      <SidebarAboutLink
        :is-sidebar-hidden="isSidebarHidden"
        :is-rail="isRail"
      />
    </nav>
    <SidebarFooter
      :sidebar-mode="sidebarMode"
      :is-rail="isRail"
      :is-dark-theme="props.isDarkTheme"
      :theme-mode="props.themeMode"
      @open-help="emit('open-help')"
      @open-search="emit('open-search')"
      @cycle-theme="emit('cycle-theme')"
      @toggle-sidebar="cycleSidebarMode"
    />
    <div
      v-if="canResize"
      class="app-sidebar__resize-handle"
      role="separator"
      aria-orientation="vertical"
      aria-label="调整侧栏宽度"
      :aria-valuenow="sidebarWidth"
      :aria-valuemin="resizeLimits.min"
      :aria-valuemax="resizeLimits.max"
      tabindex="0"
      @pointerdown="beginResize"
      @keydown="handleResizeKeydown"
    />
  </aside>

  <SidebarRailPopover
    :id="RAIL_POPOVER_ID"
    :open="isRailPopoverOpen"
    :anchor="railPopoverTrigger"
    :title="railPopoverTitle"
    :content-key="railPopoverKey"
    @close="closeRailPopover()"
    @pointer-enter="clearRailPopoverCloseTimer"
    @pointer-leave="scheduleRailPopoverClose"
  >
    <SidebarCategoryGroupBody
      v-if="railPopoverKey === 'category'"
      @open-create="closeRailPopoverThen(() => emit('open-category-dialog'))"
      @open-rename="handleRailCategoryRename"
      @delete="emit('delete-category', $event)"
    />
    <SidebarApplicationGroupBody
      v-else-if="railPopoverKey === 'application'"
      @open-picker="closeRailPopoverThen(() => emit('open-app-picker'))"
      @open-rename="handleRailApplicationRename"
      @delete="emit('delete-app', $event)"
    />
    <SidebarEdgeGroupBody v-else-if="railPopoverKey === 'edge'" />
    <SidebarSettingsGroupBody
      v-else-if="selectedSettingsGroup"
      :group="selectedSettingsGroup"
    />
  </SidebarRailPopover>
</template>

<style lang="scss">
.app-sidebar {
  position: relative;
  display: flex;
  flex: 0 0 var(--wg-sidebar-width, var(--md-sys-size-sidebar-width));
  flex-direction: column;
  width: var(--wg-sidebar-width, var(--md-sys-size-sidebar-width));
  min-width: var(--wg-sidebar-width, var(--md-sys-size-sidebar-width));
  height: 100%;
  padding: var(--md-sys-spacing-md);
  border-right: var(--wg-sidebar-border-width) solid var(--wg-sidebar-border-color);
  background: var(--wg-sidebar-surface);
  transition:
    flex-basis var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    width var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    min-width var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    padding-inline var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    opacity var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    transform var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);

  &.is-resizing {
    /* 拖拽调宽必须跟手，不能给宽度加过渡。 */
    transition:
      opacity var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
      transform var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);
  }

  &.is-collapsing,
  &.is-rail.is-collapsing {
    flex-basis: 0;
    width: 0;
    min-width: 0;
    padding-inline: 0;
    overflow: hidden;
    opacity: 0;
    pointer-events: none;
    transform: translateX(var(--wg-sidebar-collapse-shift));
    transition:
      flex-basis var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      min-width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      padding-inline var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      transform var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
  }

  /* 从收起态展开时先以折叠样式挂载一帧，再移除该类触发到目标宽度的过渡。 */
  &.is-expanding,
  &.is-rail.is-expanding {
    flex-basis: 0;
    width: 0;
    min-width: 0;
    padding-inline: 0;
    overflow: hidden;
    opacity: 0;
    pointer-events: none;
    transform: translateX(var(--wg-sidebar-collapse-shift));
    transition: none;
  }

  &.is-detached {
    position: fixed;
    z-index: 30;
    inset: 0 auto 0 0;
    width: var(--wg-sidebar-width, var(--md-sys-size-sidebar-width));
    min-width: var(--wg-sidebar-width, var(--md-sys-size-sidebar-width));
    visibility: hidden;
    opacity: 0;
    pointer-events: none;
    transform: translateX(var(--wg-sidebar-collapse-shift));
    will-change: transform, opacity;
    transition:
      opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      transform var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
  }

  &.is-overlay-mounted {
    visibility: visible;
  }

  &.is-overlay-visible {
    opacity: 1;
    pointer-events: auto;
    transform: translateX(0);
    transition:
      opacity var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
      transform var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);
  }

  /* 仅图标（rail）：固定占位只保留图标，文字与分组列表收起。 */
  &.is-rail {
    flex-basis: var(--wg-sidebar-rail-width);
    width: var(--wg-sidebar-rail-width);
    min-width: var(--wg-sidebar-rail-width);
    padding: var(--md-sys-spacing-md) var(--md-sys-spacing-xs);
    transition:
      flex-basis var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      min-width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      padding-inline var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
      transform var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);

    &.is-resizing {
      transition:
        opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        transform var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .app-sidebar__nav {
      padding: 0;
      transition: padding var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .app-sidebar__item,
    .sidebar-group__head {
      justify-content: center;
      gap: 0;
      padding: 0;
      transition:
        background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
        color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
        gap var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        padding var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .app-sidebar__item > span,
    .sidebar-group__title {
      max-width: 0;
      opacity: 0;
      transition:
        opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        max-width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .sidebar-group__chevron {
      width: 0;
      height: 0;
      margin-right: 0;
      border-width: 0;
      opacity: 0;
      transition:
        opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        height var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        margin-right var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        border-width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .sidebar-group__body {
      display: none;
    }

    .sidebar-app-status__button {
      justify-content: center;
      gap: 0;
      padding: var(--md-sys-spacing-sm) 0;
      transition:
        background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
        color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
        gap var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        padding var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .sidebar-app-status__copy {
      max-width: 0;
      opacity: 0;
      transition:
        filter var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
        opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        max-width var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .app-sidebar__footer {
      flex-direction: column;
      align-items: center;
      justify-content: flex-start;
      gap: 0;
    }

    /* rail 下帮助与主题切换属低频操作，折叠隐藏并退出 Tab 顺序，只保留搜索与收起/展开竖排。 */
    .app-sidebar__footer-controls {
      max-height: 0;
      overflow: hidden;
      gap: 0;
      opacity: 0;
      pointer-events: none;
      transition:
        opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
        max-height var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .app-sidebar__footer-actions {
      flex-direction: column;
      gap: var(--md-sys-spacing-xs);
      transition: gap var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
    }

    .app-sidebar__collapse,
    .app-sidebar__theme,
    .app-sidebar__search,
    .app-sidebar__help {
      width: var(--md-sys-size-icon-button-compact);
      height: var(--md-sys-size-icon-button-compact);
    }
  }
}

@keyframes sidebar-group-body-in {
  from {
    opacity: 0;
    transform: translateY(-4px);
  }

  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.app-sidebar .sidebar-group__body {
  animation: sidebar-group-body-in var(--md-sys-motion-duration-medium)
    var(--md-sys-motion-easing-emphasized-decelerate);
}

.sidebar-group > .hover-bubble-trigger {
  display: flex;
  width: 100%;
}

.app-sidebar__resize-handle {
  position: absolute;
  top: 0;
  right: calc(var(--wg-sidebar-resize-handle-width) / -2);
  bottom: 0;
  z-index: 2;
  width: var(--wg-sidebar-resize-handle-width);
  cursor: col-resize;
  touch-action: none;

  &::after {
    position: absolute;
    top: 0;
    bottom: 0;
    left: 50%;
    width: 2px;
    background: var(--md-sys-color-primary);
    content: '';
    opacity: 0;
    transform: translateX(-50%);
    transition: opacity var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
  }

  &:hover::after,
  &:focus-visible::after {
    opacity: 1;
  }

  &:focus-visible {
    outline: none;
  }
}

.app-sidebar.is-resizing .app-sidebar__resize-handle::after {
  opacity: 1;
}

body.is-sidebar-resizing,
body.is-sidebar-resizing * {
  cursor: col-resize !important;
  user-select: none !important;
}

.app-sidebar__nav {
  display: flex;
  min-height: 0;
  flex: 1 1 auto;
  flex-direction: column;
  gap: var(--md-sys-spacing-xs);
  padding: 0 var(--md-sys-spacing-xs);
  overflow-y: auto;
  scrollbar-width: thin;
  transition: padding var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);

  /* Only the navigation itself scrolls: every section keeps its natural height instead of being
     squeezed by the flex container, so an expanded program list never gets its own scrollbar. */
  > * {
    flex: 0 0 auto;
  }

  > .hover-bubble-trigger {
    display: flex;
    width: 100%;
  }
}

/* NavigationDrawer 一级项：48 高、full 圆角、激活 secondaryContainer 胶囊。 */
.app-sidebar__item,
.sidebar-group__head {
  position: relative;
  display: flex;
  align-items: center;
  gap: var(--wg-sidebar-item-gap);
  width: 100%;
  min-height: var(--wg-sidebar-item-height);
  padding: 0 var(--wg-sidebar-item-padding-inline);
  border: 0;
  border-radius: var(--wg-sidebar-item-radius);
  color: var(--md-sys-color-on-surface-variant);
  font-family: inherit;
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
  text-decoration: none;
  background: transparent;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    gap var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    padding var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);

  &:hover {
    color: var(--md-sys-color-on-surface);
    background: var(--wg-sidebar-item-hover-surface);
  }

  &:focus-visible {
    outline-offset: -2px;
  }

  &.is-active {
    color: var(--wg-sidebar-item-active-color);
    background: var(--wg-sidebar-item-active-surface);
  }
}

.app-sidebar__item-icon {
  width: var(--wg-sidebar-item-icon-size);
  height: var(--wg-sidebar-item-icon-size);
  flex: 0 0 auto;
}

.sidebar-group {
  display: grid;
  gap: var(--wg-sidebar-group-gap);
}

.app-sidebar__item > span,
.sidebar-group__title {
  max-width: 240px;
  overflow: hidden;
  opacity: 1;
  text-overflow: ellipsis;
  white-space: nowrap;
  transition:
    opacity var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    max-width var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);
}

.sidebar-group__title {
  min-width: 0;
  flex: 1;
  text-align: left;
}

.sidebar-group__chevron {
  width: var(--wg-sidebar-chevron-size);
  height: var(--wg-sidebar-chevron-size);
  margin-right: var(--wg-sidebar-chevron-margin);
  border-right: var(--wg-sidebar-chevron-border-width) solid currentColor;
  border-bottom: var(--wg-sidebar-chevron-border-width) solid currentColor;
  opacity: 1;
  transform: rotate(45deg) translateY(-2px);
  transition:
    transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    opacity var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    width var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    height var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    margin-right var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    border-width var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);
}

.sidebar-group.is-expanded .sidebar-group__chevron {
  transform: rotate(225deg) translate(-1px, -1px);
}

.sidebar-group.is-active .sidebar-group__head {
  color: var(--md-sys-color-on-surface);
  background: transparent;

  &:hover {
    background: var(--wg-sidebar-item-hover-surface);
  }
}

.sidebar-group__body {
  display: grid;
  gap: var(--wg-sidebar-group-gap);
  padding: var(--wg-sidebar-group-body-padding);
}

.sidebar-group__toolbar {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
  padding: var(--wg-sidebar-toolbar-padding);
}

.sidebar-group__search {
  display: flex;
  min-width: 0;
  flex: 1;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-height: var(--wg-sidebar-search-height);
  padding: 0 var(--md-sys-spacing-md);
  /* 1px 描边用内嵌阴影绘制：与紧凑档 32 高同高时不额外占位，输入框可撑满 32 */
  border-radius: var(--wg-sidebar-search-radius);
  background: var(--wg-sidebar-search-surface);
  box-shadow: inset 0 0 0 var(--wg-sidebar-border-width) var(--wg-sidebar-search-border-color);
  color: var(--md-sys-color-on-surface-variant);
  transition:
    box-shadow var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:focus-within {
    background: var(--wg-sidebar-search-focus-surface);
    box-shadow: inset 0 0 0 var(--wg-sidebar-border-width) var(--wg-sidebar-search-focus-border-color);
  }

  svg {
    width: var(--wg-sidebar-search-icon-size);
    height: var(--wg-sidebar-search-icon-size);
    flex: 0 0 auto;
  }

  input {
    width: 100%;
    min-width: 0;
    min-height: var(--wg-sidebar-search-input-height);
    padding: 0;
    border: 0;
    outline: 0;
    background: transparent;
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
  }
}

.sidebar-group__action {
  min-width: var(--wg-sidebar-toolbar-action-size);
  min-height: var(--wg-sidebar-toolbar-action-size);
}

.sidebar-group__children {
  display: grid;
  gap: var(--wg-sidebar-group-gap);
}

.sidebar-child {
  display: flex;
  align-items: center;
  min-width: 0;
  border-radius: var(--wg-sidebar-child-radius);
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover,
  &:focus-within {
    background: var(--wg-sidebar-child-hover-surface);
  }
}

.sidebar-child__link {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-width: 0;
  flex: 1;
  min-height: var(--wg-sidebar-child-height);
  padding: 0 var(--md-sys-spacing-md);
  border-radius: var(--wg-sidebar-child-radius);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  text-decoration: none;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    color: var(--md-sys-color-on-surface);
  }

  &:focus-visible {
    outline-offset: -2px;
  }

  &.is-active {
    color: var(--wg-sidebar-item-active-color);
    background: var(--wg-sidebar-item-active-surface);
    font-weight: var(--md-sys-typescale-label-large-weight);
  }
}

.sidebar-child__icon {
  display: grid;
  width: var(--wg-sidebar-child-icon-size);
  height: var(--wg-sidebar-child-icon-size);
  flex: 0 0 auto;
  place-items: center;
  border-radius: var(--wg-sidebar-child-icon-radius);
  background: var(--wg-sidebar-child-icon-surface);
  color: var(--wg-sidebar-child-icon-color);
  font-size: var(--wg-sidebar-child-icon-font-size);
  font-weight: var(--wg-sidebar-child-icon-font-weight);
}

.sidebar-child__svg-icon {
  /* 24 容器内收进图标 20 档，与图片类程序图标（.app-icon 24）视觉大小一致 */
  padding: calc((var(--wg-sidebar-child-icon-size) - var(--wg-icon-size-md)) / 2);
}

.sidebar-child__copy {
  display: grid;
  min-width: 0;
  gap: var(--wg-sidebar-child-copy-gap);
}

.sidebar-child__label,
.sidebar-child__meta {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.sidebar-child__meta {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
}

.sidebar-child__delete {
  margin-right: var(--wg-sidebar-child-action-gap);
  opacity: var(--wg-sidebar-child-action-hidden-opacity);
  transition: opacity var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.sidebar-child:hover .sidebar-child__delete,
.sidebar-child:focus-within .sidebar-child__delete,
.sidebar-child:has(.sidebar-child__link.is-active) .sidebar-child__delete {
  opacity: var(--wg-sidebar-child-action-visible-opacity);
}

.sidebar-group__empty {
  padding: var(--wg-sidebar-empty-padding);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
}

.app-sidebar__footer {
  display: flex;
  justify-content: space-between;
  margin-top: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-xs) 0 0;
}

.app-sidebar__footer-actions,
.app-sidebar__footer-controls {
  display: flex;
  gap: var(--wg-sidebar-footer-gap);
}

.app-sidebar__footer-controls {
  max-height: var(--wg-sidebar-action-size);
  overflow: hidden;
  opacity: 1;
  transition:
    opacity var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
    max-height var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);
}

.app-sidebar__footer-actions {
  transition: gap var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);
}

.app-sidebar__collapse,
.app-sidebar__theme,
.app-sidebar__search,
.app-sidebar__help {
  display: grid;
  width: var(--wg-sidebar-action-size);
  height: var(--wg-sidebar-action-size);
  place-items: center;
  border: 0;
  border-radius: var(--wg-sidebar-item-radius);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    color: var(--md-sys-color-on-surface);
    background: var(--wg-sidebar-item-hover-surface);
  }

  &:focus-visible {
    outline-offset: -2px;
  }

  svg {
    width: var(--wg-sidebar-action-icon-size);
    height: var(--wg-sidebar-action-icon-size);
  }
}

.app-sidebar__help {
  font-size: var(--wg-sidebar-help-font-size);
  font-weight: var(--wg-sidebar-help-font-weight);
  line-height: var(--wg-sidebar-help-line-height);
}
</style>
