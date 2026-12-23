import { describe, expect, it, vi } from 'vitest'
import type { ExtensionCatalogEntry, ExtensionSnapshot } from '@/utils/extensions'
import {
  createExtensionRowActions,
  createExtensionsToolbarActions,
  createExtensionUninstallConfirm,
  getInstallButtonState,
  getUninstallButtonState,
  getUpdateButtonState,
  isExtensionOperationPending,
  normalizeExtensionSettingsTab,
  resolveExtensionSettingsDetail,
  sameExtensionId,
  shouldShowUninstallConfirm
} from './extensionsSettingsModel'

function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: null,
    license: 'MIT',
    keywords: [],
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    directory: '',
    actions: [],
    ...overrides
  }
}

function createCatalogEntry(overrides: Partial<ExtensionCatalogEntry> = {}): ExtensionCatalogEntry {
  return {
    id: 'wugesture.volume-wheel',
    name: '滚轮音量',
    version: '2.1.0',
    author: 'catalog-author',
    description: null,
    license: 'Apache-2.0',
    homepage: null,
    keywords: [],
    minHostVersion: '1.18.0',
    apiVersion: 1,
    size: 1024,
    ...overrides
  }
}

describe('扩展设置页视图模型', () => {
  it('标签页仅接受 installed / browse（扩展库），其余回退已安装', () => {
    expect(normalizeExtensionSettingsTab('browse')).toBe('browse')
    expect(normalizeExtensionSettingsTab('installed')).toBe('installed')
    expect(normalizeExtensionSettingsTab('unknown')).toBe('installed')
    expect(normalizeExtensionSettingsTab(undefined)).toBe('installed')
  })

  it('详情优先匹配已安装扩展，其次匹配索引条目，匹配不到返回 null', () => {
    const installed = createExtension()
    const catalog = [
      createCatalogEntry(),
      createCatalogEntry({ id: 'wugesture.taskbar-control', name: '索引里的任务栏控制' })
    ]

    expect(resolveExtensionSettingsDetail('wugesture.volume-wheel', [installed], catalog)).toEqual({
      kind: 'catalog',
      entry: catalog[0]
    })
    expect(resolveExtensionSettingsDetail(' WUGESTURE.TASKBAR-CONTROL ', [installed], catalog)).toEqual({
      kind: 'installed',
      extension: installed
    })
    expect(resolveExtensionSettingsDetail('missing.ext', [installed], catalog)).toBeNull()
    expect(resolveExtensionSettingsDetail('', [installed], catalog)).toBeNull()
    expect(resolveExtensionSettingsDetail(null, [installed], catalog)).toBeNull()
  })

  it('安装与卸载按钮状态：任意操作进行中全部禁用，仅匹配条目显示处理中', () => {
    expect(getInstallButtonState(null, 'ext.a')).toEqual({ pending: false, disabled: false, label: '安装' })
    expect(getInstallButtonState({ extensionId: 'EXT.A', operation: 'install' }, 'ext.a')).toEqual({
      pending: true,
      disabled: true,
      label: '安装中…'
    })
    expect(getInstallButtonState({ extensionId: 'ext.a', operation: 'uninstall' }, 'ext.a')).toEqual({
      pending: false,
      disabled: true,
      label: '安装'
    })
    expect(getInstallButtonState({ extensionId: 'ext.b', operation: 'install' }, 'ext.a')).toEqual({
      pending: false,
      disabled: true,
      label: '安装'
    })

    expect(getUninstallButtonState(null, 'ext.a')).toEqual({ pending: false, disabled: false, label: '卸载' })
    expect(getUninstallButtonState({ extensionId: 'ext.a', operation: 'uninstall' }, 'ext.a')).toEqual({
      pending: true,
      disabled: true,
      label: '卸载中…'
    })
    expect(getUninstallButtonState({ extensionId: 'ext.a', operation: 'install' }, 'ext.a')).toEqual({
      pending: false,
      disabled: true,
      label: '卸载'
    })

    expect(getUpdateButtonState(null, 'ext.a')).toEqual({ pending: false, disabled: false, label: '更新' })
    expect(getUpdateButtonState({ extensionId: 'EXT.A', operation: 'update' }, 'ext.a')).toEqual({
      pending: true,
      disabled: true,
      label: '更新中…'
    })
    expect(getUpdateButtonState({ extensionId: 'ext.a', operation: 'install' }, 'ext.a')).toEqual({
      pending: false,
      disabled: true,
      label: '更新'
    })
    expect(getUpdateButtonState({ extensionId: 'ext.a', operation: 'uninstall' }, 'ext.a')).toEqual({
      pending: false,
      disabled: true,
      label: '更新'
    })
    expect(getUpdateButtonState({ extensionId: 'ext.b', operation: 'update' }, 'ext.a')).toEqual({
      pending: false,
      disabled: true,
      label: '更新'
    })
  })

  it('操作匹配与卸载确认判断忽略大小写并忽略空 id', () => {
    expect(sameExtensionId(' Ext.A ', 'ext.a')).toBe(true)
    expect(sameExtensionId('', '')).toBe(false)
    expect(sameExtensionId(null, 'ext.a')).toBe(false)
    expect(isExtensionOperationPending({ extensionId: 'Ext.A', operation: 'install' }, 'ext.a', 'install')).toBe(true)
    expect(isExtensionOperationPending({ extensionId: 'Ext.A', operation: 'install' }, 'ext.a', 'uninstall')).toBe(
      false
    )
    expect(isExtensionOperationPending(null, 'ext.a', 'install')).toBe(false)

    const extension = createExtension()
    expect(shouldShowUninstallConfirm('WUGESTURE.TASKBAR-CONTROL', extension)).toBe(true)
    expect(shouldShowUninstallConfirm('other.ext', extension)).toBe(false)
    expect(shouldShowUninstallConfirm(null, extension)).toBe(false)
    expect(shouldShowUninstallConfirm('wugesture.taskbar-control', null)).toBe(false)
  })
})

describe('扩展页工具区动作', () => {
  it('点击目录路径触发 open-folder；无目录时不触发', () => {
    const emitOpenFolder = vi.fn()
    let hasDirectory = true
    const actions = createExtensionsToolbarActions({
      hasDirectory: () => hasDirectory,
      isReloading: () => false,
      emitReload: vi.fn(),
      emitOpenFolder
    })

    actions.openFolder()
    expect(emitOpenFolder).toHaveBeenCalledTimes(1)
    expect(emitOpenFolder).toHaveBeenCalledWith()

    hasDirectory = false
    actions.openFolder()
    expect(emitOpenFolder).toHaveBeenCalledTimes(1)
  })

  it('点击重载触发 reload；重载进行中忽略重复触发', () => {
    const emitReload = vi.fn()
    let isReloading = false
    const actions = createExtensionsToolbarActions({
      hasDirectory: () => true,
      isReloading: () => isReloading,
      emitReload,
      emitOpenFolder: vi.fn()
    })

    actions.reload()
    expect(emitReload).toHaveBeenCalledTimes(1)

    isReloading = true
    actions.reload()
    expect(emitReload).toHaveBeenCalledTimes(1)
  })
})

describe('卸载确认弹窗控制器', () => {
  function createConfirmHarness(
    options: { initialConfirmId?: string; pendingOperation?: boolean; pendingUninstall?: boolean } = {}
  ) {
    const extension = createExtension()
    const emitUninstall = vi.fn()
    let pendingOperation = Boolean(options.pendingOperation)
    let pendingUninstall = Boolean(options.pendingUninstall)
    const confirm = createExtensionUninstallConfirm({
      initialConfirmId: options.initialConfirmId ?? null,
      getExtension: () => extension,
      isPendingOperation: () => pendingOperation,
      isPendingUninstall: () => pendingUninstall,
      emitUninstall
    })
    return {
      extension,
      emitUninstall,
      confirm,
      setPendingOperation: (value: boolean) => {
        pendingOperation = value
      },
      setPendingUninstall: (value: boolean) => {
        pendingUninstall = value
      }
    }
  }

  it('打开弹窗显示删除目录且不可恢复的提示', () => {
    const { confirm } = createConfirmHarness({ initialConfirmId: 'WUGESTURE.TASKBAR-CONTROL' })

    expect(confirm.open.value).toBe(true)
    expect(confirm.message.value).toBe(
      '卸载扩展「任务栏控制」将删除该插件的目录（标识：wugesture.taskbar-control），且无法恢复。'
    )
  })

  it('确认触发 uninstall 并携带扩展 id；取消/关闭只关闭弹窗不触发 uninstall', () => {
    const { extension, emitUninstall, confirm } = createConfirmHarness()

    expect(confirm.open.value).toBe(false)
    confirm.request(extension)
    expect(confirm.open.value).toBe(true)

    confirm.confirm()
    expect(emitUninstall).toHaveBeenCalledTimes(1)
    expect(emitUninstall).toHaveBeenCalledWith('wugesture.taskbar-control')

    confirm.cancel()
    expect(confirm.open.value).toBe(false)
    expect(emitUninstall).toHaveBeenCalledTimes(1)
    confirm.confirm()
    expect(emitUninstall).toHaveBeenCalledTimes(1)
  })

  it('已有操作进行中时不能打开或确认卸载；当前卸载进行中时不能取消', () => {
    const { extension, emitUninstall, confirm, setPendingOperation, setPendingUninstall } = createConfirmHarness()

    setPendingOperation(true)
    confirm.request(extension)
    expect(confirm.open.value).toBe(false)
    confirm.confirm()
    expect(emitUninstall).not.toHaveBeenCalled()

    setPendingOperation(false)
    confirm.request(extension)
    expect(confirm.open.value).toBe(true)

    setPendingUninstall(true)
    confirm.cancel()
    expect(confirm.open.value).toBe(true)
    confirm.confirm()
    expect(emitUninstall).not.toHaveBeenCalled()
  })

  it('reset 清空确认状态', () => {
    const { extension, confirm } = createConfirmHarness()
    confirm.request(extension)
    expect(confirm.open.value).toBe(true)

    confirm.reset()
    expect(confirm.open.value).toBe(false)
  })
})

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
