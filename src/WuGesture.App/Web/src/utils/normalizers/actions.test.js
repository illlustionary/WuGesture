import { describe, expect, it } from 'vitest'
import { normalizeActionDefinition, normalizeActions } from './actions'
import { normalizeEdgeAction } from './edgeActions'

describe('扩展动作归一化', () => {
  it('动作库条目保留扁平与嵌套的 extensionId / extensionActionId', () => {
    expect(
      normalizeActionDefinition({
        id: 'act_ext',
        name: '隐藏任务栏',
        type: 'extension',
        extensionId: ' wugesture.taskbar-control ',
        extensionActionId: ' hide '
      })
    ).toMatchObject({
      id: 'act_ext',
      name: '隐藏任务栏',
      actionType: 'extension',
      extensionId: 'wugesture.taskbar-control',
      extensionActionId: 'hide'
    })

    expect(
      normalizeActionDefinition({
        id: 'act_nested',
        name: '显示任务栏',
        action: { type: 'extension', extensionId: 'ext', extensionActionId: 'show' }
      })
    ).toMatchObject({
      actionType: 'extension',
      extensionId: 'ext',
      extensionActionId: 'show'
    })
  })

  it('normalizeActions 往返保留扩展字段', () => {
    const actions = normalizeActions([
      {
        id: 'act_ext',
        name: '隐藏任务栏',
        type: 'extension',
        extensionId: 'ext',
        extensionActionId: 'hide'
      }
    ])

    expect(actions).toHaveLength(1)
    expect(actions[0]).toMatchObject({
      actionType: 'extension',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })
  })

  it('边缘操作从嵌套 action 或扁平字段保留扩展标识', () => {
    const nested = normalizeEdgeAction({
      triggerType: 'corner',
      location: 'top-left',
      actionName: '隐藏任务栏',
      action: { type: 'extension', extensionId: ' ext ', extensionActionId: ' hide ' }
    })

    expect(nested).toMatchObject({
      actionType: 'extension',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })

    const flat = normalizeEdgeAction({
      triggerType: 'click',
      location: 'right',
      mouseButton: 'middle',
      actionType: 'extension',
      extensionId: 'ext',
      extensionActionId: 'toggle'
    })

    expect(flat).toMatchObject({
      actionType: 'extension',
      extensionId: 'ext',
      extensionActionId: 'toggle'
    })
  })
})
