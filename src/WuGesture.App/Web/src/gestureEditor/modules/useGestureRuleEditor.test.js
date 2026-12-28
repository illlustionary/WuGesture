import { describe, expect, it } from 'vitest'
import { useGestureRuleEditor } from './useGestureRuleEditor'
import { createHarness, rule } from './useGestureRuleEditor.testSupport'

describe('useGestureRuleEditor 重复手势判断', () => {
  it('修饰键集合不同时允许保存', () => {
    const { state, editor, createRule } = createHarness({
      rules: [rule()],
      draft: { modifierButtons: ['left'] }
    })

    expect(editor.saveGestureEditor()).toBe(true)
    expect(state.rules).toHaveLength(2)
    expect(createRule).toHaveBeenCalledWith(
      'global',
      '',
      expect.objectContaining({ mouseButton: 'right', modifierButtons: ['left'] })
    )
  })

  it('触发键和修饰键集合都相同时判为重复', () => {
    const { state, editor, createRule } = createHarness({
      rules: [rule({ modifierButtons: ['left'] })],
      draft: { modifierButtons: ['left'] }
    })

    expect(editor.saveGestureEditor()).toBe(false)
    expect(state.rules).toHaveLength(1)
    expect(createRule).not.toHaveBeenCalled()
    expect(state.gestureRecognitionMessage).toContain('相同手势')
  })

  it('触发键顺序不同视为不同手势', () => {
    const { state, editor } = createHarness({
      rules: [rule({ mouseButton: 'middle', modifierButtons: ['right'] })],
      draft: { mouseButton: 'right', modifierButtons: ['middle'] }
    })

    expect(editor.saveGestureEditor()).toBe(true)
    expect(state.rules).toHaveLength(2)
  })

  it('修饰键集合按顺序无关的方式比较', () => {
    const { editor } = createHarness({
      rules: [rule({ modifierButtons: ['middle', 'left'] })],
      draft: { modifierButtons: ['left', 'middle'] }
    })

    expect(editor.saveGestureEditor()).toBe(false)
  })
})

describe('useGestureRuleEditor 动作必填校验', () => {
  it('没有选择或新建动作时拒绝保存并提示', () => {
    const { state, editor, createRule } = createHarness({
      draft: { actionType: 'hotkey', keysText: '' }
    })

    expect(editor.saveGestureEditor()).toBe(false)
    expect(createRule).not.toHaveBeenCalled()
    expect(state.gestureRecognitionMessage).toContain('请先选择或新建执行动作')
  })
})
