import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import ActionPickerDialog from './ActionPickerDialog.vue'
import type { ExtensionSnapshot } from '@/utils/extensions'

function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: null,
    license: 'MIT',
    keywords: [],
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    directory: '',
    actions: [
      { id: 'hide', displayName: '隐藏任务栏', description: '完全隐藏任务栏' },
      { id: 'show', displayName: '显示任务栏', description: null }
    ],
    ...overrides
  }
}

function renderPicker(props: Record<string, unknown>): Promise<string> {
  const picker = ActionPickerDialog as unknown as Component
  return renderToString(createSSRApp({ render: () => h(picker, { open: true, actions: [], ...props }) }))
}

function actionItemTag(html: string, actionName: string): string {
  const marker = `>${actionName}</strong>`
  const start = html.indexOf(marker)
  if (start < 0) {
    return ''
  }

  const buttonStart = html.lastIndexOf('<button', start)
  const buttonEnd = html.indexOf('>', buttonStart)
  return html.slice(buttonStart, buttonEnd + 1)
}

describe('ActionPickerDialog 扩展动作分组', () => {
  beforeEach(() => {
    vi.stubGlobal('document', {
      activeElement: null,
      addEventListener: () => {},
      removeEventListener: () => {}
    })
    vi.stubGlobal('HTMLElement', class {})
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('按扩展分组展示动作名称与描述，并保留原有动作库分组', async () => {
    const html = await renderPicker({
      actions: [{ id: 'act_1', name: '任务视图', actionType: 'hotkey', keysText: 'Win + Tab' }],
      extensions: [createExtension()]
    })

    expect(html).toContain('扩展动作 · 任务栏控制')
    expect(html).toContain('隐藏任务栏')
    expect(html).toContain('完全隐藏任务栏')
    expect(html).toContain('显示任务栏')
    expect(html).toContain('来自「任务栏控制」')
    expect(html).toContain('＋ 新建动作')
    expect(html).toContain('全部动作')
    expect(html).toContain('任务视图')
    expect(actionItemTag(html, '隐藏任务栏')).not.toContain('disabled')
  })

  it('禁用或加载失败的扩展动作灰显不可选并给出原因', async () => {
    const html = await renderPicker({
      extensions: [
        createExtension({ enabled: false, status: 'disabled' }),
        createExtension({
          id: 'broken.ext',
          name: '坏扩展',
          status: 'initFailed',
          actions: [{ id: 'boom', displayName: '坏动作', description: '无法执行' }]
        })
      ]
    })

    const disabledButton = actionItemTag(html, '隐藏任务栏')
    expect(disabledButton).toContain('disabled')
    expect(disabledButton).toContain('is-disabled')
    expect(html).toContain('不可用：扩展已禁用。')

    const failedButton = actionItemTag(html, '坏动作')
    expect(failedButton).toContain('disabled')
    expect(html).toContain('扩展动作 · 坏扩展')
    expect(html).toContain('不可用：扩展初始化失败。')
  })

  it('没有扩展或有扩展但没有动作时不显示扩展分组', async () => {
    const emptyHtml = await renderPicker({ extensions: [] })
    expect(emptyHtml).not.toContain('扩展动作 ·')

    const noActionsHtml = await renderPicker({
      extensions: [createExtension({ actions: [] })]
    })
    expect(noActionsHtml).not.toContain('扩展动作 ·')
  })
})
