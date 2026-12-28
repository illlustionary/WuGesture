import { describe, expect, it } from 'vitest'
import { createEmptyGestureDraft, createRuleModel } from './gestureEditorViewModels'

describe('createRuleModel', () => {
  it('默认使用 Left 手势和对应助记符', () => {
    const model = createRuleModel('global', '', {}, 3)

    expect(model).toMatchObject({
      id: 3,
      scopeKind: 'global',
      patternText: 'Left',
      wheelModifier: '',
      executeOnWheel: false,
      mouseButton: 'right',
      actionName: '◑←',
      actionType: 'hotkey',
      amount: 5
    })
  })

  it('保留传入的动作名称并归一化其余字段', () => {
    const model = createRuleModel(
      'category',
      '工具',
      {
        patternText: ' Up ',
        mouseButton: 'MIDDLE',
        actionName: '最大化',
        actionType: 'window',
        windowOperation: ' MINIMIZE ',
        amount: 0,
        programPath: ' C:\\a.exe '
      },
      4
    )

    expect(model).toMatchObject({
      scopeKind: 'category',
      scopeName: '工具',
      patternText: ' Up ',
      wheelModifier: '',
      executeOnWheel: false,
      actionName: '最大化',
      actionType: 'window',
      windowOperation: 'minimize',
      amount: 5,
      programPath: 'C:\\a.exe'
    })
  })

  it('方向 + 滚轮修饰保留方向文本并使用组合助记符', () => {
    const model = createRuleModel('global', '', { patternText: 'Up', wheelModifier: 'down', executeOnWheel: false }, 6)

    expect(model).toMatchObject({
      patternText: 'Up',
      wheelModifier: 'down',
      executeOnWheel: false,
      actionName: '◑↑滚轮↓'
    })
  })

  it('空方向 + 滚轮修饰表示按住直接滚动，默认连续执行', () => {
    const model = createRuleModel('global', '', { wheelModifier: 'up' }, 7)

    expect(model).toMatchObject({
      patternText: '',
      wheelModifier: 'up',
      executeOnWheel: true,
      actionName: '◑滚轮↑'
    })
  })

  it('修饰键写入模型并进入助记符', () => {
    const model = createRuleModel(
      'global',
      '',
      { patternText: 'Up', mouseButton: 'right', modifierButtons: ['left'] },
      8
    )

    expect(model).toMatchObject({
      mouseButton: 'right',
      modifierButtons: ['left'],
      actionName: '◑+◐↑'
    })
  })

  it('归一化写入 trajectory，缺失时为空数组', () => {
    const model = createRuleModel(
      'global',
      '',
      {
        patternText: 'Right',
        trajectory: [
          [0, 0],
          [1500, 200.6]
        ]
      },
      9
    )

    expect(model.trajectory).toEqual([
      [0, 0],
      [1000, 201]
    ])
    expect(createRuleModel('global', '', { patternText: 'Right' }, 10).trajectory).toEqual([])
  })

  it('保留扩展动作字段', () => {
    const model = createRuleModel(
      'global',
      '',
      {
        actionType: 'extension',
        actionName: '隐藏任务栏',
        extensionId: ' ext ',
        extensionActionId: ' hide ',
        patternText: 'Up'
      },
      11
    )

    expect(model).toMatchObject({
      actionType: 'extension',
      actionName: '隐藏任务栏',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })
  })
})

describe('createEmptyGestureDraft', () => {
  it('返回可直接编辑的默认草稿', () => {
    expect(createEmptyGestureDraft()).toEqual({
      actionId: '',
      actionName: '',
      patternText: '',
      trajectory: [],
      wheelModifier: '',
      executeOnWheel: true,
      mouseButton: 'right',
      modifierButtons: [],
      keysText: '',
      actionType: 'hotkey',
      windowOperation: 'toggle-maximize',
      volumeOperation: 'increase',
      brightnessOperation: 'increase',
      amount: 5,
      programPath: '',
      programArguments: [],
      programName: '',
      programIcon: '',
      programMissing: false,
      extensionId: '',
      extensionActionId: ''
    })
  })
})
