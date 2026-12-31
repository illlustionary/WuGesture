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

  it('保存空动作名称时保持为空，由显示名回退链解析', () => {
    const { state, editor, createRule } = createHarness({
      draft: {
        actionName: '  ',
        actionType: 'window',
        windowOperation: 'minimize'
      }
    })

    expect(editor.saveGestureEditor()).toBe(true)
    expect(createRule).toHaveBeenCalledWith(
      'global',
      '',
      expect.objectContaining({ actionName: '', actionType: 'window', windowOperation: 'minimize' })
    )
    expect(state.gestureDraft.actionName).toBe('')
  })

  it('录制快捷键不改写自定义动作名称', () => {
    const { state, editor } = createHarness({
      draft: { actionName: '', keysText: '' }
    })
    state.recordingHotkeyTarget = state.gestureDraft
    state.recordingHotkeyRequestId = 'request-1'

    editor.applyRecordedHotkey({ requestId: 'request-1', keys: ['Alt', 'Left'] })

    expect(state.gestureDraft.keysText).toBe('Alt + Left')
    expect(state.gestureDraft.actionName).toBe('')
  })

  it('列表改名保持空自定义名称跟随解析显示名，输入其他名称才写为自定义', () => {
    const { state, editor } = createHarness({
      draft: { actionName: '' },
      actions: [{ id: 'action-1', name: '最大化', actionType: 'window', windowOperation: 'toggle-maximize' }]
    })
    const target = rule({
      actionId: 'action-1',
      actionName: '',
      actionType: 'window',
      windowOperation: 'toggle-maximize'
    })
    state.rules = [target]

    editor.updateRuleActionName(target, '最大化')
    expect(target.actionName).toBe('')

    editor.updateRuleActionName(target, '放大窗口')
    expect(target.actionName).toBe('放大窗口')

    editor.updateRuleActionName(target, '')
    expect(target.actionName).toBe('')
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
