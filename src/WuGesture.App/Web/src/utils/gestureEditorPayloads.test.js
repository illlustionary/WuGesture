import { describe, expect, it } from 'vitest'
import {
  buildConfigPayload,
  getWebDavSignature,
  toPayloadAction,
  toPayloadActionDefinition,
  toPayloadApplication,
  toPayloadEdgeAction,
  toPayloadRule,
  toPayloadUiSettings
} from './gestureEditorPayloads'

describe('toPayloadRule', () => {
  it('保留动作库引用', () => {
    const payload = toPayloadRule({
      scopeKind: 'global',
      patternText: 'Left',
      mouseButton: 'right',
      actionType: 'hotkey',
      keysText: 'Alt + Left',
      actionId: ' act_1 '
    })

    expect(payload.actionId).toBe('act_1')
    expect(payload.action).toEqual({ type: 'hotkey', keys: ['Alt', 'Left'] })
  })

  it('拼装 scope、鼠标键和手势方向', () => {
    const payload = toPayloadRule({
      scopeKind: 'category',
      scopeName: ' 工具 ',
      mouseButton: 'MIDDLE',
      modifierButtons: [' left ', 'right', 'left', 'middle'],
      patternText: 'Down, Right',
      keysText: 'Alt + Left',
      actionType: 'hotkey'
    })

    expect(payload).toMatchObject({
      scope: 'category:工具',
      mouseButton: 'middle',
      modifierButtons: ['left', 'right'],
      pattern: ['Down', 'Right'],
      action: { type: 'hotkey', keys: ['Alt', 'Left'] }
    })
  })

  it('动作名称为空时使用手势助记符', () => {
    expect(toPayloadRule({ patternText: 'Left', mouseButton: 'right', actionType: 'hotkey' }).actionName).toBe('◑←')
    expect(toPayloadRule({ patternText: '', mouseButton: 'right', actionType: 'hotkey' }).actionName).toBe('')
  })

  it('缺少修饰键时写入空集合，助记符包含修饰键', () => {
    expect(toPayloadRule({ patternText: 'Up', mouseButton: 'right', actionType: 'hotkey' })).toMatchObject({
      modifierButtons: []
    })
    expect(
      toPayloadRule({
        patternText: 'Up',
        mouseButton: 'right',
        modifierButtons: ['left'],
        actionType: 'hotkey'
      }).actionName
    ).toBe('◑+◐↑')
  })

  it('保留显式动作名称并去除空白', () => {
    expect(toPayloadRule({ actionName: ' 最大化 ', patternText: 'Up' }).actionName).toBe('最大化')
  })

  it('滚轮修饰与方向路径一起写入 payload', () => {
    const payload = toPayloadRule({
      wheelModifier: 'DOWN',
      patternText: 'Up, Right',
      executeOnWheel: true,
      mouseButton: 'middle',
      actionType: 'volume',
      volumeOperation: 'increase',
      amount: 5
    })

    expect(payload).toMatchObject({
      mouseButton: 'middle',
      pattern: ['Up', 'Right'],
      wheelModifier: 'down',
      executeOnWheel: true
    })
    expect(payload.actionName).toBe('●↑→滚轮↓')
    expect(
      toPayloadRule({ patternText: 'Left', wheelModifier: '', executeOnWheel: true, actionType: 'hotkey' })
        .executeOnWheel
    ).toBe(false)
  })

  it('写入归一化后的 trajectory，缺失时输出空数组', () => {
    const payload = toPayloadRule({
      patternText: 'Down, Right',
      actionType: 'hotkey',
      trajectory: [
        [0, 0],
        [2000, -5],
        [10.4, 20.6]
      ]
    })

    expect(payload.trajectory).toEqual([
      [0, 0],
      [1000, 0],
      [10, 21]
    ])
    expect(toPayloadRule({ patternText: 'Left', actionType: 'hotkey' }).trajectory).toEqual([])
  })

  it('空方向 + 滚轮修饰表示按住直接滚动', () => {
    const payload = toPayloadRule({
      patternText: '',
      wheelModifier: 'up',
      executeOnWheel: false,
      mouseButton: 'right',
      actionType: 'volume',
      volumeOperation: 'increase',
      amount: 5
    })

    expect(payload).toMatchObject({
      pattern: [],
      wheelModifier: 'up',
      executeOnWheel: false
    })
    expect(payload.actionName).toBe('◑滚轮↑')
  })
})

describe('toPayloadAction', () => {
  it('窗口操作回退到最大化/还原', () => {
    const action = toPayloadAction({ actionType: 'window', windowOperation: 'explode' })

    expect(action).toEqual({ type: 'window', operation: 'toggle-maximize' })
  })

  it('音量与亮度动作带上收敛后的步进值', () => {
    expect(toPayloadAction({ actionType: 'volume', volumeOperation: 'DECREASE', amount: 0 })).toEqual({
      type: 'volume',
      operation: 'decrease',
      amount: 5
    })
    expect(toPayloadAction({ actionType: 'brightness', brightnessOperation: 'decrease', amount: 250 })).toEqual({
      type: 'brightness',
      operation: 'decrease',
      amount: 100
    })
  })

  it('运行程序动作裁剪路径和参数', () => {
    expect(
      toPayloadAction({
        actionType: 'program',
        programPath: '  C:\\Tools\\a.exe ',
        programArguments: [' --flag ', '', '   ']
      })
    ).toEqual({ type: 'program', path: 'C:\\Tools\\a.exe', arguments: ['--flag'] })
  })

  it('快捷键动作拆分按键文本', () => {
    expect(toPayloadAction({ actionType: 'hotkey', keysText: 'Control + W' })).toEqual({
      type: 'hotkey',
      keys: ['Control', 'W']
    })
  })
})

describe('toPayloadApplication', () => {
  it('裁剪名称、路径和分类', () => {
    const payload = toPayloadApplication({
      name: ' code.exe ',
      displayName: ' ',
      path: ' C:\\Code\\Code.exe ',
      categories: [' 开发 ', '', '工具']
    })

    expect(payload).toEqual({
      name: 'code.exe',
      displayName: 'code.exe',
      path: 'C:\\Code\\Code.exe',
      categories: ['开发', '工具']
    })
  })
})

describe('toPayloadEdgeAction', () => {
  it('滚轮操作保留方向，所有边缘操作都保留程序动作', () => {
    const wheel = toPayloadEdgeAction({
      triggerType: 'wheel',
      location: 'left',
      wheelDirection: 'DOWN',
      amount: 0,
      action: { type: 'volume', operation: 'decrease', amount: 0 }
    })

    expect(wheel).toEqual({
      enabled: false,
      triggerType: 'wheel',
      location: 'left',
      wheelDirection: 'down',
      mouseButton: 'left',
      frictionCount: 4,
      actionId: '',
      actionName: '',
      hintEnabled: null,
      action: { type: 'volume', operation: 'decrease', amount: 5 }
    })

    const corner = toPayloadEdgeAction({
      triggerType: 'corner',
      location: 'top-left',
      wheelDirection: 'down',
      action: { type: 'program', path: 'C:\\a.exe' }
    })

    expect(corner.wheelDirection).toBe('')
    expect(corner.action).toEqual({ type: 'program', path: 'C:\\a.exe', arguments: [] })
  })

  it('边缘点击输出按键与程序动作', () => {
    const click = toPayloadEdgeAction({
      triggerType: 'click',
      location: 'right',
      mouseButton: 'middle',
      actionName: ' 截图 ',
      action: { type: 'program', path: ' C:\\a.exe ', arguments: [' --flag ', ''] }
    })

    expect(click).toEqual({
      enabled: false,
      triggerType: 'click',
      location: 'right',
      wheelDirection: '',
      mouseButton: 'middle',
      frictionCount: 4,
      actionId: '',
      actionName: '截图',
      hintEnabled: null,
      action: { type: 'program', path: 'C:\\a.exe', arguments: ['--flag'] }
    })
  })
})

describe('toPayloadUiSettings', () => {
  it('排除项只保留宿主需要的字段并完成归一化', () => {
    const payload = toPayloadUiSettings({
      appBehavior: {
        excludedApplications: [
          { name: 'notepad.exe', path: ' C:\\Windows\\notepad.exe ', displayName: ' ', icon: 'data:image/png' }
        ]
      }
    })

    expect(payload.appBehavior.excludedApplications).toEqual([
      {
        name: 'notepad',
        displayName: 'notepad',
        path: 'C:\\Windows\\notepad.exe',
        disableGestures: true,
        disableEdgeActions: false
      }
    ])
    expect(payload.appBehavior.excludedApplications[0]).not.toHaveProperty('icon')
  })

  it('排除项两个开关字段原样写回，关闭禁用手势时仍保留禁用边缘操作', () => {
    const payload = toPayloadUiSettings({
      appBehavior: {
        excludedApplications: [
          {
            name: 'code',
            displayName: 'Code',
            path: 'C:\\Tools\\code.exe',
            disableGestures: false,
            disableEdgeActions: true
          }
        ]
      }
    })

    expect(payload.appBehavior.excludedApplications).toEqual([
      {
        name: 'code',
        displayName: 'Code',
        path: 'C:\\Tools\\code.exe',
        disableGestures: false,
        disableEdgeActions: true
      }
    ])
  })

  it('保留引导完成标记，缺失时回退为 false', () => {
    expect(toPayloadUiSettings({}).onboarding).toEqual({ welcomeCompleted: false })
    expect(toPayloadUiSettings({ onboarding: { welcomeCompleted: true } }).onboarding).toEqual({
      welcomeCompleted: true
    })
  })

  it('扩展禁用列表缺失或非数组时回退空数组，并 trim、去空、忽略大小写去重', () => {
    expect(toPayloadUiSettings({}).extensions).toEqual({ disabled: [] })
    expect(toPayloadUiSettings({ extensions: { disabled: 'bad' } }).extensions).toEqual({ disabled: [] })
    expect(
      toPayloadUiSettings({
        extensions: { disabled: [' Test.Ext ', '', '   ', 'test.ext', 'other.ext', 'OTHER.EXT'] }
      }).extensions
    ).toEqual({ disabled: ['Test.Ext', 'other.ext'] })
  })

  it('边缘提示全局开关默认为开启并透传关闭状态', () => {
    expect(toPayloadUiSettings({}).appBehavior.edgeScrollHintEnabled).toBe(true)
    expect(
      toPayloadUiSettings({ appBehavior: { edgeScrollHintEnabled: false } }).appBehavior.edgeScrollHintEnabled
    ).toBe(false)
  })

  it('配色字段写回配置时保留并归一化', () => {
    const payload = toPayloadUiSettings({
      appearance: {
        theme: 'dark',
        colorSource: 'CUSTOM',
        seedColor: '009688',
        schemeVariant: 'vibrant',
        uiStyle: ' unknown-style ',
        iconVariant: ' FILLED '
      }
    })

    expect(payload.appearance).toMatchObject({
      colorSource: 'custom',
      seedColor: '#009688',
      schemeVariant: 'vibrant',
      uiStyle: 'default',
      iconVariant: 'filled'
    })
  })
})

describe('toPayloadEdgeAction', () => {
  it('保留边缘点击提示的三态值', () => {
    expect(toPayloadEdgeAction({ triggerType: 'click', location: 'left', hintEnabled: true }).hintEnabled).toBe(true)
    expect(toPayloadEdgeAction({ triggerType: 'click', location: 'left', hintEnabled: false }).hintEnabled).toBe(false)
    expect(toPayloadEdgeAction({ triggerType: 'click', location: 'left' }).hintEnabled).toBeNull()
  })

  it('保留动作库引用', () => {
    const payload = toPayloadEdgeAction({
      triggerType: 'corner',
      location: 'top-left',
      actionId: ' act_1 ',
      action: { type: 'hotkey', keys: ['Win'] }
    })

    expect(payload.actionId).toBe('act_1')
  })
})

describe('toPayloadActionDefinition', () => {
  it('输出动作库的 id、名称和命令字段', () => {
    expect(
      toPayloadActionDefinition({
        id: ' act_1 ',
        name: ' 任务视图 ',
        actionType: 'hotkey',
        keysText: 'Win + Tab'
      })
    ).toEqual({
      id: 'act_1',
      name: '任务视图',
      type: 'hotkey',
      keys: ['Win', 'Tab']
    })
  })
})

describe('buildConfigPayload', () => {
  it('组装完整配置并去重分类', () => {
    const payload = buildConfigPayload({
      rules: [{ patternText: 'Left', actionType: 'hotkey', keysText: 'Alt + Left', actionName: '返回' }],
      applications: [{ name: ' code ', displayName: '', path: '', categories: [] }],
      categories: [' 工具 ', '', '工具'],
      edgeActions: [{ triggerType: 'corner', location: 'top-left', action: { type: 'hotkey', keys: ['Win'] } }],
      actions: [{ id: 'act_1', name: '任务视图', actionType: 'hotkey', keysText: 'Win + Tab' }],
      uiSettings: {}
    })

    expect(payload.rules).toHaveLength(1)
    expect(payload.actions).toEqual([{ id: 'act_1', name: '任务视图', type: 'hotkey', keys: ['Win', 'Tab'] }])
    expect(payload.applications[0]).toMatchObject({ name: 'code', displayName: 'code' })
    expect(payload.categories).toEqual(['工具'])
    expect(payload.edgeActions[0]).toMatchObject({ triggerType: 'corner', location: 'top-left' })
    expect(payload.uiSettings.appBehavior).toBeDefined()
  })
})

describe('getWebDavSignature', () => {
  it('忽略空白差异但保留密码原样', () => {
    const first = getWebDavSignature({ address: ' https://dav.example.com ', password: ' secret ' })
    const second = getWebDavSignature({ address: 'https://dav.example.com', password: ' secret ' })

    expect(first).toBe(second)
    expect(first).not.toBe(getWebDavSignature({ address: 'https://dav.example.com', password: 'secret' }))
  })
})

describe('扩展动作负载', () => {
  it('toPayloadAction 只输出扩展类型与扩展/动作标识，不带普通动作字段', () => {
    expect(
      toPayloadAction({
        actionType: 'extension',
        extensionId: ' wugesture.taskbar-control ',
        extensionActionId: ' hide ',
        keysText: 'Alt + Left',
        programPath: 'C:\\a.exe'
      })
    ).toEqual({
      type: 'extension',
      extensionId: 'wugesture.taskbar-control',
      extensionActionId: 'hide'
    })
  })

  it('规则、动作库与边缘操作负载均保留扩展字段', () => {
    const rule = toPayloadRule({
      scopeKind: 'global',
      patternText: 'Left',
      mouseButton: 'right',
      actionType: 'extension',
      actionName: '隐藏任务栏',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })
    expect(rule.actionName).toBe('隐藏任务栏')
    expect(rule.action).toEqual({ type: 'extension', extensionId: 'ext', extensionActionId: 'hide' })

    expect(
      toPayloadActionDefinition({
        id: 'act_1',
        name: '隐藏任务栏',
        actionType: 'extension',
        extensionId: 'ext',
        extensionActionId: 'hide'
      })
    ).toEqual({
      id: 'act_1',
      name: '隐藏任务栏',
      type: 'extension',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })

    const edge = toPayloadEdgeAction({
      triggerType: 'corner',
      location: 'top-left',
      action: { type: 'extension', extensionId: 'ext', extensionActionId: 'hide' }
    })
    expect(edge.action).toEqual({ type: 'extension', extensionId: 'ext', extensionActionId: 'hide' })
  })
})
