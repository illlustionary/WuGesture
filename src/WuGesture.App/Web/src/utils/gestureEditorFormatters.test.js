import { describe, expect, it } from 'vitest'
import { getActionDisplayName, getActionLabel, getDefaultActionName } from './gestureEditorFormatters'

/** @type {any} */
const extensions = [
  {
    id: 'ext',
    name: '示例扩展',
    actions: [
      { id: 'hide', displayName: '隐藏任务栏', description: null },
      { id: 'nameless', displayName: '', description: null }
    ]
  }
]

describe('getActionLabel 扩展动作', () => {
  it('优先显示动作名称，不回读规则自定义名称', () => {
    expect(
      getActionLabel({
        actionType: 'extension',
        name: '隐藏任务栏',
        actionName: '自定义名称',
        extensionId: 'ext',
        extensionActionId: 'hide'
      })
    ).toBe('隐藏任务栏')

    expect(
      getActionLabel({
        actionType: 'extension',
        actionName: '规则名称',
        extensionId: 'ext',
        extensionActionId: 'hide'
      })
    ).toBe('扩展: ext/hide')
  })

  it('名称缺失时回退到扩展动作标识', () => {
    expect(
      getActionLabel({
        actionType: 'extension',
        extensionId: 'ext',
        extensionActionId: 'hide'
      })
    ).toBe('扩展: ext/hide')

    expect(getActionLabel({ actionType: 'extension' })).toBe('扩展动作')
  })
})

describe('getDefaultActionName', () => {
  it('根据命令类型生成默认名称', () => {
    expect(getDefaultActionName({ actionType: 'hotkey', keysText: 'Alt + Up' })).toBe('快捷键：Alt + Up')
    expect(getDefaultActionName({ actionType: 'hotkey', keysText: '' })).toBe('快捷键')
    expect(getDefaultActionName({ actionType: 'brightness', brightnessOperation: 'increase', amount: 2 })).toBe(
      '亮度+2'
    )
    expect(getDefaultActionName({ actionType: 'brightness', brightnessOperation: 'decrease', amount: 2 })).toBe(
      '亮度-2'
    )
    expect(getDefaultActionName({ actionType: 'volume', volumeOperation: 'decrease', amount: 5 })).toBe('音量-5')
    expect(getDefaultActionName({ actionType: 'volume', volumeOperation: 'mute' })).toBe('静音')
    expect(getDefaultActionName({ actionType: 'window', windowOperation: 'minimize' })).toBe('窗口：最小化')
    expect(getDefaultActionName({ actionType: 'window', windowOperation: 'toggle-maximize' })).toBe('窗口：最大化/还原')
    expect(getDefaultActionName({ actionType: 'window', windowOperation: 'unknown' })).toBe('窗口控制')
    expect(getDefaultActionName({ actionType: 'program', programName: 'Notepad' })).toBe('Notepad')
    expect(getDefaultActionName({ actionType: 'program', programPath: 'C:\\Tools\\code.exe' })).toBe('code')
    expect(getDefaultActionName({ actionType: 'program' })).toBe('打开文件或程序')
  })

  it('扩展动作默认名优先取扩展 displayName，其次回退扩展标识与扩展动作', () => {
    expect(
      getDefaultActionName({ actionType: 'extension', extensionId: 'ext', extensionActionId: 'hide' }, {}, extensions)
    ).toBe('隐藏任务栏')
    expect(
      getDefaultActionName(
        { actionType: 'extension', extensionId: 'ext', extensionActionId: 'nameless' },
        {},
        extensions
      )
    ).toBe('扩展: ext/nameless')
    expect(
      getDefaultActionName(
        { actionType: 'extension', extensionId: 'missing', extensionActionId: 'run' },
        {},
        extensions
      )
    ).toBe('扩展: missing/run')
    expect(getDefaultActionName({ actionType: 'extension' }, {}, extensions)).toBe('扩展动作')
  })
})

describe('getActionDisplayName 三级回退链', () => {
  const actions = [
    { id: 'act_1', name: '返回', actionType: 'hotkey', keysText: 'Alt + Left' },
    { id: 'act_ext', name: '', actionType: 'extension', extensionId: 'ext', extensionActionId: 'hide' }
  ]

  it('优先用户自定义名称，其次动作库条目名称，最后动作默认名', () => {
    expect(
      getActionDisplayName(
        { actionName: ' 自定义 ', actionId: 'act_1', actionType: 'hotkey', keysText: 'Alt + Left' },
        { actions, extensions }
      )
    ).toBe('自定义')

    expect(
      getActionDisplayName(
        { actionName: ' ', actionId: 'act_1', actionType: 'hotkey', keysText: 'Alt + Left' },
        { actions, extensions }
      )
    ).toBe('返回')

    expect(
      getActionDisplayName(
        { actionName: '', actionId: 'missing', actionType: 'hotkey', keysText: 'Alt + Left' },
        { actions, extensions }
      )
    ).toBe('快捷键：Alt + Left')
  })

  it('动作库条目名称为空时回退默认名，扩展动作使用 displayName', () => {
    expect(
      getActionDisplayName(
        { actionId: 'act_ext', actionType: 'extension', extensionId: 'ext', extensionActionId: 'hide' },
        { actions, extensions }
      )
    ).toBe('隐藏任务栏')
    expect(
      getActionDisplayName({ actionType: 'extension', extensionId: 'ext', extensionActionId: 'hide' }, { extensions })
    ).toBe('隐藏任务栏')
    expect(getActionDisplayName({ actionType: 'volume', volumeOperation: 'mute' })).toBe('静音')
  })
})
