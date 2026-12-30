import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  createRailPopoverHoverTimer,
  resolveSidebarPopoverLayout,
  SIDEBAR_RAIL_POPOVER_HOVER_DELAY_MS
} from './sidebarRailPopover'

describe('resolveSidebarPopoverLayout', () => {
  it('默认贴在触发图标右侧，顶部与图标对齐', () => {
    const layout = resolveSidebarPopoverLayout({
      anchor: { left: 16, right: 64, top: 120 },
      viewport: { width: 1280, height: 800 },
      popoverHeight: 200,
      width: 300,
      gap: 8,
      margin: 12
    })

    expect(layout).toMatchObject({
      left: 72,
      top: 120,
      width: 300,
      maxHeight: 776,
      placement: 'right',
      transformOrigin: 'left top',
      enterX: -8
    })
  })

  it('底部空间不足时把气泡顶部夹紧到视口内', () => {
    const layout = resolveSidebarPopoverLayout({
      anchor: { left: 16, right: 64, top: 720 },
      viewport: { width: 1280, height: 800 },
      popoverHeight: 200
    })

    expect(layout.top).toBe(588)
    expect(layout.placement).toBe('right')
  })

  it('右侧空间不足时翻到图标左侧并从右向左生长', () => {
    const layout = resolveSidebarPopoverLayout({
      anchor: { left: 1000, right: 1060, top: 100 },
      viewport: { width: 1280, height: 800 },
      popoverHeight: 200,
      width: 300,
      gap: 8,
      margin: 12
    })

    expect(layout).toMatchObject({
      left: 692,
      placement: 'left',
      transformOrigin: 'right top',
      enterX: 8
    })
  })

  it('窄视口下收窄气泡宽度并限制最大高度', () => {
    const layout = resolveSidebarPopoverLayout({
      anchor: { left: 16, right: 64, top: 40 },
      viewport: { width: 320, height: 300 },
      popoverHeight: 500,
      width: 300,
      margin: 12
    })

    expect(layout.width).toBe(296)
    expect(layout.maxHeight).toBe(276)
    expect(layout.left).toBeGreaterThanOrEqual(12)
    expect(layout.left + layout.width).toBeLessThanOrEqual(320 - 12)
  })
})

describe('createRailPopoverHoverTimer', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('默认悬停 500ms 后才触发打开回调', () => {
    vi.useFakeTimers()
    const opened = []
    const timer = createRailPopoverHoverTimer((key, trigger) => opened.push([key, trigger]))
    const trigger = {}

    timer.schedule('category', trigger)
    vi.advanceTimersByTime(SIDEBAR_RAIL_POPOVER_HOVER_DELAY_MS - 1)
    expect(opened).toEqual([])

    vi.advanceTimersByTime(1)
    expect(opened).toEqual([['category', trigger]])
  })

  it('切换到其他图标时只保留最后一次悬停，取消后不触发', () => {
    vi.useFakeTimers()
    const opened = []
    const timer = createRailPopoverHoverTimer((key, trigger) => opened.push([key, trigger]))

    timer.schedule('category', 'category-trigger')
    vi.advanceTimersByTime(300)
    timer.schedule('application', 'application-trigger')
    vi.advanceTimersByTime(500)
    expect(opened).toEqual([['application', 'application-trigger']])

    timer.schedule('edge', 'edge-trigger')
    timer.cancel('edge')
    vi.advanceTimersByTime(500)
    expect(opened).toHaveLength(1)
  })

  it('取消其他图标的悬停不影响当前待打开项', () => {
    vi.useFakeTimers()
    const opened = []
    const timer = createRailPopoverHoverTimer((key, trigger) => opened.push([key, trigger]))

    timer.schedule('application', 'application-trigger')
    timer.cancel('category')
    vi.advanceTimersByTime(500)
    expect(opened).toEqual([['application', 'application-trigger']])
  })

  it('延迟为 0ms 时进入图标立即打开，不等待计时器', () => {
    vi.useFakeTimers()
    const opened = []
    const timer = createRailPopoverHoverTimer((key, trigger) => opened.push([key, trigger]), { delay: 0 })

    timer.schedule('category', 'category-trigger')
    expect(opened).toEqual([['category', 'category-trigger']])
    vi.advanceTimersByTime(500)
    expect(opened).toHaveLength(1)
  })

  it('每次调度动态读取延迟函数，设置修改后立即生效', () => {
    vi.useFakeTimers()
    const opened = []
    let delay = 1200
    const timer = createRailPopoverHoverTimer((key, trigger) => opened.push([key, trigger]), {
      delay: () => delay
    })

    timer.schedule('category', 'category-trigger')
    vi.advanceTimersByTime(1199)
    expect(opened).toEqual([])
    vi.advanceTimersByTime(1)
    expect(opened).toEqual([['category', 'category-trigger']])

    delay = 0
    timer.schedule('application', 'application-trigger')
    expect(opened).toEqual([
      ['category', 'category-trigger'],
      ['application', 'application-trigger']
    ])
  })

  it('自定义延迟收敛到 0-3000ms 范围', () => {
    vi.useFakeTimers()
    const opened = []
    let delay = 5000
    const timer = createRailPopoverHoverTimer((key, trigger) => opened.push([key, trigger]), {
      delay: () => delay
    })

    timer.schedule('category', 'category-trigger')
    vi.advanceTimersByTime(2999)
    expect(opened).toEqual([])
    vi.advanceTimersByTime(1)
    expect(opened).toEqual([['category', 'category-trigger']])

    delay = -10
    timer.schedule('application', 'application-trigger')
    expect(opened).toEqual([
      ['category', 'category-trigger'],
      ['application', 'application-trigger']
    ])
  })
})
