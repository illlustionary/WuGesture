import { describe, expect, it } from 'vitest'
import {
  buildExtensionActionGroups,
  findExtension,
  formatExtensionActionLabel,
  formatExtensionActionResultMessage,
  getExtensionDisplayName,
  getExtensionStatusLabel,
  getExtensionStatusTone,
  getExtensionUnavailableReason,
  isExtensionActionAvailable,
  normalizeExtensionsPayload,
  normalizeExtensionSnapshot,
  normalizeExtensionStatus,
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
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    actions: [
      { id: 'hide', displayName: '隐藏任务栏', description: '完全隐藏任务栏' },
      { id: 'show', displayName: '显示任务栏', description: null }
    ],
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
      error: null
    })
    expect(payload.extensions[0].actions).toEqual([{ id: 'hide', displayName: '隐藏', description: 'desc' }])
    expect(payload.extensions[1]).toMatchObject({
      id: 'ext.failed',
      name: 'ext.failed',
      status: 'loadFailed',
      enabled: false,
      actions: []
    })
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
    expect(getExtensionStatusLabel('loaded')).toBe('已加载')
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
