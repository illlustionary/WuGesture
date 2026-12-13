import { describe, expect, it, vi } from 'vitest'
import { createEmptyGestureDraft } from '@/utils/gestureEditorViewModels'
import { useGestureRuleEditor } from './useGestureRuleEditor'

function createHarness({ rules = [], draft = {}, actions = [], usageCount = 0 } = {}) {
  const state = {
    rules,
    pendingActionRemoval: null,
    gestureEditorMode: 'add',
    gestureEditorRuleId: null,
    gestureEditorScopeKind: 'global',
    gestureEditorScopeName: '',
    gestureDraft: {
      ...createEmptyGestureDraft(),
      patternText: 'Up',
      mouseButton: 'right',
      keysText: 'Control + C',
      actionName: '复制',
      ...draft
    }
  }
  let nextId = 1
  const createRule = vi.fn((scopeKind, scopeName, values) => ({
    id: `rule-${nextId++}`,
    scopeKind,
    scopeName,
    ...values
  }))
  const setGesturePaused = vi.fn()

  const editor = useGestureRuleEditor({
    actionLibrary: {
      resolveActionForBinding: vi.fn(() => ''),
      getAction: vi.fn(actionId => actions.find(action => action.id === actionId) ?? null),
      getUsageCount: vi.fn(() => usageCount)
    },
    state,
    activeScope: { value: 'global' },
    createRequestId: () => 'request-1',
    createRule,
    ensureSelection: vi.fn(),
    getFirstScopeName: () => '',
    getSelectedName: () => '',
    scheduleSaveRules: vi.fn(),
    setGesturePaused,
    setMessage: vi.fn(),
    setSelectedName: vi.fn(),
    webView: { postSilent: vi.fn() }
  })

  return { state, editor, createRule, setGesturePaused }
}

function rule(overrides = {}) {
  return {
    id: 'existing',
    scopeKind: 'global',
    scopeName: '',
    mouseButton: 'right',
    modifierButtons: [],
    patternText: 'Up',
    wheelModifier: '',
    ...overrides
  }
}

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
