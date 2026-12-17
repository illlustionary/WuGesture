import { describe, expect, it } from 'vitest'
import { resolveAppShellClasses } from './windowChrome'

describe('resolveAppShellClasses', () => {
  it('标题栏显示且窗口未最大化时仅附加内容圆角类', () => {
    expect(resolveAppShellClasses({ appearance: { hideTitleBar: false } }, false)).toEqual([
      'app-shell--content-rounded'
    ])
  })

  it('标题栏显示且窗口最大化时不附加任何类', () => {
    expect(resolveAppShellClasses({ appearance: { hideTitleBar: false } }, true)).toEqual([])
  })

  it('隐藏标题栏且窗口未最大化时附加无边框标记与内容圆角类', () => {
    expect(resolveAppShellClasses({ appearance: { hideTitleBar: true } }, false)).toEqual([
      'app-shell--frameless',
      'app-shell--content-rounded'
    ])
  })

  it('隐藏标题栏且窗口最大化时仅保留无边框标记', () => {
    expect(resolveAppShellClasses({ appearance: { hideTitleBar: true } }, true)).toEqual(['app-shell--frameless'])
  })

  it.each([
    [false, false, ['app-shell--content-rounded']],
    [false, true, []],
    [true, false, ['app-shell--frameless', 'app-shell--content-rounded']],
    [true, true, ['app-shell--frameless']]
  ])('hideTitleBar=%s、maximized=%s 的完整组合', (hideTitleBar, isWindowMaximized, expected) => {
    expect(resolveAppShellClasses({ appearance: { hideTitleBar } }, isWindowMaximized)).toEqual(expected)
  })

  it('frameless 标记只由 hideTitleBar 决定，内容圆角类只由非最大化决定', () => {
    for (const hideTitleBar of [false, true]) {
      expect(resolveAppShellClasses({ appearance: { hideTitleBar } }, false)).toContain('app-shell--content-rounded')
      expect(resolveAppShellClasses({ appearance: { hideTitleBar } }, true)).not.toContain('app-shell--content-rounded')
      expect(resolveAppShellClasses({ appearance: { hideTitleBar } }, false).includes('app-shell--frameless')).toBe(
        hideTitleBar
      )
      expect(resolveAppShellClasses({ appearance: { hideTitleBar } }, true).includes('app-shell--frameless')).toBe(
        hideTitleBar
      )
    }
  })

  it('设置缺失或最大化标记缺省时安全回落', () => {
    expect(resolveAppShellClasses(undefined, false)).toEqual(['app-shell--content-rounded'])
    expect(resolveAppShellClasses(null, true)).toEqual([])
    expect(resolveAppShellClasses(undefined)).toEqual(['app-shell--content-rounded'])
    expect(resolveAppShellClasses({ appearance: { hideTitleBar: true } })).toEqual([
      'app-shell--frameless',
      'app-shell--content-rounded'
    ])
  })
})
