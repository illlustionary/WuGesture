import { describe, expect, it } from 'vitest'
import {
  getExtensionDisplayName,
  getExtensionStatusLabel,
  getExtensionStatusTone,
  isExtensionUpdateAvailable,
  isExtensionVersionNewer,
  normalizeExtensionKeywords,
  normalizeExtensionsPayload,
  normalizeExtensionSnapshot,
  normalizeExtensionStatus,
  parseExtensionVersion
} from './extensions'
import { createCatalogEntry, createExtension } from './extensions/testFixtures'

describe('extensions normalization', () => {
  it('归一化扩展列表负载，补齐默认值并丢弃空 id 与重复项', () => {
    const payload = normalizeExtensionsPayload({
      extensions: [
        {
          id: ' ext.one ',
          name: ' 扩展一 ',
          version: ' 1.2.3 ',
          author: ' author ',
          description: '  ',
          license: 'MIT',
          status: 'LOADED',
          enabled: true,
          apiVersion: '2',
          minHostVersion: ' 1.18.0 ',
          error: ' ',
          directory: ' C:/Users/demo/WuGesture/extensions/ext.one ',
          actions: [
            { id: ' hide ', displayName: ' 隐藏 ', description: ' desc ' },
            { id: 'hide', displayName: '重复' },
            { id: '' }
          ]
        },
        { id: 'ext.one', name: '重复扩展' },
        { id: '' },
        { id: 'ext.failed', status: 'exploded', enabled: false }
      ],
      extensionsDirectory: ' C:/Users/demo/WuGesture/extensions '
    })

    expect(payload.extensionsDirectory).toBe('C:/Users/demo/WuGesture/extensions')
    expect(payload.extensions).toHaveLength(2)
    expect(payload.extensions[0]).toMatchObject({
      id: 'ext.one',
      name: '扩展一',
      version: '1.2.3',
      author: 'author',
      description: null,
      license: 'MIT',
      status: 'loaded',
      enabled: true,
      apiVersion: 2,
      minHostVersion: '1.18.0',
      error: null,
      directory: 'C:/Users/demo/WuGesture/extensions/ext.one'
    })
    expect(payload.extensions[0].actions).toEqual([{ id: 'hide', displayName: '隐藏', description: 'desc' }])

    const withoutDisplayName = normalizeExtensionSnapshot({
      id: 'ext.nameless',
      actions: [{ id: 'run' }]
    })
    expect(withoutDisplayName?.actions).toEqual([{ id: 'run', displayName: '', description: null }])
    expect(payload.extensions[1]).toMatchObject({
      id: 'ext.failed',
      name: 'ext.failed',
      status: 'loadFailed',
      enabled: false,
      directory: '',
      actions: [],
      keywords: []
    })
  })

  it('keywords 数组 trim、去空、忽略大小写去重并最多保留 8 个，缺失时为 []', () => {
    expect(normalizeExtensionKeywords(['  任务栏 ', 'TASKBAR', '', '   ', 'taskbar', 'Windows', 3])).toEqual([
      '任务栏',
      'TASKBAR',
      'Windows',
      '3'
    ])
    expect(normalizeExtensionKeywords(['a', 'A', 'b', 'B', 'c', 'd', 'e', 'f', 'g', 'h', 'i'])).toEqual([
      'a',
      'b',
      'c',
      'd',
      'e',
      'f',
      'g',
      'h'
    ])
    expect(normalizeExtensionKeywords(' solo ')).toEqual(['solo'])
    expect(normalizeExtensionKeywords(null)).toEqual([])
    expect(normalizeExtensionKeywords('not-used', 0)).toEqual([])

    const payload = normalizeExtensionsPayload({
      extensions: [{ id: 'ext.keywords', keywords: [' Alpha ', 'alpha', '', 'Beta'] }, { id: 'ext.none' }]
    })
    expect(payload.extensions[0].keywords).toEqual(['Alpha', 'Beta'])
    expect(payload.extensions[1].keywords).toEqual([])
    expect(normalizeExtensionSnapshot({ id: 'legacy' })?.keywords).toEqual([])
  })

  it('非对象负载回退为空扩展列表与空目录', () => {
    expect(normalizeExtensionsPayload(null)).toEqual({ extensions: [], extensionsDirectory: '' })
    expect(normalizeExtensionsPayload({ extensions: 'bad', extensionsDirectory: 15 })).toEqual({
      extensions: [],
      extensionsDirectory: '15'
    })
  })

  it('状态未知值按加载失败处理，并给出中文标签与色调', () => {
    expect(normalizeExtensionStatus('BOGUS')).toBe('loadFailed')
    expect(normalizeExtensionStatus('apiUnsupported')).toBe('apiUnsupported')
    expect(getExtensionStatusLabel('loaded')).toBe('已安装')
    expect(getExtensionStatusLabel('hostTooOld')).toBe('宿主版本过低')
    expect(getExtensionStatusLabel('unknown')).toBe('未知状态')
    expect(getExtensionStatusTone('loaded')).toBe('success')
    expect(getExtensionStatusTone('disabled')).toBe('neutral')
    expect(getExtensionStatusTone('manifestInvalid')).toBe('error')
  })

  it('按扩展展示名回退到 id', () => {
    expect(getExtensionDisplayName(createExtension())).toBe('任务栏控制')
    expect(getExtensionDisplayName(createExtension({ name: '' }))).toBe('wugesture.taskbar-control')
    expect(getExtensionDisplayName(null)).toBe('')
  })
})

describe('extension version helpers', () => {
  it('parseExtensionVersion 支持 2–4 段数字、v 前缀与 + 构建元数据', () => {
    expect(parseExtensionVersion('1.0')).toEqual([1, 0])
    expect(parseExtensionVersion('1.2.3')).toEqual([1, 2, 3])
    expect(parseExtensionVersion(' 1.2.3.4 ')).toEqual([1, 2, 3, 4])
    expect(parseExtensionVersion('v1.2.3')).toEqual([1, 2, 3])
    expect(parseExtensionVersion('V2.0')).toEqual([2, 0])
    expect(parseExtensionVersion('1.2.3+build.5')).toEqual([1, 2, 3])
    expect(parseExtensionVersion(' v1.2+build ')).toEqual([1, 2])
  })

  it('parseExtensionVersion 拒绝非法、段数不符与预发布版本', () => {
    expect(parseExtensionVersion('')).toBeNull()
    expect(parseExtensionVersion(null)).toBeNull()
    expect(parseExtensionVersion('v')).toBeNull()
    expect(parseExtensionVersion('1')).toBeNull()
    expect(parseExtensionVersion('1.2.3.4.5')).toBeNull()
    expect(parseExtensionVersion('1.2.x')).toBeNull()
    expect(parseExtensionVersion('1..2')).toBeNull()
    expect(parseExtensionVersion('1.2.3-beta.1')).toBeNull()
    expect(parseExtensionVersion('1.2.3-beta.1+build')).toBeNull()
    expect(parseExtensionVersion('1.2.3-')).toBeNull()
    expect(parseExtensionVersion('1.2.3+')).toEqual([1, 2, 3])
  })

  it('isExtensionVersionNewer 逐段数值比较，缺失段按 0 处理，仅严格更大为 true', () => {
    expect(isExtensionVersionNewer('1.1.0', '1.0.9')).toBe(true)
    expect(isExtensionVersionNewer('1.1.10', '1.1.2')).toBe(true)
    expect(isExtensionVersionNewer('1.10.0', '1.9.9')).toBe(true)
    expect(isExtensionVersionNewer('2.0', '1.9.9')).toBe(true)
    expect(isExtensionVersionNewer('1.2.0.1', '1.2')).toBe(true)
    expect(isExtensionVersionNewer('v1.2.3', '1.2.2')).toBe(true)
    expect(isExtensionVersionNewer('1.2.3+meta', '1.2.3')).toBe(false)

    expect(isExtensionVersionNewer('1.2.0', '1.2')).toBe(false)
    expect(isExtensionVersionNewer('1.2', '1.2.0')).toBe(false)
    expect(isExtensionVersionNewer('1.0.0', '1.0.0')).toBe(false)
    expect(isExtensionVersionNewer('1.0.9', '1.1.0')).toBe(false)
    expect(isExtensionVersionNewer('1.1.2', '1.1.10')).toBe(false)
  })

  it('isExtensionVersionNewer 任意一侧非法或为预发布时返回 false', () => {
    expect(isExtensionVersionNewer('', '1.0.0')).toBe(false)
    expect(isExtensionVersionNewer('1.0.0', '')).toBe(false)
    expect(isExtensionVersionNewer('1.2.3-beta.1', '1.2.2')).toBe(false)
    expect(isExtensionVersionNewer('1.2.3', '1.2.2-beta.1')).toBe(false)
    expect(isExtensionVersionNewer('1.2.x', '1.0.0')).toBe(false)
    expect(isExtensionVersionNewer(null, '1.0.0')).toBe(false)
  })

  it('isExtensionUpdateAvailable 仅当索引版本严格大于已安装版本时为 true', () => {
    const extension = createExtension({ version: '1.0.0' })

    expect(isExtensionUpdateAvailable(extension, createCatalogEntry({ version: '1.1.0' }))).toBe(true)
    expect(isExtensionUpdateAvailable(extension, createCatalogEntry({ version: '2.0.0+build' }))).toBe(true)
    expect(isExtensionUpdateAvailable(extension, createCatalogEntry({ version: '1.0.0' }))).toBe(false)
    expect(isExtensionUpdateAvailable(extension, createCatalogEntry({ version: '0.9.9' }))).toBe(false)
    expect(isExtensionUpdateAvailable(extension, createCatalogEntry({ version: '1.1.0-beta.1' }))).toBe(false)
    expect(isExtensionUpdateAvailable(extension, null)).toBe(false)
    expect(isExtensionUpdateAvailable(null, createCatalogEntry({ version: '2.0.0' }))).toBe(false)
  })
})
