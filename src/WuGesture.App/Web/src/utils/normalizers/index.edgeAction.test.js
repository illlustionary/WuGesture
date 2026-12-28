import { describe, expect, it } from 'vitest'
import { normalizeAppBehaviorSettings, normalizeEdgeAction, normalizeEdgeActions } from './index'

describe('边缘操作规范化', () => {
  it('滚轮操作保留方向并收敛步进值', () => {
    const action = normalizeEdgeAction({
      triggerType: 'wheel',
      location: 'left',
      wheelDirection: 'DOWN',
      action: { type: 'volume', operation: 'decrease', amount: 0 }
    })

    expect(action).toMatchObject({
      triggerType: 'wheel',
      location: 'left',
      wheelDirection: 'down',
      actionType: 'volume',
      volumeOperation: 'decrease',
      amount: 5
    })
  })

  it('所有边缘操作都保留程序动作，非法位置回退到首个默认位置', () => {
    const corner = normalizeEdgeAction({
      triggerType: 'corner',
      location: 'not-a-corner',
      action: { type: 'program', path: 'C:\\a.exe' }
    })
    const friction = normalizeEdgeAction({
      triggerType: 'friction',
      location: 'left',
      action: { type: 'program', path: 'C:\\b.exe' }
    })
    const wheel = normalizeEdgeAction({
      triggerType: 'wheel',
      location: 'right',
      wheelDirection: 'down',
      action: { type: 'program', path: 'C:\\c.exe' }
    })

    expect(corner).toMatchObject({
      actionType: 'program',
      location: 'top-left',
      programPath: 'C:\\a.exe'
    })
    expect(friction).toMatchObject({
      actionType: 'program',
      programPath: 'C:\\b.exe'
    })
    expect(wheel).toMatchObject({
      actionType: 'program',
      wheelDirection: 'down',
      programPath: 'C:\\c.exe'
    })
  })

  it('合并默认边缘操作并覆盖相同触发位置的配置', () => {
    const defaults = normalizeEdgeActions([])
    const merged = normalizeEdgeActions([
      { triggerType: 'corner', location: 'top-left', enabled: true, keysText: 'Alt + Tab' }
    ])

    expect(defaults).toHaveLength(28)
    expect(merged).toHaveLength(28)
    expect(merged.find(action => action.triggerType === 'corner' && action.location === 'top-left')?.keysText).toBe(
      'Alt + Tab'
    )
  })

  it('默认边缘动作只启用四角、右侧摩擦边与右侧/顶部边缘滚轮', () => {
    const defaults = normalizeEdgeActions([])
    const enabled = defaults
      .filter(action => action.enabled)
      .map(action => `${action.triggerType}:${action.location}:${action.wheelDirection}`)

    expect(enabled).toEqual([
      'corner:top-left:',
      'corner:top-right:',
      'corner:bottom-left:',
      'friction:right:',
      'wheel:right:up',
      'wheel:right:down',
      'wheel:top:up',
      'wheel:top:down'
    ])

    const find = (triggerType, location, wheelDirection = '') =>
      defaults.find(
        action =>
          action.triggerType === triggerType && action.location === location && action.wheelDirection === wheelDirection
      )

    expect(find('corner', 'top-left')).toMatchObject({ enabled: true, keysText: 'Win + Tab' })
    expect(find('corner', 'top-right')).toMatchObject({ enabled: true, keysText: 'Win + Tab' })
    expect(find('corner', 'bottom-left')).toMatchObject({ enabled: true, keysText: 'Win' })
    expect(find('corner', 'bottom-right')).toMatchObject({ enabled: false, keysText: 'Win + D' })
    expect(find('friction', 'left')).toMatchObject({ enabled: false, keysText: '', actionType: 'hotkey' })
    expect(find('friction', 'right')).toMatchObject({ enabled: true, keysText: 'Control + Shift + Escape' })
    expect(find('friction', 'top')).toMatchObject({ enabled: false, keysText: '', actionType: 'hotkey' })
    expect(find('friction', 'bottom')).toMatchObject({ enabled: false, keysText: '', actionType: 'hotkey' })

    for (const location of ['left', 'bottom']) {
      expect(find('wheel', location, 'up')).toMatchObject({ enabled: false, actionType: 'hotkey', keysText: '' })
      expect(find('wheel', location, 'down')).toMatchObject({ enabled: false, actionType: 'hotkey', keysText: '' })
    }

    expect(find('wheel', 'right', 'up')).toMatchObject({
      enabled: true,
      actionType: 'volume',
      volumeOperation: 'increase',
      amount: 2
    })
    expect(find('wheel', 'right', 'down')).toMatchObject({
      enabled: true,
      actionType: 'volume',
      volumeOperation: 'decrease',
      amount: 2
    })
    expect(find('wheel', 'top', 'up')).toMatchObject({
      enabled: true,
      actionType: 'brightness',
      brightnessOperation: 'increase',
      amount: 5
    })
    expect(find('wheel', 'top', 'down')).toMatchObject({
      enabled: true,
      actionType: 'brightness',
      brightnessOperation: 'decrease',
      amount: 5
    })

    for (const action of defaults.filter(item => item.triggerType === 'click')) {
      expect(action.enabled).toBe(false)
      expect(action.keysText).toBe('')
    }
  })

  it('边缘点击保留程序动作并区分左中右键', () => {
    const program = normalizeEdgeAction({
      triggerType: 'click',
      location: 'right',
      mouseButton: 'LEFT',
      actionName: ' 截图 ',
      action: { type: 'program', path: 'C:\\a.exe', arguments: ['--flag'] }
    })
    const middle = normalizeEdgeAction({ triggerType: 'click', location: 'right', mouseButton: 'middle' })

    expect(program).toMatchObject({
      triggerType: 'click',
      location: 'right',
      mouseButton: 'left',
      actionName: '截图',
      actionType: 'program',
      programPath: 'C:\\a.exe',
      programArguments: ['--flag']
    })
    expect(middle.mouseButton).toBe('middle')
  })

  it('边缘点击感应宽度收敛到 1–16', () => {
    expect(normalizeAppBehaviorSettings({ edgeClickThickness: 0 }).edgeClickThickness).toBe(1)
    expect(normalizeAppBehaviorSettings({ edgeClickThickness: 9 }).edgeClickThickness).toBe(9)
    expect(normalizeAppBehaviorSettings({ edgeClickThickness: 40 }).edgeClickThickness).toBe(16)
  })

  it('边缘点击提示支持跟随全局、始终显示和不显示三态', () => {
    expect(normalizeEdgeAction({ hintEnabled: null }).hintEnabled).toBeNull()
    expect(normalizeEdgeAction({ hintEnabled: true }).hintEnabled).toBe(true)
    expect(normalizeEdgeAction({ hintEnabled: false }).hintEnabled).toBe(false)
    expect(normalizeEdgeAction({}).hintEnabled).toBeNull()
  })

  it('边缘点击全局提示开关默认开启', () => {
    expect(normalizeAppBehaviorSettings({}).edgeClickHintEnabled).toBe(true)
    expect(normalizeAppBehaviorSettings({ edgeClickHintEnabled: false }).edgeClickHintEnabled).toBe(false)
  })

  it('边缘滚动全局提示开关默认开启', () => {
    expect(normalizeAppBehaviorSettings({}).edgeScrollHintEnabled).toBe(true)
    expect(normalizeAppBehaviorSettings({ edgeScrollHintEnabled: false }).edgeScrollHintEnabled).toBe(false)
  })
})
