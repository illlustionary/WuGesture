import { describe, expect, it } from 'vitest'
import {
  buildScope,
  clampFloat,
  clampInteger,
  normalizeActionType,
  normalizeActions,
  normalizeAmount,
  normalizeBrightnessOperation,
  normalizeEdgeAction,
  normalizeFrictionCount,
  normalizeModifierButtons,
  normalizeWheelModifier,
  normalizeWheelTrigger,
  normalizeMouseButton,
  normalizeObjectKeys,
  normalizeSidebarSettings,
  normalizeVolumeOperation,
  normalizeWheelDirection,
  normalizeWindowOperation,
  parseKeys,
  parsePattern,
  parseScope
} from './index'

describe('normalizeObjectKeys', () => {
  it('把首字母大写的键转换为驼峰命名', () => {
    expect(normalizeObjectKeys({ CloseButtonBehavior: 'exit' })).toEqual({ closeButtonBehavior: 'exit' })
  })

  it('对非对象输入返回空对象', () => {
    expect(normalizeObjectKeys(null)).toEqual({})
    expect(normalizeObjectKeys('text')).toEqual({})
  })
})

describe('clampInteger / clampFloat', () => {
  it('把越界数值收敛到范围内', () => {
    expect(clampInteger(5, 10, 90, 10)).toBe(10)
    expect(clampInteger(120, 10, 90, 10)).toBe(90)
    expect(clampFloat(0.5, 1, 20, 3)).toBe(1)
    expect(clampFloat(25, 1, 20, 3)).toBe(20)
  })

  it('无法解析时使用回退值', () => {
    expect(clampInteger('abc', 0, 100, 7)).toBe(7)
    expect(clampFloat(undefined, 0, 1, 0.5)).toBe(0.5)
  })
})

describe('枚举与数值规范化', () => {
  it('鼠标按键只接受 middle，其余回退到 right', () => {
    expect(normalizeMouseButton('MIDDLE')).toBe('middle')
    expect(normalizeMouseButton('left')).toBe('right')
  })

  it('修饰键按集合归一化，去掉触发键、重复和非法值', () => {
    expect(normalizeModifierButtons(['MIDDLE', 'left', 'right', 'left', ' unknown '], 'middle')).toEqual([
      'left',
      'right'
    ])
    expect(normalizeModifierButtons(['right', 'middle', 'left'], 'right')).toEqual(['left', 'middle'])
  })

  it('修饰键缺省或非法输入返回空集合', () => {
    expect(normalizeModifierButtons(undefined, 'right')).toEqual([])
    expect(normalizeModifierButtons('left', 'right')).toEqual([])
  })

  it('动作类型大小写不敏感，未知值回退到 hotkey', () => {
    expect(normalizeActionType('VOLUME')).toBe('volume')
    expect(normalizeActionType('EXTENSION')).toBe('extension')
    expect(normalizeActionType(undefined)).toBe('hotkey')
  })

  it('滚轮方向只接受 down，其余回退到 up', () => {
    expect(normalizeWheelDirection('DOWN')).toBe('down')
    expect(normalizeWheelDirection('sideways')).toBe('up')
  })

  it('步进值收敛到 1-100，非正数视为未设置', () => {
    expect(normalizeAmount(0)).toBe(5)
    expect(normalizeAmount(-3)).toBe(5)
    expect(normalizeAmount(1)).toBe(1)
    expect(normalizeAmount(200)).toBe(100)
    expect(normalizeAmount('x')).toBe(5)
  })

  it('摩擦次数收敛到 1-20', () => {
    expect(normalizeFrictionCount(0)).toBe(1)
    expect(normalizeFrictionCount(100)).toBe(20)
    expect(normalizeFrictionCount(null)).toBe(4)
  })

  it('动作操作大小写不敏感，未知值回退到默认操作', () => {
    expect(normalizeVolumeOperation(' DECREASE ')).toBe('decrease')
    expect(normalizeBrightnessOperation('Decrease')).toBe('decrease')
    expect(normalizeWindowOperation('CLOSE')).toBe('close')
    expect(normalizeWindowOperation('explode')).toBe('toggle-maximize')
  })
})

describe('作用域与手势文本', () => {
  it('解析全局、分类和程序作用域', () => {
    expect(parseScope('')).toEqual({ kind: 'global', name: '' })
    expect(parseScope('global')).toEqual({ kind: 'global', name: '' })
    expect(parseScope('Category:工具')).toEqual({ kind: 'category', name: '工具' })
    expect(parseScope('app:Code.exe')).toEqual({ kind: 'app', name: 'Code.exe' })
  })

  it('缺少名称或未知类型时回退到全局', () => {
    expect(parseScope('category:')).toEqual({ kind: 'global', name: '' })
    expect(parseScope('other:x')).toEqual({ kind: 'global', name: '' })
  })

  it('拼装作用域字符串', () => {
    expect(buildScope('category', ' 工具 ')).toBe('category:工具')
    expect(buildScope('app', '')).toBe('')
    expect(buildScope('global', 'ignored')).toBe('global')
  })

  it('按空白、逗号和中文逗号拆分手势方向', () => {
    expect(parsePattern('Down, Right 左，Up')).toEqual(['Down', 'Right', '左', 'Up'])
    expect(parsePattern('')).toEqual([])
  })

  it('按加号拆分快捷键', () => {
    expect(parseKeys('Control + W')).toEqual(['Control', 'W'])
    expect(parseKeys('')).toEqual([])
  })
})

describe('wheel modifier normalizers', () => {
  it('滚轮修饰只接受 up/down，空值表示仅方向手势', () => {
    expect(normalizeWheelModifier(' DOWN ')).toBe('down')
    expect(normalizeWheelModifier('up')).toBe('up')
    expect(normalizeWheelModifier('sideways')).toBe('')
    expect(normalizeWheelModifier(undefined)).toBe('')
  })

  it('触发方式未知时回退为连续执行', () => {
    expect(normalizeWheelTrigger('ONCE')).toBe('once')
    expect(normalizeWheelTrigger('repeat')).toBe('repeat')
    expect(normalizeWheelTrigger(undefined)).toBe('repeat')
  })
})

describe('normalizeSidebarSettings', () => {
  it('把侧栏唤醒距离收敛到 4-80 像素，缺失时使用默认值', () => {
    expect(normalizeSidebarSettings({ revealDistance: 1 }).revealDistance).toBe(4)
    expect(normalizeSidebarSettings({ revealDistance: 999 }).revealDistance).toBe(80)
    expect(normalizeSidebarSettings({}).revealDistance).toBe(24)
    expect(normalizeSidebarSettings({ collapsed: true }).collapsed).toBe(true)
  })

  it('把侧栏宽度收敛到 200-420 像素，缺失时使用默认值 256', () => {
    expect(normalizeSidebarSettings({ width: 1 }).width).toBe(200)
    expect(normalizeSidebarSettings({ width: 999 }).width).toBe(420)
    expect(normalizeSidebarSettings({ width: '300' }).width).toBe(300)
    expect(normalizeSidebarSettings({}).width).toBe(256)
  })

  it('仅图标模式默认关闭并兼容 PascalCase 原始字段', () => {
    expect(normalizeSidebarSettings({}).iconOnly).toBe(false)
    expect(normalizeSidebarSettings({ iconOnly: true }).iconOnly).toBe(true)
    expect(normalizeSidebarSettings({ IconOnly: true }).iconOnly).toBe(true)
    expect(normalizeSidebarSettings({ iconOnly: 0 }).iconOnly).toBe(false)
  })

  it('把侧栏悬浮弹出延迟收敛到 0-3000 毫秒，缺失时使用默认值 500', () => {
    expect(normalizeSidebarSettings({ railHoverDelay: -1 }).railHoverDelay).toBe(0)
    expect(normalizeSidebarSettings({ railHoverDelay: 0 }).railHoverDelay).toBe(0)
    expect(normalizeSidebarSettings({ railHoverDelay: 1200 }).railHoverDelay).toBe(1200)
    expect(normalizeSidebarSettings({ railHoverDelay: 9999 }).railHoverDelay).toBe(3000)
    expect(normalizeSidebarSettings({}).railHoverDelay).toBe(500)
    expect(normalizeSidebarSettings({ RailHoverDelay: 750 }).railHoverDelay).toBe(750)
  })
})

describe('normalizeActions', () => {
  it('解析宿主下发的动作库并保留 id 和名称', () => {
    const actions = normalizeActions([
      {
        id: ' act_1 ',
        name: ' 任务视图 ',
        type: 'hotkey',
        keys: ['Win', 'Tab'],
        operation: '',
        amount: 5,
        path: '',
        arguments: []
      }
    ])

    expect(actions).toEqual([
      {
        id: 'act_1',
        name: '任务视图',
        actionType: 'hotkey',
        keysText: 'Win + Tab',
        windowOperation: 'toggle-maximize',
        volumeOperation: 'increase',
        brightnessOperation: 'increase',
        amount: 5,
        programPath: '',
        programName: '',
        programIcon: '',
        programMissing: false,
        programArguments: [],
        extensionId: '',
        extensionActionId: ''
      }
    ])
  })

  it('丢弃缺少 id 的条目和重复 id', () => {
    const actions = normalizeActions([
      { id: '', name: '无 id' },
      { id: 'act_1', name: '第一个' },
      { id: 'act_1', name: '重复' }
    ])

    expect(actions).toHaveLength(1)
    expect(actions[0].name).toBe('第一个')
  })
})

describe('normalizeEdgeAction actionId', () => {
  it('保留边缘操作对动作库的引用', () => {
    const normalized = normalizeEdgeAction({
      triggerType: 'corner',
      location: 'top-left',
      actionId: ' act_1 ',
      action: { type: 'hotkey', keys: ['Win'] }
    })

    expect(normalized.actionId).toBe('act_1')
  })
})
