import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import { ACTION_TYPES, EDGE_TRIGGER_TYPES, OPERATIONS } from '@/constants/gestureEditorOptions'
import EdgeActionSection from './EdgeActionSection.vue'

const EMPTY_DESCRIPTION =
  '该触发方式暂无动作。默认配置已内置各类边缘动作；如使用自定义配置，可在设置中恢复默认设置或导入包含边缘动作的配置。'

interface EdgeActionFixture {
  enabled: boolean
  triggerType: string
  location: string
  wheelDirection: string
  mouseButton: string
  frictionCount: number
  actionName: string
  actionId: string
  hintEnabled: boolean | null
  keysText: string
  actionType: string
  windowOperation: string
  volumeOperation: string
  brightnessOperation: string
  amount: number
  programPath: string
  programName: string
  programIcon: string
  programMissing: boolean
  programArguments: string[]
}

interface EdgeActionSectionProps {
  group: { type: string; title: string; description: string }
  title: string
  actions: EdgeActionFixture[]
  triggerLabels: Record<string, string>
  locationLabel: (action: EdgeActionFixture) => string
  detailLabel: (action: EdgeActionFixture) => string
  actionSummary: (action: EdgeActionFixture) => string
  displayName: (action: EdgeActionFixture) => string
}

const group = {
  type: EDGE_TRIGGER_TYPES.corner,
  title: '触发角',
  description: '鼠标移动到屏幕角落时执行的动作'
}

const triggerLabels = {
  [EDGE_TRIGGER_TYPES.corner]: '触发角',
  [EDGE_TRIGGER_TYPES.friction]: '摩擦边',
  [EDGE_TRIGGER_TYPES.wheel]: '边缘滚动',
  [EDGE_TRIGGER_TYPES.click]: '边缘点击'
}

const locationLabels: Record<string, string> = {
  'top-left': '左上角',
  'top-right': '右上角'
}

function createAction(overrides: Partial<EdgeActionFixture> = {}): EdgeActionFixture {
  return {
    enabled: true,
    triggerType: EDGE_TRIGGER_TYPES.corner,
    location: 'top-left',
    wheelDirection: '',
    mouseButton: 'left',
    frictionCount: 4,
    actionName: '',
    actionId: '',
    hintEnabled: null,
    keysText: '',
    actionType: ACTION_TYPES.hotkey,
    windowOperation: OPERATIONS.toggleMaximize,
    volumeOperation: OPERATIONS.increase,
    brightnessOperation: OPERATIONS.increase,
    amount: 5,
    programPath: '',
    programName: '',
    programIcon: '',
    programMissing: false,
    programArguments: [],
    ...overrides
  }
}

function locationLabel(action: EdgeActionFixture): string {
  return locationLabels[action.location] ?? action.location
}

function detailLabel(): string {
  return ''
}

function actionSummary(action: EdgeActionFixture): string {
  if (action.actionType === ACTION_TYPES.window) {
    return '最大化/还原'
  }

  return action.keysText || '未设置快捷键'
}

function displayName(action: EdgeActionFixture): string {
  return action.actionName || actionSummary(action)
}

function createSectionProps(actions: EdgeActionFixture[]): EdgeActionSectionProps {
  return {
    group,
    title: '动作列表',
    actions,
    triggerLabels,
    locationLabel,
    detailLabel,
    actionSummary,
    displayName
  }
}

function renderSection(actions: EdgeActionFixture[]): Promise<string> {
  const section = EdgeActionSection as unknown as Component
  return renderToString(createSSRApp({ render: () => h(section, createSectionProps(actions)) }))
}

describe('EdgeActionSection', () => {
  it('无动作时保留标题与 0 个计数，渲染空态说明且不渲染动作卡片', async () => {
    const html = await renderSection([])

    expect(html).toContain('动作列表')
    expect(html).toContain('0 个')
    expect(html).toContain(EMPTY_DESCRIPTION)
    expect(html).not.toMatch(/class="edge-card\b/)
  })

  it('有动作时渲染对应数量卡片，且不出现空态说明', async () => {
    const actions = [
      createAction({ actionName: '显示桌面', keysText: 'Win + D' }),
      createAction({
        location: 'top-right',
        actionType: ACTION_TYPES.window,
        windowOperation: OPERATIONS.toggleMaximize
      })
    ]

    const html = await renderSection(actions)

    expect(html).toContain('动作列表')
    expect(html).toContain('2 个')
    expect(html.match(/class="edge-card\b/g) ?? []).toHaveLength(2)
    expect(html).toContain('左上角')
    expect(html).toContain('触发角')
    expect(html).toContain('显示桌面')
    expect(html).toContain('Win + D')
    expect(html).toContain('右上角')
    expect(html).toContain('最大化/还原')
    expect(html).not.toContain(EMPTY_DESCRIPTION)
  })
})
