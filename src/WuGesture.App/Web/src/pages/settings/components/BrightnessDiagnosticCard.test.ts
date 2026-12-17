import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import BrightnessDiagnosticCard from './BrightnessDiagnosticCard.vue'

interface DiagnosticDisplayFixture {
  deviceName: string
  deviceId?: string
  modelId: string
  displayName: string
  isPrimary: boolean
  isWmiMatched: boolean
  wmiOutcome: string
  ddcOutcome: string
  channel: string
  currentBrightness: number | null
  supported: boolean
  reason: string
}

interface CardPropsFixture {
  diagnostics: { ok: boolean; error?: string; displays: DiagnosticDisplayFixture[] } | null
  diagnosing: boolean
}

function renderCard(props: CardPropsFixture): Promise<string> {
  const card = BrightnessDiagnosticCard as unknown as Component
  return renderToString(createSSRApp({ render: () => h(card, props) }))
}

const lenovoDisplay: DiagnosticDisplayFixture = {
  deviceName: '\\\\.\\DISPLAY1',
  deviceId: '\\\\?\\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{GUID}',
  modelId: 'LEN9053',
  displayName: 'Lenovo ThinkPad X1 Carbon',
  isPrimary: true,
  isWmiMatched: true,
  wmiOutcome: 'writable',
  ddcOutcome: 'unusable',
  channel: 'wmi',
  currentBrightness: 80,
  supported: true,
  reason: 'DDC/CI 不可用；WMI 实例匹配内置屏且读写自检通过，可调节亮度。'
}

const unsupportedDisplay: DiagnosticDisplayFixture = {
  deviceName: '\\\\.\\DISPLAY2',
  modelId: 'DEL4098',
  displayName: 'DEL4098',
  isPrimary: false,
  isWmiMatched: false,
  wmiOutcome: 'unmatched',
  ddcOutcome: 'readonly',
  channel: 'unsupported',
  currentBrightness: 55,
  supported: false,
  reason: 'DDC/CI 只读；WMI 实例不匹配内置屏。'
}

describe('BrightnessDiagnosticCard', () => {
  it('展示说明文案与「开始检测」按钮，检测中禁用并改文案', async () => {
    const idle = await renderCard({ diagnostics: null, diagnosing: false })

    expect(idle).toContain('亮度调节检测')
    expect(idle).toContain('开始检测')
    expect(idle).toContain('WMI（内置屏）')
    expect(idle).toContain('DDC/CI（外接显示器）')
    expect(idle).toContain('Gamma 软件调光已移除')
    expect(idle).toContain('点击「开始检测」')
    expect(idle).not.toContain('disabled')

    const busy = await renderCard({ diagnostics: null, diagnosing: true })
    expect(busy).toContain('检测中…')
    expect(busy).toContain('disabled')
  })

  it('逐屏展示标识、主屏、当前亮度、通道、自检结果与原因', async () => {
    const html = await renderCard({
      diagnostics: { ok: true, displays: [lenovoDisplay, unsupportedDisplay] },
      diagnosing: false
    })

    expect(html).toContain('LEN9053')
    expect(html).toContain('Lenovo ThinkPad X1 Carbon · \\\\.\\DISPLAY1')
    expect(html).toContain('主屏')
    expect(html).toContain('80%')
    expect(html).toContain('WMI')
    expect(html).toContain('正常')
    expect(html).toContain('DDC/CI 自检：不可用')
    expect(html).toContain('WMI：可写')
    expect(html).toContain('DDC/CI 不可用；WMI 实例匹配内置屏且读写自检通过，可调节亮度。')

    expect(html).toContain('DEL4098')
    expect(html).toContain('55%')
    expect(html).toContain('不支持')
    expect(html).toContain('DDC/CI 自检：只读')
    expect(html).toContain('WMI：实例不匹配内置屏')
  })

  it('空结果、失败和不可读亮度都有明确呈现', async () => {
    const empty = await renderCard({ diagnostics: { ok: true, displays: [] }, diagnosing: false })
    expect(empty).toContain('未检测到当前连接的活动显示器。')

    const failed = await renderCard({
      diagnostics: { ok: false, error: '亮度检测失败：WMI 服务不可用', displays: [] },
      diagnosing: false
    })
    expect(failed).toContain('role="alert"')
    expect(failed).toContain('亮度检测失败：WMI 服务不可用')

    const noBrightness = await renderCard({
      diagnostics: { ok: true, displays: [{ ...unsupportedDisplay, currentBrightness: null }] },
      diagnosing: false
    })
    expect(noBrightness).toContain('不可用')
  })
})
