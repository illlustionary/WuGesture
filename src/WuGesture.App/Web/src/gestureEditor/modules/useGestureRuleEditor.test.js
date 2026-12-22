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

describe('useGestureRuleEditor 轨迹字段', () => {
  it('打开编辑时把规则的 trajectory 归一化写入草稿', () => {
    const { state, editor } = createHarness({
      rules: [
        rule({
          id: 'existing',
          trajectory: [
            [0, 0],
            [1500, 20.6]
          ]
        })
      ]
    })

    editor.openEditRule('existing')

    expect(state.gestureEditorOpen).toBe(true)
    expect(state.gestureDraft.trajectory).toEqual([
      [0, 0],
      [1000, 21]
    ])
  })

  it('规则缺少 trajectory 时草稿写入空数组', () => {
    const { state, editor } = createHarness({ rules: [rule({ id: 'existing' })] })

    editor.openEditRule('existing')

    expect(state.gestureDraft.trajectory).toEqual([])
  })

  it('保存时把草稿 trajectory 归一化写入新建规则', () => {
    const { state, editor, createRule } = createHarness({
      draft: {
        trajectory: [
          [0, 0],
          [2000, 500.6]
        ]
      }
    })

    expect(editor.saveGestureEditor()).toBe(true)
    expect(createRule).toHaveBeenCalledWith(
      'global',
      '',
      expect.objectContaining({
        trajectory: [
          [0, 0],
          [1000, 501]
        ]
      })
    )
    expect(state.rules[0].trajectory).toEqual([
      [0, 0],
      [1000, 501]
    ])
  })

  it('录制手势时把 message.trajectory 写入草稿并随保存落库', () => {
    const { state, editor, createRule } = createHarness({
      draft: {
        trajectory: [
          [10, 10],
          [20, 20]
        ]
      }
    })
    state.gestureRecordingActive = true
    state.gestureRecordingRequestId = 'request-1'

    editor.applyRecordedGesture({
      requestId: 'request-1',
      pattern: ['Down', 'Right'],
      button: 'right',
      modifiers: [],
      trajectory: [
        [0, 0],
        [300.4, 400.6],
        [1500, 800]
      ]
    })

    expect(state.gestureDraft.trajectory).toEqual([
      [0, 0],
      [300, 401],
      [1000, 800]
    ])
    expect(createRule).toHaveBeenCalledWith(
      'global',
      '',
      expect.objectContaining({
        patternText: 'Down, Right',
        trajectory: [
          [0, 0],
          [300, 401],
          [1000, 800]
        ]
      })
    )
  })

  it('重录缺少 trajectory 时用空数组覆盖旧轨迹', () => {
    const { state, editor, createRule } = createHarness({
      draft: {
        trajectory: [
          [10, 10],
          [20, 20]
        ]
      }
    })
    state.gestureRecordingActive = true
    state.gestureRecordingRequestId = 'request-1'

    editor.applyRecordedGesture({
      requestId: 'request-1',
      pattern: ['Up'],
      button: 'right',
      modifiers: []
    })

    expect(state.gestureDraft.trajectory).toEqual([])
    expect(createRule).toHaveBeenCalledWith('global', '', expect.objectContaining({ trajectory: [] }))
  })

  it('编辑已有规则时重录覆盖原轨迹且不新增规则', () => {
    const { state, editor } = createHarness({
      rules: [
        rule({
          id: 'existing',
          trajectory: [
            [0, 0],
            [10, 10]
          ]
        })
      ]
    })
    editor.openEditRule('existing')
    state.gestureRecordingActive = true
    state.gestureRecordingRequestId = 'request-1'

    editor.applyRecordedGesture({
      requestId: 'request-1',
      pattern: ['Left'],
      button: 'right',
      modifiers: [],
      trajectory: [
        [100, 200],
        [300, 400]
      ]
    })

    expect(state.rules).toHaveLength(1)
    expect(state.rules[0].trajectory).toEqual([
      [100, 200],
      [300, 400]
    ])
    expect(state.gestureDraft.trajectory).toEqual([
      [100, 200],
      [300, 400]
    ])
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
