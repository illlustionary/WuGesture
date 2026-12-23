import { describe, expect, it } from 'vitest'
import type { ExtensionCatalogEntry, ExtensionSnapshot } from '@/utils/extensions'
import {
  getInstallButtonState,
  getUninstallButtonState,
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
  it('标签页仅接受 installed / browse，其余回退已安装', () => {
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
