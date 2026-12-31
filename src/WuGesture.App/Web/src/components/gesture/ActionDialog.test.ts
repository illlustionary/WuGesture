import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import type { ExtensionSnapshot } from '@/utils/extensions'

const holder = vi.hoisted(() => ({
  extensions: [] as ExtensionSnapshot[]
}))

vi.mock('@/gestureEditor/context/gestureEditorContext', () => ({
  useGestureEditorContext: () => ({
    state: {
      get extensions() {
        return holder.extensions
      }
    }
  })
}))

import ActionDialog from './ActionDialog.vue'

function renderDialog(draft: Record<string, unknown>): Promise<string> {
  const dialog = ActionDialog as unknown as Component
  return renderToString(createSSRApp({ render: () => h(dialog, { open: true, draft }) }))
}

const extension: ExtensionSnapshot = {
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
  actions: [{ id: 'hide', displayName: '隐藏任务栏', description: '完全隐藏任务栏' }]
}

describe('ActionDialog 扩展动作只读展示', () => {
  beforeEach(() => {
    holder.extensions = [extension]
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

  it('展示来源扩展、动作名与描述，不显示普通命令字段', async () => {
    const html = await renderDialog({
      id: 'act_ext',
      name: '隐藏任务栏',
      actionType: 'extension',
      extensionId: 'wugesture.taskbar-control',
      extensionActionId: 'hide'
    })

    expect(html).toContain('来源扩展')
    expect(html).toContain('任务栏控制')
    expect(html).toContain('wugesture.taskbar-control · v1.0.0')
    expect(html).toContain('扩展动作')
    expect(html).toContain('隐藏任务栏')
    expect(html).toContain('完全隐藏任务栏')
    expect(html).toContain('前往扩展设置')
    expect(html).not.toContain('命令类型')
    expect(html).not.toContain('点击录制快捷键')
  })

  it('关闭或失焦自动保存，不渲染取消/确认底栏', async () => {
    const html = await renderDialog({
      id: 'act_hotkey',
      name: '',
      actionType: 'hotkey',
      keysText: 'Alt + Up'
    })

    expect(html).toContain('关闭弹窗或输入框失焦后自动保存')
    expect(html).not.toContain('base-dialog__actions')
  })

  it('名称字段仍可编辑，扩展缺失时给出提示', async () => {
    holder.extensions = []
    const html = await renderDialog({
      id: 'act_ext',
      name: '自定义名称',
      actionType: 'extension',
      extensionId: 'missing.ext',
      extensionActionId: 'run'
    })

    expect(html).toContain('自定义名称')
    expect(html).toContain('未找到该扩展')
    expect(html).toContain('扩展标识：missing.ext')
  })
})
