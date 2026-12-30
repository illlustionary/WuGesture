import { describe, expect, it } from 'vitest'
import {
  nextSidebarMode,
  resolveSidebarMode,
  SIDEBAR_MODE_CONTROLS,
  SIDEBAR_MODE_ORDER,
  sidebarSettingsForMode
} from './sidebarModes'

describe('侧栏三态模式', () => {
  it('按完整展开 → 仅图标 → 悬浮展开 → 完整展开循环', () => {
    expect(SIDEBAR_MODE_ORDER).toEqual(['expanded', 'rail', 'collapsed'])
    expect(nextSidebarMode('expanded')).toBe('rail')
    expect(nextSidebarMode('rail')).toBe('collapsed')
    expect(nextSidebarMode('collapsed')).toBe('expanded')
    expect(nextSidebarMode('unknown')).toBe('expanded')
  })

  it('根据持久化字段解析当前模式，收起优先于仅图标', () => {
    expect(resolveSidebarMode({ collapsed: false, iconOnly: false })).toBe('expanded')
    expect(resolveSidebarMode({ collapsed: false, iconOnly: true })).toBe('rail')
    expect(resolveSidebarMode({ collapsed: true, iconOnly: false })).toBe('collapsed')
    expect(resolveSidebarMode({ collapsed: true, iconOnly: true })).toBe('collapsed')
    expect(resolveSidebarMode(undefined)).toBe('expanded')
  })

  it('每个模式映射到对应的持久化设置', () => {
    expect(sidebarSettingsForMode('expanded')).toEqual({ collapsed: false, iconOnly: false })
    expect(sidebarSettingsForMode('rail')).toEqual({ collapsed: false, iconOnly: true })
    expect(sidebarSettingsForMode('collapsed')).toEqual({ collapsed: true, iconOnly: true })
  })

  it('三态按钮图标互不相同，并给出切换到下一模式的提示', () => {
    expect(SIDEBAR_MODE_CONTROLS.expanded).toEqual({
      icon: 'panel-left-contract',
      label: '切换到仅图标'
    })
    expect(SIDEBAR_MODE_CONTROLS.rail).toEqual({
      icon: 'panel-left',
      label: '切换到悬浮展开'
    })
    expect(SIDEBAR_MODE_CONTROLS.collapsed).toEqual({
      icon: 'panel-left-expand',
      label: '切换为完整展开'
    })
    const icons = Object.values(SIDEBAR_MODE_CONTROLS).map(control => control.icon)
    expect(new Set(icons).size).toBe(3)
  })
})
