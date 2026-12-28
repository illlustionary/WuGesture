import { describe, expect, it } from 'vitest'
import {
  findExtension,
  formatExtensionActionLabel,
  formatExtensionActionResultMessage,
  getExtensionDirectory,
  getExtensionInstalledBadge,
  getExtensionLibraryBadge,
  getExtensionLibraryListBadge,
  getExtensionLibraryListVersionLabel,
  getExtensionStatusBadge,
  getExtensionUnavailableReason,
  isExtensionActionAvailable,
  normalizeExtensionSnapshot
} from './extensions'
import { createCatalogEntry, createExtension } from './extensions/testFixtures'

describe('extension directory and badges', () => {
  it('扩展目录优先使用自身 directory，缺失时用扩展根目录与 id 拼接', () => {
    expect(
      getExtensionDirectory(
        createExtension({ id: 'ext.a', directory: 'C:\\custom\\ext.a' }),
        'C:\\Users\\demo\\extensions'
      )
    ).toBe('C:\\custom\\ext.a')
    expect(getExtensionDirectory(createExtension({ id: 'ext.a' }), 'C:\\Users\\demo\\extensions')).toBe(
      'C:\\Users\\demo\\extensions\\ext.a'
    )
    expect(getExtensionDirectory(createExtension({ id: 'ext.a' }), 'C:\\Users\\demo\\extensions\\')).toBe(
      'C:\\Users\\demo\\extensions\\ext.a'
    )
    expect(getExtensionDirectory(createExtension({ id: 'ext.a' }), 'C:/Users/demo/extensions/')).toBe(
      'C:/Users/demo/extensions/ext.a'
    )
    expect(getExtensionDirectory(createExtension({ id: 'ext.a' }), '')).toBe('')
    expect(getExtensionDirectory(createExtension({ id: 'ext.a', directory: '  ' }), '')).toBe('')
    expect(getExtensionDirectory(null, 'C:\\extensions')).toBe('')
  })

  it('状态徽标仅在 loaded 且可更新时显示「可更新」，其它状态保持原文案与色调', () => {
    expect(getExtensionStatusBadge(createExtension({ status: 'loaded' }), false)).toEqual({
      label: '已安装',
      tone: 'success'
    })
    expect(getExtensionStatusBadge(createExtension({ status: 'loaded' }), true)).toEqual({
      label: '可更新',
      tone: 'update'
    })
    expect(getExtensionStatusBadge(createExtension({ status: 'disabled' }), true)).toEqual({
      label: '已禁用',
      tone: 'neutral'
    })
    expect(getExtensionStatusBadge(createExtension({ status: 'manifestInvalid' }), true)).toEqual({
      label: '清单无效',
      tone: 'error'
    })
    expect(getExtensionStatusBadge(null, true)).toEqual({ label: '未知状态', tone: 'error' })
  })

  it('扩展库徽标区分未安装、已安装与可更新，文案与色调来自同一 helper', () => {
    const installed = [createExtension({ id: 'ext.installed', version: '1.0.0' })]
    const installedEntry = createCatalogEntry({ id: 'EXT.INSTALLED', version: '1.0.0' })
    const updateEntry = createCatalogEntry({ id: 'ext.installed', version: '2.0.0' })
    const freshEntry = createCatalogEntry({ id: 'ext.fresh', version: '1.0.0' })

    expect(getExtensionLibraryBadge(freshEntry, installed)).toBeNull()
    expect(getExtensionLibraryBadge(installedEntry, installed)).toEqual({ label: '已安装', tone: 'installed' })
    expect(getExtensionLibraryBadge(updateEntry, installed)).toEqual({ label: '可更新', tone: 'update' })
    expect(getExtensionInstalledBadge(false)).toEqual({ label: '已安装', tone: 'installed' })
    expect(getExtensionInstalledBadge(true)).toEqual({ label: '可更新', tone: 'update' })
  })

  it('扩展库列表徽标仅在已安装且不可更新时显示「已安装」，可更新与未安装均为 null', () => {
    const installed = [createExtension({ id: 'ext.installed', version: '1.1.2' })]
    const upToDateEntry = createCatalogEntry({ id: 'ext.installed', version: '1.1.2' })
    const updateEntry = createCatalogEntry({ id: 'ext.installed', version: '1.1.3' })
    const freshEntry = createCatalogEntry({ id: 'ext.fresh', version: '1.0.0' })

    expect(getExtensionLibraryListBadge(freshEntry, installed)).toBeNull()
    expect(getExtensionLibraryListBadge(upToDateEntry, installed)).toEqual({ label: '已安装', tone: 'installed' })
    expect(getExtensionLibraryListBadge(updateEntry, installed)).toBeNull()
    expect(getExtensionLibraryListBadge(null, installed)).toBeNull()
    // 详情弹窗共用的 getExtensionLibraryBadge 保持原行为：可更新时仍返回「可更新」。
    expect(getExtensionLibraryBadge(updateEntry, installed)).toEqual({ label: '可更新', tone: 'update' })
    expect(getExtensionLibraryBadge(upToDateEntry, installed)).toEqual({ label: '已安装', tone: 'installed' })
  })
})

describe('extension library list version labels', () => {
  it('可更新时显示 v旧版本 -> v新版本，其余显示 v索引版本并回退未知版本', () => {
    const installed = [createExtension({ id: 'ext.installed', version: '1.1.2' })]
    const updateEntry = createCatalogEntry({ id: 'ext.installed', version: '1.1.3' })
    const sameEntry = createCatalogEntry({ id: 'ext.installed', version: '1.1.2' })
    const olderEntry = createCatalogEntry({ id: 'ext.installed', version: '1.0.0' })
    const freshEntry = createCatalogEntry({ id: 'ext.fresh', version: '2.1.0' })
    const unknownFresh = createCatalogEntry({ id: 'ext.unknown', version: '' })

    expect(getExtensionLibraryListVersionLabel(updateEntry, installed)).toBe('v1.1.2 -> v1.1.3')
    expect(getExtensionLibraryListVersionLabel(sameEntry, installed)).toBe('v1.1.2')
    expect(getExtensionLibraryListVersionLabel(olderEntry, installed)).toBe('v1.0.0')
    expect(getExtensionLibraryListVersionLabel(freshEntry, installed)).toBe('v2.1.0')
    expect(getExtensionLibraryListVersionLabel(unknownFresh, installed)).toBe('未知版本')
    expect(getExtensionLibraryListVersionLabel(null, installed)).toBe('未知版本')
    expect(getExtensionLibraryListVersionLabel(updateEntry, [])).toBe('v1.1.3')
  })
})

describe('extension availability helpers', () => {
  it('仅 loaded 且 enabled 时可用', () => {
    expect(isExtensionActionAvailable(createExtension())).toBe(true)
    expect(isExtensionActionAvailable(createExtension({ enabled: false }))).toBe(false)
    expect(isExtensionActionAvailable(createExtension({ status: 'disabled' }))).toBe(false)
    expect(isExtensionActionAvailable(createExtension({ status: 'initFailed' }))).toBe(false)
    expect(isExtensionActionAvailable(null)).toBe(false)
  })

  it('禁用与加载失败返回对应中文原因', () => {
    expect(getExtensionUnavailableReason(createExtension())).toBe('')
    expect(getExtensionUnavailableReason(null)).toBe('未找到扩展。')
    expect(getExtensionUnavailableReason(createExtension({ enabled: false }))).toBe('扩展已禁用。')
    expect(getExtensionUnavailableReason(createExtension({ status: 'disabled' }))).toBe('扩展已禁用。')
    expect(getExtensionUnavailableReason(createExtension({ status: 'manifestInvalid' }))).toContain('清单无效')
    expect(getExtensionUnavailableReason(createExtension({ status: 'apiUnsupported' }))).toContain('接口版本')
    expect(getExtensionUnavailableReason(createExtension({ status: 'hostTooOld' }))).toContain('宿主版本')
    expect(getExtensionUnavailableReason(createExtension({ status: 'loadFailed' }))).toContain('加载失败')
    expect(getExtensionUnavailableReason(createExtension({ status: 'entryNotFound' }))).toContain('入口')
    expect(getExtensionUnavailableReason(createExtension({ status: 'initFailed' }))).toContain('初始化失败')
  })

  it('按 id 忽略大小写查找扩展', () => {
    const extension = createExtension()
    expect(findExtension([extension], ' WUGESTURE.TASKBAR-CONTROL ')).toBe(extension)
    expect(findExtension([extension], '')).toBeNull()
    expect(findExtension([extension], 'missing')).toBeNull()
    expect(normalizeExtensionSnapshot({ id: 'x' })).toMatchObject({ id: 'x', status: 'loadFailed', enabled: false })
  })
})

describe('extension action labels', () => {
  it('扩展动作标签使用名称，缺失时回退到扩展与动作 id', () => {
    expect(formatExtensionActionLabel('ext.a', 'hide')).toBe('扩展: ext.a/hide')
    expect(formatExtensionActionLabel('', '')).toBe('扩展动作')
    expect(formatExtensionActionLabel(' ext.a ', ' hide ')).toBe('扩展: ext.a/hide')
  })

  it('执行结果文案包含动作名、失败原因与超时提示', () => {
    const extensions = [createExtension()]

    expect(
      formatExtensionActionResultMessage(
        { extensionId: 'wugesture.taskbar-control', actionId: 'hide', success: true, error: null },
        extensions
      )
    ).toBe('已执行扩展动作「隐藏任务栏」。')

    expect(
      formatExtensionActionResultMessage(
        { extensionId: 'wugesture.taskbar-control', actionId: 'hide', success: false, error: '窗口未找到' },
        extensions
      )
    ).toBe('扩展动作「隐藏任务栏」执行失败：窗口未找到')

    expect(
      formatExtensionActionResultMessage(
        {
          extensionId: 'wugesture.taskbar-control',
          actionId: 'hide',
          success: false,
          error: '执行超时，未收到宿主响应。',
          timedOut: true
        },
        extensions
      )
    ).toBe('扩展动作「隐藏任务栏」执行超时，请稍后重试。')

    expect(
      formatExtensionActionResultMessage(
        { extensionId: 'missing.ext', actionId: 'run', success: false, error: '' },
        extensions
      )
    ).toBe('扩展动作「run」执行失败：未知错误')
  })
})
