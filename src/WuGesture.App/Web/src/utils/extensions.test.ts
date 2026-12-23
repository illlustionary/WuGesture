import { describe, expect, it } from 'vitest'
import {
  buildExtensionActionGroups,
  findCatalogEntry,
  findExtension,
  formatExtensionActionLabel,
  formatExtensionActionResultMessage,
  formatExtensionOperationResultMessage,
  getExtensionDirectory,
  getExtensionInstalledBadge,
  getExtensionLibraryBadge,
  getExtensionLibraryEntries,
  getExtensionLibraryListBadge,
  getExtensionLibraryListVersionLabel,
  getExtensionDisplayName,
  getExtensionKeywordsLabel,
  getExtensionStatusBadge,
  getExtensionStatusLabel,
  getExtensionStatusTone,
  getExtensionUnavailableReason,
  getVisibleExtensionKeywords,
  isExtensionActionAvailable,
  isExtensionInstalled,
  isExtensionUpdateAvailable,
  isExtensionVersionNewer,
  normalizeExtensionCatalogEntry,
  normalizeExtensionCatalogPayload,
  normalizeExtensionKeywords,
  normalizeExtensionsPayload,
  normalizeExtensionSnapshot,
  normalizeExtensionStatus,
  parseExtensionVersion,
  type ExtensionCatalogEntry,
  type ExtensionSnapshot
} from './extensions'

function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: '隐藏或显示任务栏',
    license: 'MIT',
    keywords: ['taskbar', 'windows'],
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    directory: '',
    actions: [
      { id: 'hide', displayName: '隐藏任务栏', description: '完全隐藏任务栏' },
      { id: 'show', displayName: '显示任务栏', description: null }
    ],
    ...overrides
  }
}

function createCatalogEntry(overrides: Partial<ExtensionCatalogEntry> = {}): ExtensionCatalogEntry {
  return {
    id: 'wugesture.volume-wheel',
    name: '滚轮音量',
    version: '2.1.0',
    author: 'catalog-author',
    description: '通过滚轮调节系统音量',
    license: 'Apache-2.0',
    homepage: 'https://example.com/volume-wheel',
    keywords: ['volume', 'wheel'],
    minHostVersion: '1.18.0',
    apiVersion: 1,
    size: 20480,
    ...overrides
  }
}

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

describe('extension operation result messages', () => {
  const installed = [createExtension()]
  const catalog = [createCatalogEntry()]

  it('安装成功优先使用扩展名称，其次索引名称，最后回退 extensionId', () => {
    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.taskbar-control', operation: 'install', success: true, error: null },
        installed,
        catalog
      )
    ).toBe('已安装扩展「任务栏控制」。')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.volume-wheel', operation: 'install', success: true, error: null },
        installed,
        catalog
      )
    ).toBe('已安装扩展「滚轮音量」。')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'missing.ext', operation: 'install', success: true, error: null },
        installed,
        catalog
      )
    ).toBe('已安装扩展「missing.ext」。')
  })

  it('卸载成功使用已安装扩展名称，并在找不到时回退 extensionId', () => {
    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.taskbar-control', operation: 'uninstall', success: true, error: null },
        installed
      )
    ).toBe('已卸载扩展「任务栏控制」。')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'missing.ext', operation: 'uninstall', success: true, error: null },
        installed
      )
    ).toBe('已卸载扩展「missing.ext」。')
  })

  it('更新成功使用已安装扩展名称（其次索引名称），失败拼接原因', () => {
    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.taskbar-control', operation: 'update', success: true, error: null },
        installed,
        catalog
      )
    ).toBe('已更新扩展「任务栏控制」。')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.volume-wheel', operation: 'update', success: true, error: null },
        installed,
        catalog
      )
    ).toBe('已更新扩展「滚轮音量」。')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'missing.ext', operation: 'update', success: true, error: null },
        installed,
        catalog
      )
    ).toBe('已更新扩展「missing.ext」。')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.taskbar-control', operation: 'update', success: false, error: '下载失败' },
        installed,
        catalog
      )
    ).toBe('更新扩展失败：下载失败')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.taskbar-control', operation: 'update', success: false, error: '' },
        installed,
        catalog
      )
    ).toBe('更新扩展失败：未知错误')

    expect(
      formatExtensionOperationResultMessage(
        {
          extensionId: 'wugesture.taskbar-control',
          operation: 'update',
          success: false,
          error: '未收到宿主响应。',
          timedOut: true
        },
        installed,
        catalog
      )
    ).toBe('更新扩展失败：未收到宿主响应。')
  })

  it('重载结果按 changed 给出成功/无变化/失败提示，不查扩展名', () => {
    expect(
      formatExtensionOperationResultMessage({
        extensionId: '',
        operation: 'reload',
        success: true,
        error: null,
        changed: true
      })
    ).toBe('扩展已重载。')
    expect(
      formatExtensionOperationResultMessage({ extensionId: '', operation: 'reload', success: true, error: null })
    ).toBe('扩展已重载。')
    expect(
      formatExtensionOperationResultMessage({
        extensionId: '',
        operation: 'reload',
        success: true,
        error: null,
        changed: false
      })
    ).toBe('扩展没有变化。')
    expect(
      formatExtensionOperationResultMessage({
        extensionId: '',
        operation: 'reload',
        success: false,
        error: '扩展目录不可读'
      })
    ).toBe('扩展目录不可读')
    expect(
      formatExtensionOperationResultMessage({ extensionId: '', operation: 'reload', success: false, error: '' })
    ).toBe('重载扩展失败。')
  })

  it('失败与超时结果拼接中文失败原因，空错误回退未知错误', () => {
    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.volume-wheel', operation: 'install', success: false, error: '下载失败' },
        installed,
        catalog
      )
    ).toBe('安装扩展失败：下载失败')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'wugesture.taskbar-control', operation: 'uninstall', success: false, error: '目录被占用' },
        installed
      )
    ).toBe('卸载扩展失败：目录被占用')

    expect(
      formatExtensionOperationResultMessage(
        { extensionId: 'x', operation: 'install', success: false, error: '' },
        installed,
        catalog
      )
    ).toBe('安装扩展失败：未知错误')

    expect(
      formatExtensionOperationResultMessage(
        {
          extensionId: 'wugesture.volume-wheel',
          operation: 'install',
          success: false,
          error: '未收到宿主响应。',
          timedOut: true
        },
        installed,
        catalog
      )
    ).toBe('安装扩展失败：未收到宿主响应。')
  })
})

describe('buildExtensionActionGroups', () => {
  it('按扩展分组展示动作，跳过没有动作的扩展', () => {
    const groups = buildExtensionActionGroups([
      createExtension(),
      createExtension({ id: 'empty.ext', name: '空扩展', actions: [] })
    ])

    expect(groups).toHaveLength(1)
    expect(groups[0]).toMatchObject({ extensionId: 'wugesture.taskbar-control', extensionName: '任务栏控制' })
    expect(groups[0].name).toBe('扩展动作 · 任务栏控制')
    expect(groups[0].items.map(item => item.displayName)).toEqual(['隐藏任务栏', '显示任务栏'])
    expect(groups[0].items[0]).toMatchObject({
      actionId: 'hide',
      description: '完全隐藏任务栏',
      selectable: true,
      reason: ''
    })
    expect(groups[0].items[0].key).toBe('extension:wugesture.taskbar-control:hide')
  })

  it('禁用或加载失败的扩展动作不可选并附带原因', () => {
    const groups = buildExtensionActionGroups([
      createExtension({ enabled: false, status: 'disabled' }),
      createExtension({ id: 'broken.ext', name: '坏扩展', status: 'manifestInvalid' })
    ])

    expect(groups[0].items.every(item => !item.selectable)).toBe(true)
    expect(groups[0].items[0].reason).toBe('扩展已禁用。')
    expect(groups[1].items[0].selectable).toBe(false)
    expect(groups[1].items[0].reason).toContain('清单无效')
  })

  it('支持按扩展名、动作名与描述搜索', () => {
    const extension = createExtension()

    expect(buildExtensionActionGroups([extension], '任务栏控制')[0].items).toHaveLength(2)
    expect(buildExtensionActionGroups([extension], '隐藏')[0].items.map(item => item.actionId)).toEqual(['hide'])
    expect(buildExtensionActionGroups([extension], '完全隐藏')[0].items.map(item => item.actionId)).toEqual(['hide'])
    expect(buildExtensionActionGroups([extension], '不存在')).toEqual([])
    expect(buildExtensionActionGroups([], '')).toEqual([])
  })
})
