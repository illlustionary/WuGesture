import { describe, expect, it } from 'vitest'
import {
  buildActionKey,
  copyActionCommand,
  createActionDraft,
  createActionFromCommand,
  isActionCommandEmpty
} from './gestureActionLibrary'

describe('copyActionCommand', () => {
  it('在扁平模型之间复制命令字段', () => {
    const target = {}
    copyActionCommand(
      {
        actionType: 'hotkey',
        keysText: 'Alt + Left',
        amount: 0,
        programArguments: [' --flag ']
      },
      target
    )

    expect(target).toMatchObject({
      actionType: 'hotkey',
      keysText: 'Alt + Left',
      amount: 5,
      programArguments: ['--flag']
    })
  })

  it('接受宿主下发的嵌套 action 结构', () => {
    const target = {}
    copyActionCommand(
      {
        type: 'program',
        path: ' C:\\a.exe ',
        arguments: [' --flag ', '']
      },
      target
    )

    expect(target.actionType).toBe('program')
    expect(target.programPath).toBe('C:\\a.exe')
    expect(target.programArguments).toEqual(['--flag'])
  })
})

describe('isActionCommandEmpty', () => {
  it('空快捷键视为未配置', () => {
    expect(isActionCommandEmpty({ actionType: 'hotkey', keysText: '' })).toBe(true)
    expect(isActionCommandEmpty({ actionType: 'hotkey', keysText: 'Alt + Left' })).toBe(false)
  })

  it('未选择程序的 program 动作视为未配置', () => {
    expect(isActionCommandEmpty({ actionType: 'program', programPath: '' })).toBe(true)
    expect(isActionCommandEmpty({ actionType: 'program', programPath: 'C:\\a.exe' })).toBe(false)
  })

  it('窗口、音量和亮度动作总是已配置', () => {
    expect(isActionCommandEmpty({ actionType: 'window', windowOperation: 'close' })).toBe(false)
    expect(isActionCommandEmpty({ actionType: 'volume', volumeOperation: 'increase' })).toBe(false)
    expect(isActionCommandEmpty({ actionType: 'brightness', brightnessOperation: 'increase' })).toBe(false)
  })
})

describe('buildActionKey', () => {
  it('对扁平模型和嵌套 action 生成相同的键', () => {
    const flat = {
      actionType: 'program',
      programPath: 'C:\\a.exe',
      programArguments: ['--flag']
    }
    const host = {
      type: 'program',
      path: 'C:\\a.exe',
      arguments: ['--flag']
    }

    expect(buildActionKey(flat, '运行')).toBe(buildActionKey(host, '运行'))
  })

  it('名称不同视为不同动作', () => {
    const binding = { actionType: 'hotkey', keysText: 'Alt + Left' }

    expect(buildActionKey(binding, '返回')).not.toBe(buildActionKey(binding, '后退'))
  })
})

describe('createActionFromCommand', () => {
  it('创建带 id 和名称的动作库条目', () => {
    const action = createActionFromCommand({ actionType: 'hotkey', keysText: 'Alt + Left' }, '返回', 'act_custom')

    expect(action).toMatchObject({
      id: 'act_custom',
      name: '返回',
      actionType: 'hotkey',
      keysText: 'Alt + Left'
    })
  })
})

describe('createActionDraft', () => {
  it('返回可直接编辑的空白动作草稿', () => {
    const draft = createActionDraft()

    expect(draft).toMatchObject({
      id: '',
      name: '',
      actionType: 'hotkey',
      keysText: '',
      programArguments: [],
      extensionId: '',
      extensionActionId: ''
    })
    expect(isActionCommandEmpty(draft)).toBe(true)
  })
})

describe('扩展动作命令字段', () => {
  it('复制扩展动作时保留 extensionId 与 extensionActionId，非扩展类型清空这两个字段', () => {
    const target = {}
    copyActionCommand(
      {
        actionType: 'extension',
        extensionId: ' wugesture.taskbar-control ',
        extensionActionId: ' hide ',
        keysText: 'Alt + Left'
      },
      target
    )

    expect(target).toMatchObject({
      actionType: 'extension',
      extensionId: 'wugesture.taskbar-control',
      extensionActionId: 'hide'
    })

    const plain = {}
    copyActionCommand(
      { actionType: 'hotkey', keysText: 'Alt + Left', extensionId: 'ext', extensionActionId: 'act' },
      plain
    )
    expect(plain.extensionId).toBe('')
    expect(plain.extensionActionId).toBe('')
  })

  it('扩展动作以 extensionId 判断是否已配置', () => {
    expect(isActionCommandEmpty({ actionType: 'extension', extensionId: '' })).toBe(true)
    expect(isActionCommandEmpty({ actionType: 'extension', extensionId: 'ext.id' })).toBe(false)
  })

  it('buildActionKey 区分不同扩展动作，且不依赖普通动作字段', () => {
    const first = { actionType: 'extension', extensionId: 'ext', extensionActionId: 'hide' }
    const second = { actionType: 'extension', extensionId: 'ext', extensionActionId: 'show' }

    expect(buildActionKey(first, '扩展动作')).not.toBe(buildActionKey(second, '扩展动作'))
    expect(buildActionKey(first, '扩展动作')).toBe(
      buildActionKey({ type: 'extension', extensionId: ' ext ', extensionActionId: ' hide ' }, '扩展动作')
    )
  })

  it('创建动作库条目时保留扩展字段', () => {
    const action = createActionFromCommand(
      { actionType: 'extension', extensionId: 'ext', extensionActionId: 'hide' },
      '隐藏任务栏',
      'act_ext'
    )

    expect(action).toMatchObject({
      id: 'act_ext',
      name: '隐藏任务栏',
      actionType: 'extension',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })
  })
})
