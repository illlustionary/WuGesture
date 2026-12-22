import { describe, expect, it } from 'vitest'
import { createEmptyGestureDraft, createRuleModel, toViewApplication, toViewRule } from './gestureEditorViewModels'

describe('toViewRule', () => {
  it('把宿主规则转换成编辑器模型', () => {
    const rule = toViewRule(
      {
        scope: 'app:Code.exe',
        pattern: ['Down', 'Right'],
        mouseButton: 'MIDDLE',
        modifierButtons: ['left', 'left', 'middle'],
        actionName: '关闭窗口',
        keys: ['Alt', 'F4'],
        actionType: 'VOLUME',
        operation: 'decrease',
        amount: 30,
        path: ' C:\\Tools\\a.exe ',
        arguments: [' --flag ', '', '  '],
        programName: ' a.exe ',
        programMissing: 1,
        trajectory: [
          [10.4, 20.6],
          [2000, -5]
        ]
      },
      12
    )

    expect(rule).toMatchObject({
      id: 12,
      scopeKind: 'app',
      scopeName: 'Code.exe',
      patternText: 'Down, Right',
      trajectory: [
        [10, 21],
        [1000, 0]
      ],
      mouseButton: 'middle',
      modifierButtons: ['left'],
      actionName: '关闭窗口',
      keysText: 'Alt + F4',
      actionType: 'volume',
      volumeOperation: 'decrease',
      brightnessOperation: 'decrease',
      windowOperation: 'toggle-maximize',
      amount: 30,
      programPath: 'C:\\Tools\\a.exe',
      programArguments: ['--flag'],
      programName: 'a.exe',
      programMissing: true
    })
  })

  it('缺失字段使用默认值和空文本', () => {
    const rule = toViewRule({}, 1)

    expect(rule).toMatchObject({
      scopeKind: 'global',
      scopeName: '',
      patternText: '',
      trajectory: [],
      wheelModifier: '',
      executeOnWheel: false,
      modifierButtons: [],
      keysText: '',
      actionType: 'hotkey',
      amount: 5,
      programArguments: [],
      programMissing: false,
      extensionId: '',
      extensionActionId: ''
    })
  })

  it('扩展动作从顶层或嵌套 action 保留扩展标识', () => {
    expect(
      toViewRule(
        {
          actionType: 'extension',
          actionName: '隐藏任务栏',
          extensionId: ' ext ',
          extensionActionId: ' hide '
        },
        2
      )
    ).toMatchObject({
      actionType: 'extension',
      actionName: '隐藏任务栏',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })

    expect(
      toViewRule(
        {
          actionType: 'extension',
          action: { type: 'extension', extensionId: 'ext', extensionActionId: 'show' }
        },
        3
      )
    ).toMatchObject({
      actionType: 'extension',
      extensionId: 'ext',
      extensionActionId: 'show'
    })
  })

  it('把方向 + 滚轮修饰的宿主规则转换成轮修饰模型', () => {
    const rule = toViewRule(
      {
        scope: 'app:chrome',
        wheelModifier: 'DOWN',
        executeOnWheel: true,
        pattern: ['Up'],
        mouseButton: 'middle',
        actionType: 'volume',
        operation: 'increase',
        amount: 5
      },
      5
    )

    expect(rule).toMatchObject({
      wheelModifier: 'down',
      executeOnWheel: true,
      patternText: 'Up',
      mouseButton: 'middle'
    })
  })
})

describe('toViewApplication', () => {
  it('裁剪字段并去重分类', () => {
    const application = toViewApplication({
      name: ' code ',
      displayName: ' ',
      path: ' C:\\Code ',
      categories: [' 开发 ', '开发', '', null],
      icon: ' data:image/png;base64,aa '
    })

    expect(application).toEqual({
      name: 'code',
      displayName: 'code',
      path: 'C:\\Code',
      categories: ['开发'],
      icon: 'data:image/png;base64,aa'
    })
  })
})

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
