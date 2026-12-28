import { describe, expect, it } from 'vitest'
import { getActionLabel, getDefaultActionName } from './gestureEditorFormatters'

describe('getActionLabel 扩展动作', () => {
  it('优先显示动作名称', () => {
    expect(
      getActionLabel({
        actionType: 'extension',
        name: '隐藏任务栏',
        actionName: '自定义名称',
        extensionId: 'ext',
        extensionActionId: 'hide'
      })
    ).toBe('隐藏任务栏')
  })

  it('名称缺失时使用 actionName 或扩展动作标识回退', () => {
    expect(
      getActionLabel({
        actionType: 'extension',
        actionName: '规则名称',
        extensionId: 'ext',
        extensionActionId: 'hide'
      })
    ).toBe('规则名称')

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
    expect(getDefaultActionName({ actionType: 'brightness', brightnessOperation: 'increase', amount: 2 })).toBe(
      '亮度+2'
    )
    expect(getDefaultActionName({ actionType: 'brightness', brightnessOperation: 'decrease', amount: 2 })).toBe(
      '亮度-2'
    )
    expect(getDefaultActionName({ actionType: 'volume', volumeOperation: 'decrease', amount: 5 })).toBe('音量-5')
    expect(getDefaultActionName({ actionType: 'volume', volumeOperation: 'mute' })).toBe('静音')
    expect(getDefaultActionName({ actionType: 'window', windowOperation: 'minimize' })).toBe('窗口：最小化')
    expect(getDefaultActionName({ actionType: 'program', programName: 'Notepad' })).toBe('Notepad')
  })
})
