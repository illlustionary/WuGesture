import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import ActionCommandLabel from './ActionCommandLabel.vue'

function renderLabel(props: Record<string, unknown>): Promise<string> {
  const component = ActionCommandLabel as unknown as Component
  return renderToString(createSSRApp({ render: () => h(component, props) }))
}

describe('ActionCommandLabel 扩展动作', () => {
  it('扩展动作以标签形式展示动作名，不渲染快捷键字段', async () => {
    const html = await renderLabel({
      source: {
        actionType: 'extension',
        name: '隐藏任务栏',
        extensionId: 'ext',
        extensionActionId: 'hide',
        keysText: 'Alt + Left'
      }
    })

    expect(html).toContain('keycap')
    expect(html).toContain('隐藏任务栏')
    expect(html).not.toContain('Alt')
  })

  it('动作名为空时回退到扩展与动作标识', async () => {
    const html = await renderLabel({
      source: { actionType: 'extension', extensionId: 'ext', extensionActionId: 'hide' }
    })

    expect(html).toContain('扩展: ext/hide')
  })
})
