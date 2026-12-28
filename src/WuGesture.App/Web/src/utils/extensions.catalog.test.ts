import { describe, expect, it } from 'vitest'
import {
  findCatalogEntry,
  getExtensionLibraryEntries,
  getExtensionKeywordsLabel,
  getVisibleExtensionKeywords,
  isExtensionInstalled,
  normalizeExtensionCatalogEntry,
  normalizeExtensionCatalogPayload
} from './extensions'
import { createCatalogEntry, createExtension } from './extensions/testFixtures'

describe('extension catalog normalization', () => {
  it('归一化扩展索引条目与错误信息，补齐默认值并丢弃空 id 与重复项', () => {
    const payload = normalizeExtensionCatalogPayload({
      type: 'extension-catalog',
      entries: [
        {
          id: ' ext.catalog ',
          name: ' 滚轮音量 ',
          version: ' 2.1.0 ',
          author: ' author ',
          description: '  ',
          license: 'Apache-2.0',
          homepage: ' https://example.com/ext ',
          keywords: [' Volume ', 'volume', 'wheel'],
          minHostVersion: ' 1.18.0 ',
          apiVersion: '1',
          size: '20480'
        },
        { id: 'EXT.CATALOG', name: '重复条目' },
        { id: '' },
        { id: 'ext.minimal' }
      ],
      error: '  索引部分条目解析失败  '
    })

    expect(payload.error).toBe('索引部分条目解析失败')
    expect(payload.entries).toHaveLength(2)
    expect(payload.entries[0]).toEqual({
      id: 'ext.catalog',
      name: '滚轮音量',
      version: '2.1.0',
      author: 'author',
      description: null,
      license: 'Apache-2.0',
      homepage: 'https://example.com/ext',
      keywords: ['Volume', 'wheel'],
      minHostVersion: '1.18.0',
      apiVersion: 1,
      size: 20480
    })
    expect(payload.entries[1]).toMatchObject({
      id: 'ext.minimal',
      name: 'ext.minimal',
      version: '',
      author: '',
      description: null,
      license: '',
      homepage: null,
      keywords: [],
      minHostVersion: '',
      apiVersion: 0,
      size: 0
    })
  })

  it('非对象负载回退为空索引与空错误，缺少名称回退 id', () => {
    expect(normalizeExtensionCatalogPayload(null)).toEqual({ entries: [], error: null })
    expect(normalizeExtensionCatalogPayload({ entries: 'bad', error: '  ' })).toEqual({
      entries: [],
      error: null
    })
    expect(normalizeExtensionCatalogEntry({ id: ' ext.a ' })).toMatchObject({ id: 'ext.a', name: 'ext.a' })
    expect(normalizeExtensionCatalogEntry({ id: '' })).toBeNull()
    const catalog = [createCatalogEntry()]
    expect(findCatalogEntry(catalog, ' WUGESTURE.VOLUME-WHEEL ')).toBe(catalog[0])
    expect(findCatalogEntry(catalog, '')).toBeNull()
    expect(findCatalogEntry(catalog, 'missing.ext')).toBeNull()
  })
})

describe('extension install state helpers', () => {
  it('按 id 忽略大小写判断是否已安装，扩展库保留全部索引条目（含已安装项）并去重', () => {
    const installed = [createExtension({ id: 'ext.installed', name: '已安装扩展' })]
    const catalog = [
      createCatalogEntry({ id: 'EXT.INSTALLED', name: '索引中的已安装扩展' }),
      createCatalogEntry({ id: 'ext.fresh', name: '新插件' }),
      createCatalogEntry({ id: 'EXT.FRESH', name: '重复的新插件' }),
      createCatalogEntry({ id: '', name: '无效条目' })
    ]

    expect(isExtensionInstalled(installed, 'EXT.INSTALLED')).toBe(true)
    expect(isExtensionInstalled(installed, ' ext.installed ')).toBe(true)
    expect(isExtensionInstalled(installed, 'ext.fresh')).toBe(false)
    expect(isExtensionInstalled([], 'ext.installed')).toBe(false)
    expect(getExtensionLibraryEntries(catalog).map(entry => entry.id)).toEqual(['EXT.INSTALLED', 'ext.fresh'])
    expect(getExtensionLibraryEntries(catalog)).toHaveLength(2)
    expect(getExtensionLibraryEntries(null)).toEqual([])
  })

  it('列表关键词最多展示 3 个，并提供展示文案', () => {
    expect(getVisibleExtensionKeywords(['a', 'b', 'c', 'd'])).toEqual(['a', 'b', 'c'])
    expect(getVisibleExtensionKeywords(['a', 'b'], 1)).toEqual(['a'])
    expect(getVisibleExtensionKeywords(null)).toEqual([])
    expect(getExtensionKeywordsLabel(['a', 'b', 'c', 'd'])).toBe('a / b / c')
    expect(getExtensionKeywordsLabel([])).toBe('')
  })
})
