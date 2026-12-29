<script setup lang="ts">
import { nextTick, onBeforeUnmount, reactive, ref, watch } from 'vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import { resolveSidebarPopoverLayout } from './sidebarRailPopover'

const props = withDefaults(
  defineProps<{
    open?: boolean
    anchor?: HTMLElement | null
    title?: string
    contentKey?: string
    id?: string
    width?: number
    gap?: number
    margin?: number
  }>(),
  {
    open: false,
    anchor: null,
    title: '',
    contentKey: '',
    id: 'sidebar-rail-popover',
    width: 300,
    gap: 8,
    margin: 12
  }
)

const emit = defineEmits<{
  close: []
  'pointer-enter': []
  'pointer-leave': []
}>()

const popoverRef = ref<HTMLElement | null>(null)
const mounted = ref(false)
const visible = ref(false)
const layout = reactive({
  left: 0,
  top: 0,
  width: 300,
  maxHeight: 480,
  placement: 'right' as 'left' | 'right',
  transformOrigin: 'left top',
  enterX: -8
})

let openFrame = 0
let closeTimer = 0
let updateFrame = 0
let resizeObserver: ResizeObserver | null = null
let listenersAttached = false

function clearCloseTimer() {
  if (closeTimer) {
    window.clearTimeout(closeTimer)
    closeTimer = 0
  }
}

function clearOpenFrame() {
  if (openFrame) {
    window.cancelAnimationFrame(openFrame)
    openFrame = 0
  }
}

function clearUpdateFrame() {
  if (updateFrame) {
    window.cancelAnimationFrame(updateFrame)
    updateFrame = 0
  }
}

function prefersReducedMotion() {
  return typeof window !== 'undefined' && Boolean(window.matchMedia?.('(prefers-reduced-motion: reduce)').matches)
}

function updatePosition() {
  const anchor = props.anchor
  if (!anchor) {
    return
  }

  const rect = anchor.getBoundingClientRect()
  const height = popoverRef.value?.getBoundingClientRect().height ?? 0
  Object.assign(
    layout,
    resolveSidebarPopoverLayout({
      anchor: {
        left: rect.left,
        right: rect.right,
        top: rect.top
      },
      viewport: {
        width: window.innerWidth,
        height: window.innerHeight
      },
      popoverHeight: height,
      width: props.width,
      gap: props.gap,
      margin: props.margin
    })
  )
}

function scheduleUpdate() {
  if (updateFrame) {
    window.cancelAnimationFrame(updateFrame)
  }

  updateFrame = window.requestAnimationFrame(() => {
    updateFrame = 0
    updatePosition()
  })
}

function attachListeners() {
  if (listenersAttached) {
    return
  }

  window.addEventListener('resize', scheduleUpdate)
  window.addEventListener('scroll', scheduleUpdate, true)
  if (typeof ResizeObserver !== 'undefined' && popoverRef.value) {
    resizeObserver = new ResizeObserver(scheduleUpdate)
    resizeObserver.observe(popoverRef.value)
  }
  listenersAttached = true
}

function detachListeners() {
  if (listenersAttached) {
    window.removeEventListener('resize', scheduleUpdate)
    window.removeEventListener('scroll', scheduleUpdate, true)
    listenersAttached = false
  }

  resizeObserver?.disconnect()
  resizeObserver = null
  clearUpdateFrame()
}

function finalizeClose() {
  clearCloseTimer()
  clearOpenFrame()
  detachListeners()
  visible.value = false
  mounted.value = false
}

function openPopover() {
  clearCloseTimer()
  clearOpenFrame()
  mounted.value = true
  nextTick(() => {
    updatePosition()
    attachListeners()
    // 等初始定位样式生效后再加 is-open，保证从关闭态过渡到打开态而不是直接跳到位。
    openFrame = window.requestAnimationFrame(() => {
      openFrame = 0
      if (!props.open) {
        return
      }
      updatePosition()
      visible.value = true
    })
  })
}

function closePopover() {
  clearOpenFrame()
  if (!mounted.value) {
    visible.value = false
    return
  }

  visible.value = false
  detachListeners()

  if (prefersReducedMotion()) {
    finalizeClose()
    return
  }

  clearCloseTimer()
  // 退场过渡 160ms，这里留一点余量兜底 transitionend 未触发的情况。
  closeTimer = window.setTimeout(finalizeClose, 220)
}

function handleTransitionEnd(event: TransitionEvent) {
  if (event.target !== popoverRef.value || event.propertyName !== 'opacity') {
    return
  }

  if (!props.open) {
    finalizeClose()
  }
}

watch(
  () => props.open,
  isOpen => {
    if (isOpen) {
      openPopover()
    } else {
      closePopover()
    }
  },
  { immediate: true }
)

watch(
  () => props.anchor,
  () => {
    if (mounted.value) {
      scheduleUpdate()
    }
  }
)

watch(
  () => props.contentKey,
  () => {
    if (mounted.value) {
      nextTick(scheduleUpdate)
    }
  }
)

watch(
  () => [props.width, props.gap, props.margin],
  () => {
    if (mounted.value) {
      scheduleUpdate()
    }
  }
)

onBeforeUnmount(() => {
  clearCloseTimer()
  clearOpenFrame()
  detachListeners()
})
</script>

<template>
  <Teleport to="body">
    <div
      v-if="mounted"
      :id="id"
      ref="popoverRef"
      class="sidebar-rail-popover"
      :class="{ 'is-open': visible }"
      :data-state="visible ? 'open' : 'closed'"
      data-sidebar-popover
      :data-placement="layout.placement"
      :style="{
        left: `${layout.left}px`,
        top: `${layout.top}px`,
        width: `${layout.width}px`,
        maxHeight: `${layout.maxHeight}px`,
        transformOrigin: layout.transformOrigin,
        '--wg-sidebar-popover-enter-x': `${layout.enterX}px`
      }"
      role="dialog"
      :aria-label="title"
      tabindex="-1"
      @pointerenter="emit('pointer-enter')"
      @pointerleave="emit('pointer-leave')"
      @transitionend="handleTransitionEnd"
    >
      <header class="sidebar-rail-popover__header">
        <span class="sidebar-rail-popover__title">{{ title }}</span>
        <IconActionButton
          icon="close"
          label="关闭"
          size="compact"
          :show-tooltip="false"
          @click="emit('close')"
        />
      </header>
      <div class="sidebar-rail-popover__content">
        <div
          :key="contentKey"
          class="sidebar-rail-popover__inner"
        >
          <slot />
        </div>
      </div>
    </div>
  </Teleport>
</template>

<style scoped lang="scss">
.sidebar-rail-popover {
  position: fixed;
  z-index: 35;
  display: flex;
  box-sizing: border-box;
  flex-direction: column;
  overflow: hidden;
  border-radius: var(--wg-sidebar-rail-popover-radius);
  background: var(--wg-sidebar-rail-popover-surface);
  box-shadow: var(--md-sys-elevation-level3);
  color: var(--md-sys-color-on-surface);
  opacity: 0;
  pointer-events: none;
  transform: translateX(var(--wg-sidebar-popover-enter-x, -8px)) scale(0.96);
  transition:
    opacity var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate),
    transform var(--md-sys-motion-duration-sidebar-exit) var(--md-sys-motion-easing-emphasized-accelerate);
  will-change: opacity, transform;

  &.is-open {
    opacity: 1;
    pointer-events: auto;
    transform: translateX(0) scale(1);
    transition:
      opacity var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate),
      transform var(--md-sys-motion-duration-sidebar) var(--md-sys-motion-easing-emphasized-decelerate);
  }
}

.sidebar-rail-popover__header {
  display: flex;
  flex: 0 0 auto;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
  padding: var(--wg-sidebar-rail-popover-padding) var(--wg-sidebar-rail-popover-padding) 0;
}

.sidebar-rail-popover__title {
  min-width: 0;
  overflow: hidden;
  padding-left: var(--md-sys-spacing-xs);
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-title-small-size);
  line-height: var(--md-sys-typescale-title-small-line-height);
  font-weight: var(--md-sys-typescale-title-small-weight);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.sidebar-rail-popover__content {
  min-height: 0;
  flex: 1 1 auto;
  overflow-y: auto;
  padding: var(--wg-sidebar-rail-popover-padding);
  scrollbar-width: thin;

  :deep(.sidebar-group__body) {
    gap: var(--wg-sidebar-group-gap);
    padding: 0;
  }
}

.sidebar-rail-popover__inner {
  display: grid;
  min-width: 0;
  animation: sidebar-rail-popover-content-in var(--md-sys-motion-duration-sidebar)
    var(--md-sys-motion-easing-emphasized-decelerate);
}

@keyframes sidebar-rail-popover-content-in {
  from {
    opacity: 0;
    transform: translateX(-4px);
  }

  to {
    opacity: 1;
    transform: translateX(0);
  }
}
</style>
