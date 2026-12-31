import { describe, expect, it, vi } from 'vitest'
import { useGestureActionLibrary } from './useGestureActionLibrary'

function createHarness() {
  const state = {
    actions: [],
    rules: [],
    edgeActions: [],
    extensions: [
      {
        id: 'ext',
        actions: [{ id: 'hide', displayName: '隐藏任务栏', description: null }]
      }
    ],
    keyDisplayNames: {}
  }
  const scheduleSaveRules = vi.fn()
  const saveRules = vi.fn()
  return {
    state,
    scheduleSaveRules,
    saveRules,
    library: useGestureActionLibrary({ state, scheduleSaveRules, saveRules })
  }
}

function hotkeyBinding(overrides = {}) {
  return {
    actionId: '',
    actionName: '返回',
    actionType: 'hotkey',
    keysText: 'Alt + Left',
    ...overrides
  }
}

describe('useGestureActionLibrary', () => {
  it('保存新规则时创建动作库条目并回填引用', () => {
    const { state, library } = createHarness()
    const binding = hotkeyBinding()

    const actionId = library.resolveActionForBinding(binding, '返回')

    expect(actionId).toBeTruthy()
    expect(binding.actionId).toBe(actionId)
    expect(state.actions).toHaveLength(1)
    expect(state.actions[0]).toMatchObject({
      id: actionId,
      name: '返回',
      actionType: 'hotkey',
      keysText: 'Alt + Left'
    })
  })

  it('命令和名称都相同时复用同一个动作库条目', () => {
    const { state, library } = createHarness()
    const first = hotkeyBinding()
    const second = hotkeyBinding()

    const firstId = library.resolveActionForBinding(first, '返回')
    const secondId = library.resolveActionForBinding(second, '返回')

    expect(firstId).toBe(secondId)
    expect(state.actions).toHaveLength(1)
  })

  it('修改被引用的动作时同步所有绑定', () => {
    const { state, library } = createHarness()
    const first = hotkeyBinding()
    const actionId = library.resolveActionForBinding(first, '返回')
    state.rules.push(first)
    const second = hotkeyBinding({ actionId })
    state.rules.push(second)

    first.keysText = 'Ctrl + X'
    library.resolveActionForBinding(first, '返回')

    expect(state.actions[0].keysText).toBe('Ctrl + X')
    expect(second.keysText).toBe('Ctrl + X')
  })

  it('新建动作与已有动作的名称和命令都相同时直接复用', () => {
    const { state, library } = createHarness()
    const binding = hotkeyBinding()
    const actionId = library.resolveActionForBinding(binding, '返回')

    const detached = hotkeyBinding({ actionId, actionDetached: true })
    const detachedId = library.resolveActionForBinding(detached, '返回')

    expect(detachedId).toBe(actionId)
    expect(state.actions).toHaveLength(1)
    expect(detached.actionDetached).toBe(false)
    expect(detached.actionId).toBe(actionId)
  })

  it('新建动作在名称或命令不同时才创建独立条目', () => {
    const { state, library } = createHarness()
    const first = hotkeyBinding()
    const actionId = library.resolveActionForBinding(first, '返回')

    const renamed = hotkeyBinding({ actionId, actionDetached: true })
    const renamedId = library.resolveActionForBinding(renamed, '后退')
    expect(renamedId).not.toBe(actionId)

    const changedCommand = hotkeyBinding({ actionId, actionDetached: true, keysText: 'Ctrl + X' })
    const changedId = library.resolveActionForBinding(changedCommand, '返回')
    expect(changedId).not.toBe(actionId)
    expect(state.actions).toHaveLength(3)
  })

  it('两个名称都为空时按命令判断是否相同，并自动生成默认名称', () => {
    const { state, library } = createHarness()
    const first = hotkeyBinding({ actionName: '' })
    const second = hotkeyBinding({ actionName: '' })

    const firstId = library.resolveActionForBinding(first, '')
    const secondId = library.resolveActionForBinding(second, '')

    expect(firstId).toBe(secondId)
    expect(state.actions).toHaveLength(1)
    expect(state.actions[0].name).toBe('快捷键：Alt + Left')
  })

  it('空快捷键不会创建动作库条目', () => {
    const { state, library } = createHarness()
    const binding = hotkeyBinding({ keysText: '' })

    expect(library.resolveActionForBinding(binding, '未设置')).toBe('')
    expect(binding.actionId).toBe('')
    expect(state.actions).toHaveLength(0)
  })

  it('清空被引用动作的命令时只解除引用，不清空共用条目', () => {
    const { state, library } = createHarness()
    const first = hotkeyBinding()
    const actionId = library.resolveActionForBinding(first, '返回')
    state.rules.push(first)
    const second = hotkeyBinding({ actionId })
    state.rules.push(second)

    const cleared = hotkeyBinding({ actionId, keysText: '' })
    expect(library.resolveActionForBinding(cleared, '返回')).toBe('')
    expect(cleared.actionId).toBe('')
    expect(state.actions).toHaveLength(1)
    expect(state.actions[0].keysText).toBe('Alt + Left')
    expect(second.keysText).toBe('Alt + Left')
  })

  it('保存动作库条目会同步引用并改名', () => {
    const { state, scheduleSaveRules, library } = createHarness()
    const rule = hotkeyBinding()
    const actionId = library.resolveActionForBinding(rule, '返回')
    state.rules.push(rule)

    library.saveAction({
      ...state.actions[0],
      name: '后退',
      keysText: 'Alt + Right'
    })

    expect(state.actions).toHaveLength(1)
    expect(state.actions[0]).toMatchObject({ name: '后退', keysText: 'Alt + Right' })
    expect(rule.keysText).toBe('Alt + Right')
    expect(rule.actionName).toBe('返回')
    expect(scheduleSaveRules).toHaveBeenCalled()
  })

  it('动作库名称为空时来自扩展 displayName 的默认名，立即保存时直接写盘', () => {
    const { state, scheduleSaveRules, saveRules, library } = createHarness()

    const action = library.saveAction(
      {
        id: '',
        name: '  ',
        actionType: 'extension',
        extensionId: 'ext',
        extensionActionId: 'hide'
      },
      { immediate: true }
    )

    expect(action).toMatchObject({ name: '隐藏任务栏', actionType: 'extension' })
    expect(state.actions).toHaveLength(1)
    expect(saveRules).toHaveBeenCalledWith({ notifyPreview: false })
    expect(scheduleSaveRules).not.toHaveBeenCalled()
  })

  it('保存空名称的手势动作时补全中文默认名', () => {
    const { library } = createHarness()

    const action = library.saveAction({
      id: '',
      name: '',
      actionType: 'window',
      windowOperation: 'toggle-maximize'
    })

    expect(action.name).toBe('窗口：最大化/还原')
  })

  it('新建绑定时不把默认名称写回绑定的 actionName', () => {
    const { state, library } = createHarness()
    const binding = hotkeyBinding({ actionName: '', keysText: 'Alt + Up' })

    library.resolveActionForBinding(binding, binding.actionName)

    expect(state.actions[0].name).toBe('快捷键：Alt + Up')
    expect(binding.actionName).toBe('')
  })

  it('仍被引用的动作不能删除，解除引用后可以删除', () => {
    const { state, library } = createHarness()
    const binding = hotkeyBinding()
    const actionId = library.resolveActionForBinding(binding, '返回')
    state.rules.push(binding)

    expect(library.getUsageCount(actionId)).toBe(1)
    expect(library.removeAction(actionId)).toBe(false)
    expect(state.actions).toHaveLength(1)

    binding.actionId = ''
    expect(library.removeAction(actionId)).toBe(true)
    expect(state.actions).toHaveLength(0)
  })
})
