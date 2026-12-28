import { describe, expect, it, vi } from 'vitest'
import { createCatalogEntry } from '@/utils/extensions/testFixtures'
import { createExtensionRowActions } from './extensionsSettingsModel'

describe('扩展列表整行与行内操作交互', () => {
  function createHarness() {
    const openDetail = vi.fn()
    const requestInstall = vi.fn()
    const requestUpdate = vi.fn()
    const actions = createExtensionRowActions({ openDetail, requestInstall, requestUpdate })
    return { actions, openDetail, requestInstall, requestUpdate }
  }

  it('点击整行打开对应详情，空 id 不触发', () => {
    const { actions, openDetail, requestInstall } = createHarness()

    actions.rowClick(' ext.alpha ')
    expect(openDetail).toHaveBeenCalledTimes(1)
    expect(openDetail).toHaveBeenCalledWith('ext.alpha')
    expect(requestInstall).not.toHaveBeenCalled()

    actions.rowClick('   ')
    actions.rowClick('')
    expect(openDetail).toHaveBeenCalledTimes(1)
  })

  it('行上的 Enter/Space 打开详情并阻止默认行为；其它按键与行内目标不触发行激活', () => {
    const { actions, openDetail } = createHarness()
    const row = { tag: 'article' }
    const innerButton = { tag: 'button' }
    const createKeyEvent = (key: string, target: unknown, currentTarget: unknown) => ({
      key,
      target,
      currentTarget,
      preventDefault: vi.fn()
    })

    const enterEvent = createKeyEvent('Enter', row, row)
    expect(actions.rowKeydown(enterEvent, 'ext.alpha')).toBe(true)
    expect(enterEvent.preventDefault).toHaveBeenCalledTimes(1)
    expect(openDetail).toHaveBeenLastCalledWith('ext.alpha')

    const spaceEvent = createKeyEvent(' ', row, row)
    expect(actions.rowKeydown(spaceEvent, 'ext.alpha')).toBe(true)
    expect(spaceEvent.preventDefault).toHaveBeenCalledTimes(1)
    expect(openDetail).toHaveBeenCalledTimes(2)

    const otherKeyEvent = createKeyEvent('Tab', row, row)
    expect(actions.rowKeydown(otherKeyEvent, 'ext.alpha')).toBe(false)
    expect(otherKeyEvent.preventDefault).not.toHaveBeenCalled()

    const innerKeyEvent = createKeyEvent('Enter', innerButton, row)
    expect(actions.rowKeydown(innerKeyEvent, 'ext.alpha')).toBe(false)
    expect(innerKeyEvent.preventDefault).not.toHaveBeenCalled()
    expect(openDetail).toHaveBeenCalledTimes(2)
  })

  it('行内安装按钮阻止冒泡且只触发安装不打开详情；行内不再提供详情按钮', () => {
    const { actions, openDetail, requestInstall, requestUpdate } = createHarness()
    expect('detailClick' in actions).toBe(false)

    const entry = createCatalogEntry()
    const stopInstall = vi.fn()
    actions.installClick({ stopPropagation: stopInstall }, entry)
    expect(stopInstall).toHaveBeenCalledTimes(1)
    expect(requestInstall).toHaveBeenCalledTimes(1)
    expect(requestInstall).toHaveBeenCalledWith(entry)
    expect(openDetail).not.toHaveBeenCalled()
    expect(requestUpdate).not.toHaveBeenCalled()
  })

  it('行内更新按钮阻止冒泡且只触发更新，空 id 不触发', () => {
    const { actions, openDetail, requestInstall, requestUpdate } = createHarness()
    const stopUpdate = vi.fn()
    actions.updateClick({ stopPropagation: stopUpdate }, ' ext.alpha ')
    expect(stopUpdate).toHaveBeenCalledTimes(1)
    expect(requestUpdate).toHaveBeenCalledTimes(1)
    expect(requestUpdate).toHaveBeenCalledWith('ext.alpha')
    expect(openDetail).not.toHaveBeenCalled()
    expect(requestInstall).not.toHaveBeenCalled()

    actions.updateClick({ stopPropagation: vi.fn() }, '   ')
    expect(requestUpdate).toHaveBeenCalledTimes(1)
  })
})
