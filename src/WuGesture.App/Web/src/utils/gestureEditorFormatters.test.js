import { describe, expect, it } from 'vitest'
import { getActionLabel } from './gestureEditorFormatters'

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

  it('名称缺失时使用 actionName 或扩展/动作标识回退', () => {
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
