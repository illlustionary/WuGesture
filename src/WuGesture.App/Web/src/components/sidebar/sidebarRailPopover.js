import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'

export const SIDEBAR_RAIL_POPOVER_HOVER_DELAY_MS = 500

/** @param {number | (() => number | null | undefined)} delay */
function resolveHoverDelay(delay) {
  const limits = GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay
  const raw = typeof delay === 'function' ? delay() : delay
  const parsed = Number.parseInt(String(raw ?? ''), 10)
  if (!Number.isFinite(parsed)) {
    return limits.fallback
  }

  return Math.min(limits.max, Math.max(limits.min, parsed))
}

/**
 * rail 分组气泡的悬停延时控制器：同一时间只保留一个待打开图标，
 * 悬停达到延时后触发回调；切换到其他图标或离开图标时取消待打开项。
 * delay 可为数字或每次调度时读取的函数；0ms 进入图标即同步打开。
 * @param {(key: string, trigger: HTMLElement | null) => void} onOpen
 * @param {{ delay?: number | (() => number | null | undefined) }} [options]
 */
export function createRailPopoverHoverTimer(onOpen, options = {}) {
  const { delay = SIDEBAR_RAIL_POPOVER_HOVER_DELAY_MS } = options
  let timer = null
  let pendingKey = ''

  function cancel(key) {
    if (key !== undefined && key !== pendingKey) {
      return
    }
    if (timer !== null) {
      clearTimeout(timer)
      timer = null
    }
    pendingKey = ''
  }

  function schedule(key, trigger) {
    cancel()
    if (!key || !trigger) {
      return
    }

    const wait = resolveHoverDelay(delay)
    if (wait <= 0) {
      onOpen?.(key, trigger)
      return
    }

    pendingKey = key
    timer = setTimeout(() => {
      timer = null
      pendingKey = ''
      onOpen?.(key, trigger)
    }, wait)
  }

  return { schedule, cancel }
}

/**
 * 计算 rail 分组气泡相对触发图标的固定定位。
 * 纯函数便于单测：默认贴在图标右侧，空间不足时翻到左侧，并在视口内夹紧。
 */
export function resolveSidebarPopoverLayout({
  anchor,
  viewport,
  popoverHeight = 0,
  width = 300,
  gap = 8,
  margin = 12
}) {
  const viewportWidth = Math.max(0, Number(viewport?.width) || 0)
  const viewportHeight = Math.max(0, Number(viewport?.height) || 0)
  const maxWidth = Math.max(200, viewportWidth - margin * 2)
  const resolvedWidth = Math.max(200, Math.min(Number(width) || 300, maxWidth))
  const maxHeight = Math.max(160, viewportHeight - margin * 2)
  const anchorLeft = Number(anchor?.left) || 0
  const anchorRight = Number(anchor?.right) || anchorLeft
  const anchorTop = Number(anchor?.top) || 0

  const spaceRight = viewportWidth - margin - (anchorRight + gap)
  const spaceLeft = anchorLeft - gap - margin
  const placeRight = spaceRight >= resolvedWidth || spaceRight >= spaceLeft
  const preferredLeft = placeRight ? anchorRight + gap : anchorLeft - gap - resolvedWidth
  const left = Math.max(margin, Math.min(preferredLeft, Math.max(margin, viewportWidth - margin - resolvedWidth)))
  const measuredHeight = Math.min(Math.max(Number(popoverHeight) || 0, 0), maxHeight)
  const maxTop = Math.max(margin, viewportHeight - margin - measuredHeight)
  const top = Math.max(margin, Math.min(anchorTop, maxTop))

  return {
    left: Math.round(left),
    top: Math.round(top),
    width: Math.round(resolvedWidth),
    maxHeight: Math.round(maxHeight),
    placement: placeRight ? 'right' : 'left',
    transformOrigin: placeRight ? 'left top' : 'right top',
    enterX: placeRight ? -8 : 8
  }
}
