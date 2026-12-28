import { describe, expect, it } from 'vitest'
import { buildExtensionActionGroups, formatExtensionOperationResultMessage } from './extensions'
import { createCatalogEntry, createExtension } from './extensions/testFixtures'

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
