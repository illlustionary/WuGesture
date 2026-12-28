import { describe, expect, it } from 'vitest'
import { toViewApplication, toViewRule } from './gestureEditorViewModels'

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
