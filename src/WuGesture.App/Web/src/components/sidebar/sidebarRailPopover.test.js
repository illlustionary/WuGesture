import { describe, expect, it } from 'vitest'
import { resolveSidebarPopoverLayout } from './sidebarRailPopover'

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
