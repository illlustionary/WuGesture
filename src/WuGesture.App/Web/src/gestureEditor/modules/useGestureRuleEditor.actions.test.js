import { describe, expect, it } from 'vitest'
import { useGestureRuleEditor } from './useGestureRuleEditor'
import { createHarness, rule } from './useGestureRuleEditor.testSupport'

describe('useGestureRuleEditor 删除规则后的动作清理', () => {
  const action = { id: 'action-1', name: '复制', actionType: 'hotkey', keysText: 'Control + C' }

  it('删除最后一条引用时提示清理动作库条目', () => {
    const { state, editor } = createHarness({
      rules: [rule({ id: 'first', actionId: 'action-1' }), rule({ id: 'second', patternText: 'Down' })],
      actions: [action],
      usageCount: 0
    })

    editor.removeRule('first')

    expect(state.rules).toHaveLength(1)
    expect(state.pendingActionRemoval).toEqual({ actionId: 'action-1', actionName: '复制' })
  })

  it('动作仍被其它位置引用时不提示', () => {
    const { state, editor } = createHarness({
      rules: [rule({ id: 'first', actionId: 'action-1' }), rule({ id: 'second', patternText: 'Down' })],
      actions: [action],
      usageCount: 1
    })

    editor.removeRule('first')

    expect(state.pendingActionRemoval).toBeNull()
  })

  it('规则没有引用动作时不提示', () => {
    const { state, editor } = createHarness({
      rules: [rule({ id: 'first' }), rule({ id: 'second', patternText: 'Down' })],
      actions: [action],
      usageCount: 0
    })

    editor.removeRule('first')

    expect(state.pendingActionRemoval).toBeNull()
  })
})

describe('useGestureRuleEditor 扩展动作字段', () => {
  it('保存规则时把扩展标识写入规则', () => {
    const { state, editor, createRule } = createHarness({
      draft: {
        actionType: 'extension',
        actionName: '隐藏任务栏',
        extensionId: ' wugesture.taskbar-control ',
        extensionActionId: ' hide '
      }
    })

    expect(editor.saveGestureEditor()).toBe(true)
    expect(createRule).toHaveBeenCalledWith(
      'global',
      '',
      expect.objectContaining({
        actionType: 'extension',
        actionName: '隐藏任务栏',
        extensionId: 'wugesture.taskbar-control',
        extensionActionId: 'hide'
      })
    )
    expect(state.rules[0]).toMatchObject({
      actionType: 'extension',
      extensionId: 'wugesture.taskbar-control',
      extensionActionId: 'hide'
    })
  })

  it('打开编辑时把规则的扩展标识写入草稿', () => {
    const { state, editor } = createHarness({
      rules: [
        rule({
          id: 'existing',
          actionType: 'extension',
          actionName: '隐藏任务栏',
          extensionId: 'ext',
          extensionActionId: 'hide'
        })
      ]
    })

    editor.openEditRule('existing')

    expect(state.gestureDraft).toMatchObject({
      actionType: 'extension',
      actionName: '隐藏任务栏',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })
  })
})
