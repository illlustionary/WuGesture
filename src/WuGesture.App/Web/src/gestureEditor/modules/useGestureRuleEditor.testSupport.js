import { vi } from 'vitest'
import { createEmptyGestureDraft } from '@/utils/gestureEditorViewModels'
import { useGestureRuleEditor } from './useGestureRuleEditor'

export function createHarness({ rules = [], draft = {}, actions = [], usageCount = 0 } = {}) {
  const state = {
    rules,
    actions,
    pendingActionRemoval: null,
    gestureEditorMode: 'add',
    gestureEditorRuleId: null,
    gestureEditorScopeKind: 'global',
    gestureEditorScopeName: '',
    extensions: [],
    keyDisplayNames: {},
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

export function rule(overrides = {}) {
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
