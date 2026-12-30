import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { nextSidebarMode, sidebarSettingsForMode } from '@/components/sidebar/sidebarModes'
import { clampInteger } from '@/utils/normalizers'

const COLLAPSE_FALLBACK_MS = 400
const OVERLAY_CLOSE_FALLBACK_MS = 280

function resolveSidebarWidth(value) {
  const limits = GESTURE_EDITOR_LIMITS.sidebarWidth
  return clampInteger(value, limits.min, limits.max, limits.fallback)
}

function prefersReducedMotion() {
  return typeof window !== 'undefined' && Boolean(window.matchMedia?.('(prefers-reduced-motion: reduce)').matches)
}

export function useSidebarOverlay(editor) {
  const isCollapsed = ref(Boolean(editor.state.uiSettings.sidebar?.collapsed))
  const isIconOnly = ref(Boolean(editor.state.uiSettings.sidebar?.iconOnly))
  const sidebarWidth = ref(resolveSidebarWidth(editor.state.uiSettings.sidebar?.width))
  const isInLayout = ref(!isCollapsed.value)
  const isCollapsing = ref(false)
  // 从收起态展开时先以折叠样式挂载一帧，再移除触发宽度/透明度过渡。
  const isExpanding = ref(false)
  const isOverlayMounted = ref(false)
  const isOverlayVisible = ref(false)
  const isSidebarVisible = computed(() => isInLayout.value || isCollapsing.value || isOverlayMounted.value)
  const isSidebarHidden = computed(() => !isSidebarVisible.value)
  // 仅图标模式作用于固定显示（含收起过渡的过程）；收起后的悬浮展开保持完整内容。
  const isRail = computed(() => isInLayout.value && (isCollapsing.value || !isCollapsed.value) && isIconOnly.value)
  const sidebarMode = computed(() => (isCollapsed.value ? 'collapsed' : isIconOnly.value ? 'rail' : 'expanded'))
  const revealDistance = computed(() => {
    const limits = GESTURE_EDITOR_LIMITS.sidebarRevealDistance
    return clampInteger(editor.state.uiSettings.sidebar?.revealDistance, limits.min, limits.max, limits.fallback)
  })

  let collapseFallbackTimer = 0
  let overlayCloseFallbackTimer = 0
  let expandFrame = 0

  function clearCollapseFallback() {
    if (collapseFallbackTimer) {
      window.clearTimeout(collapseFallbackTimer)
      collapseFallbackTimer = 0
    }
  }

  function clearOverlayCloseFallback() {
    if (overlayCloseFallbackTimer) {
      window.clearTimeout(overlayCloseFallbackTimer)
      overlayCloseFallbackTimer = 0
    }
  }

  function cancelExpandFrame() {
    if (expandFrame) {
      window.cancelAnimationFrame(expandFrame)
      expandFrame = 0
    }
  }

  function finishCollapse() {
    clearCollapseFallback()
    if (!isCollapsing.value) {
      return
    }

    isCollapsing.value = false
    isInLayout.value = false
  }

  function finishOverlayClose() {
    clearOverlayCloseFallback()
    if (isCollapsed.value && isOverlayMounted.value && !isOverlayVisible.value) {
      isOverlayMounted.value = false
    }
  }

  function beginCollapse() {
    cancelExpandFrame()
    isExpanding.value = false
    if (prefersReducedMotion()) {
      isCollapsing.value = false
      isInLayout.value = false
      clearCollapseFallback()
      return
    }

    isCollapsing.value = true
    clearCollapseFallback()
    collapseFallbackTimer = window.setTimeout(() => {
      collapseFallbackTimer = 0
      finishCollapse()
    }, COLLAPSE_FALLBACK_MS)
  }

  function startExpandAnimation() {
    cancelExpandFrame()
    if (prefersReducedMotion()) {
      isExpanding.value = false
      return
    }

    isExpanding.value = true
    nextTick(() => {
      cancelExpandFrame()
      expandFrame = window.requestAnimationFrame(() => {
        expandFrame = 0
        isExpanding.value = false
      })
    })
  }

  watch(
    () => editor.state.uiSettings.sidebar?.collapsed,
    collapsed => {
      const nextCollapsed = Boolean(collapsed)
      if (nextCollapsed === isCollapsed.value) {
        return
      }

      isCollapsed.value = nextCollapsed
      clearOverlayCloseFallback()
      isOverlayVisible.value = false
      isOverlayMounted.value = false

      if (nextCollapsed) {
        isExpanding.value = false
        if (isInLayout.value) {
          beginCollapse()
        } else {
          isCollapsing.value = false
          isInLayout.value = false
        }
        return
      }

      cancelExpandFrame()
      isCollapsing.value = false
      clearCollapseFallback()
      isInLayout.value = true
      startExpandAnimation()
    }
  )

  watch(
    () => editor.state.uiSettings.sidebar?.iconOnly,
    iconOnly => {
      isIconOnly.value = Boolean(iconOnly)
    }
  )

  watch(
    () => editor.state.uiSettings.sidebar?.width,
    width => {
      sidebarWidth.value = resolveSidebarWidth(width)
    }
  )

  function showOverlay() {
    if (!isCollapsed.value || isCollapsing.value || isOverlayVisible.value) {
      return
    }

    // The overlay element is already laid out while detached (only visibility/opacity are
    // hidden), so both classes can be applied in the same tick: the CSS transition starts
    // from the detached styles without waiting for an extra animation frame.
    clearOverlayCloseFallback()
    isOverlayMounted.value = true
    isOverlayVisible.value = true
  }

  // Track proximity with a window-level pointermove instead of a fixed hot zone: the pointer
  // never has to hit an exact strip, and the invisible strip no longer blocks clicks in the
  // page content once the sidebar is collapsed.
  function handlePointerMove(event) {
    if (!isCollapsed.value || isCollapsing.value || isOverlayVisible.value) {
      return
    }

    // Do not reveal the sidebar while the user is dragging or selecting inside the page.
    if (event.buttons !== 0) {
      return
    }

    if (event.clientX <= revealDistance.value) {
      showOverlay()
    }
  }

  function hideOverlay() {
    if (!isCollapsed.value || !isOverlayMounted.value) {
      return
    }

    if (!isOverlayVisible.value) {
      return
    }

    isOverlayVisible.value = false
    if (prefersReducedMotion()) {
      finishOverlayClose()
      return
    }

    clearOverlayCloseFallback()
    overlayCloseFallbackTimer = window.setTimeout(() => {
      overlayCloseFallbackTimer = 0
      finishOverlayClose()
    }, OVERLAY_CLOSE_FALLBACK_MS)
  }

  function expandFromCollapsed() {
    cancelExpandFrame()
    clearCollapseFallback()
    clearOverlayCloseFallback()
    const wasOverlayVisible = isOverlayVisible.value
    isCollapsed.value = false
    isIconOnly.value = false
    persistSidebarState(false, false)
    isCollapsing.value = false
    isOverlayVisible.value = false
    isOverlayMounted.value = false
    isInLayout.value = true
    // 悬浮层已可见时直接钉住，避免先收缩到 0 再展开造成闪动。
    if (!wasOverlayVisible) {
      startExpandAnimation()
    } else {
      isExpanding.value = false
    }
  }

  // 底部按钮循环：完整展开 → 仅图标 → 悬浮展开 → 完整展开。
  function cycleSidebarMode() {
    const nextMode = nextSidebarMode(sidebarMode.value)
    const nextSettings = sidebarSettingsForMode(nextMode)
    if (nextMode === 'collapsed') {
      isCollapsed.value = true
      isIconOnly.value = nextSettings.iconOnly
      persistSidebarState(true, nextSettings.iconOnly)
      beginCollapse()
      return
    }

    if (isCollapsed.value) {
      expandFromCollapsed()
      return
    }

    isIconOnly.value = nextSettings.iconOnly
    persistSidebarState(false, nextSettings.iconOnly)
  }

  function persistSidebarState(collapsed, iconOnly) {
    const uiSettings = editor.getUiSettingsSnapshot()
    if (uiSettings.sidebar.collapsed === collapsed && Boolean(uiSettings.sidebar.iconOnly) === iconOnly) {
      return
    }

    uiSettings.sidebar.collapsed = collapsed
    uiSettings.sidebar.iconOnly = iconOnly
    editor.saveUiSettings(uiSettings)
  }

  function setSidebarWidth(width) {
    sidebarWidth.value = resolveSidebarWidth(width)
  }

  function persistSidebarWidth(width) {
    const nextWidth = resolveSidebarWidth(width)
    sidebarWidth.value = nextWidth
    const uiSettings = editor.getUiSettingsSnapshot()
    if (uiSettings.sidebar.width === nextWidth) {
      return
    }

    uiSettings.sidebar.width = nextWidth
    editor.saveUiSettings(uiSettings)
  }

  function completeTransition(event) {
    if (event?.propertyName && event.propertyName !== 'opacity') {
      return
    }

    if (isCollapsing.value) {
      finishCollapse()
      return
    }

    if (isCollapsed.value && isOverlayMounted.value && !isOverlayVisible.value) {
      finishOverlayClose()
    }
  }

  window.addEventListener('pointermove', handlePointerMove, { passive: true })

  onBeforeUnmount(() => {
    clearCollapseFallback()
    clearOverlayCloseFallback()
    cancelExpandFrame()
    window.removeEventListener('pointermove', handlePointerMove)
  })

  return {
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
  }
}
