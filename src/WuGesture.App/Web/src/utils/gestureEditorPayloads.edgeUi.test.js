import { describe, expect, it } from 'vitest'
import { toPayloadApplication, toPayloadEdgeAction, toPayloadUiSettings } from './gestureEditorPayloads'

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

  it('扩展禁用列表缺失或非数组时回退空数组，并 trim、去空、忽略大小写去重；保留任务栏状态且忽略已移除的启动隐藏开关字段', () => {
    expect(toPayloadUiSettings({}).extensions).toEqual({ disabled: [], taskbarHidden: false })
    expect(toPayloadUiSettings({ extensions: { disabled: 'bad' } }).extensions).toEqual({
      disabled: [],
      taskbarHidden: false
    })
    expect(
      toPayloadUiSettings({
        extensions: {
          disabled: [' Test.Ext ', '', '   ', 'test.ext', 'other.ext', 'OTHER.EXT'],
          taskbarHidden: true,
          hideTaskbarOnLaunch: true
        }
      }).extensions
    ).toEqual({ disabled: ['Test.Ext', 'other.ext'], taskbarHidden: true })
    expect(toPayloadUiSettings({ extensions: { hideTaskbarOnLaunch: 'yes' } }).extensions).toEqual({
      disabled: [],
      taskbarHidden: false
    })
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
