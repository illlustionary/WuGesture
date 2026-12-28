import { describe, expect, it } from 'vitest'
import { useGestureRuleEditor } from './useGestureRuleEditor'
import { createHarness, rule } from './useGestureRuleEditor.testSupport'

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
