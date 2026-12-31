import { describe, expect, it } from 'vitest'
import { toPayloadAction, toPayloadRule } from './gestureEditorPayloads'

describe('toPayloadRule', () => {
  it('保留动作库引用', () => {
    const payload = toPayloadRule({
      scopeKind: 'global',
      patternText: 'Left',
      mouseButton: 'right',
      actionType: 'hotkey',
      keysText: 'Alt + Left',
      actionId: ' act_1 '
    })

    expect(payload.actionId).toBe('act_1')
    expect(payload.action).toEqual({ type: 'hotkey', keys: ['Alt', 'Left'] })
  })

  it('拼装 scope、鼠标键和手势方向', () => {
    const payload = toPayloadRule({
      scopeKind: 'category',
      scopeName: ' 工具 ',
      mouseButton: 'MIDDLE',
      modifierButtons: [' left ', 'right', 'left', 'middle'],
      patternText: 'Down, Right',
      keysText: 'Alt + Left',
      actionType: 'hotkey'
    })

    expect(payload).toMatchObject({
      scope: 'category:工具',
      mouseButton: 'middle',
      modifierButtons: ['left', 'right'],
      pattern: ['Down', 'Right'],
      action: { type: 'hotkey', keys: ['Alt', 'Left'] }
    })
  })

  it('动作名称为空时保持空字符串，不写入手势助记符', () => {
    expect(toPayloadRule({ patternText: 'Left', mouseButton: 'right', actionType: 'hotkey' }).actionName).toBe('')
    expect(toPayloadRule({ patternText: '', mouseButton: 'right', actionType: 'hotkey' }).actionName).toBe('')
  })

  it('缺少修饰键时写入空集合', () => {
    expect(toPayloadRule({ patternText: 'Up', mouseButton: 'right', actionType: 'hotkey' })).toMatchObject({
      modifierButtons: [],
      actionName: ''
    })
    expect(
      toPayloadRule({
        patternText: 'Up',
        mouseButton: 'right',
        modifierButtons: ['left'],
        actionType: 'hotkey'
      })
    ).toMatchObject({
      modifierButtons: ['left'],
      actionName: ''
    })
  })

  it('保留显式动作名称并去除空白', () => {
    expect(toPayloadRule({ actionName: ' 最大化 ', patternText: 'Up' }).actionName).toBe('最大化')
  })

  it('滚轮修饰与方向路径一起写入 payload', () => {
    const payload = toPayloadRule({
      wheelModifier: 'DOWN',
      patternText: 'Up, Right',
      executeOnWheel: true,
      mouseButton: 'middle',
      actionType: 'volume',
      volumeOperation: 'increase',
      amount: 5
    })

    expect(payload).toMatchObject({
      mouseButton: 'middle',
      pattern: ['Up', 'Right'],
      wheelModifier: 'down',
      executeOnWheel: true
    })
    expect(payload.actionName).toBe('')
    expect(
      toPayloadRule({ patternText: 'Left', wheelModifier: '', executeOnWheel: true, actionType: 'hotkey' })
        .executeOnWheel
    ).toBe(false)
  })

  it('写入归一化后的 trajectory，缺失时输出空数组', () => {
    const payload = toPayloadRule({
      patternText: 'Down, Right',
      actionType: 'hotkey',
      trajectory: [
        [0, 0],
        [2000, -5],
        [10.4, 20.6]
      ]
    })

    expect(payload.trajectory).toEqual([
      [0, 0],
      [1000, 0],
      [10, 21]
    ])
    expect(toPayloadRule({ patternText: 'Left', actionType: 'hotkey' }).trajectory).toEqual([])
  })

  it('空方向 + 滚轮修饰表示按住直接滚动', () => {
    const payload = toPayloadRule({
      patternText: '',
      wheelModifier: 'up',
      executeOnWheel: false,
      mouseButton: 'right',
      actionType: 'volume',
      volumeOperation: 'increase',
      amount: 5
    })

    expect(payload).toMatchObject({
      pattern: [],
      wheelModifier: 'up',
      executeOnWheel: false,
      actionName: ''
    })
  })
})

describe('toPayloadAction', () => {
  it('窗口操作回退到最大化/还原', () => {
    const action = toPayloadAction({ actionType: 'window', windowOperation: 'explode' })

    expect(action).toEqual({ type: 'window', operation: 'toggle-maximize' })
  })

  it('音量与亮度动作带上收敛后的步进值', () => {
    expect(toPayloadAction({ actionType: 'volume', volumeOperation: 'DECREASE', amount: 0 })).toEqual({
      type: 'volume',
      operation: 'decrease',
      amount: 5
    })
    expect(toPayloadAction({ actionType: 'brightness', brightnessOperation: 'decrease', amount: 250 })).toEqual({
      type: 'brightness',
      operation: 'decrease',
      amount: 100
    })
  })

  it('运行程序动作裁剪路径和参数', () => {
    expect(
      toPayloadAction({
        actionType: 'program',
        programPath: '  C:\\Tools\\a.exe ',
        programArguments: [' --flag ', '', '   ']
      })
    ).toEqual({ type: 'program', path: 'C:\\Tools\\a.exe', arguments: ['--flag'] })
  })

  it('快捷键动作拆分按键文本', () => {
    expect(toPayloadAction({ actionType: 'hotkey', keysText: 'Control + W' })).toEqual({
      type: 'hotkey',
      keys: ['Control', 'W']
    })
  })
})
