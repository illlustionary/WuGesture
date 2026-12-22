import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import ExtensionsSettings from './ExtensionsSettings.vue'
import type { ExtensionActionResultView, ExtensionSnapshot } from '@/utils/extensions'

interface ExtensionsSettingsFixtureProps {
  extensions?: ExtensionSnapshot[]
  extensionsDirectory?: string
  extensionsLoaded?: boolean
  pendingAction?: { extensionId: string; actionId: string } | null
  pendingToggle?: { extensionId: string; enabled: boolean } | null
  actionResult?: ExtensionActionResultView | null
}

function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: '完全隐藏任务栏，并在需要时恢复',
    license: 'MIT',
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    actions: [
      { id: 'hide', displayName: '隐藏任务栏', description: '完全隐藏任务栏' },
      { id: 'show', displayName: '显示任务栏', description: null }
    ],
    ...overrides
  }
}

function renderComponent(props: ExtensionsSettingsFixtureProps = {}): Promise<string> {
  const component = ExtensionsSettings as unknown as Component
  return renderToString(createSSRApp({ render: () => h(component, props) }))
}

function executeButtonTag(html: string, extensionId: string, actionId: string): string {
  const actionPattern = new RegExp(
    `data-extension-action="${actionId}"[\\s\\S]*?(<button[^>]*data-extension-execute[^>]*>)`
  )
  const scoped = html.slice(html.indexOf(`data-extension-id="${extensionId}"`))
  return scoped.match(actionPattern)?.[1] ?? ''
}

describe('ExtensionsSettings 空态与工具区', () => {
  it('展示安全提示、重载/打开目录按钮，并在空态说明扩展目录', async () => {
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/Users/demo/AppData/Roaming/WuGesture/extensions'
    })

    expect(html).toContain('扩展以完全信任方式在宿主进程内运行，仅安装可信来源')
    expect(html).toContain('data-extension-reload')
    expect(html).toContain('重载')
    expect(html).toContain('打开扩展目录')
    expect(html).toContain('尚未安装扩展')
    expect(html).toContain('C:/Users/demo/AppData/Roaming/WuGesture/extensions')
    expect(html).not.toContain('data-extension-id=')
  })

  it('尚未收到 extensions 消息时显示读取中，不显示空态说明', async () => {
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: false,
      extensionsDirectory: ''
    })

    expect(html).toContain('正在读取扩展')
    expect(html).not.toContain('尚未安装扩展')
    expect(html).toContain('浏览器预览中不可用')
  })
})

describe('ExtensionsSettings 扩展列表', () => {
  it('渲染名称、版本、作者、许可、描述、状态与动作列表', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions'
    })

    expect(html).toContain('任务栏控制')
    expect(html).toContain('v1.0.0')
    expect(html).toContain('作者：tester')
    expect(html).toContain('许可：MIT')
    expect(html).toContain('完全隐藏任务栏，并在需要时恢复')
    expect(html).toContain('已加载')
    expect(html).toContain('隐藏任务栏')
    expect(html).toContain('完全隐藏任务栏')
    expect(html).toContain('显示任务栏')
    expect(html).toContain('data-extension-action="hide"')
    expect(html).toContain('data-extension-action="show"')
    expect(executeButtonTag(html, 'wugesture.taskbar-control', 'hide')).not.toContain('disabled')
    expect(html).not.toContain('data-extension-reason')
  })

  it('禁用扩展展示原因、动作仍列出但执行按钮禁用，error 文案单独展示', async () => {
    const html = await renderComponent({
      extensions: [
        createExtension({
          enabled: false,
          status: 'disabled',
          error: '扩展已停用'
        })
      ],
      extensionsLoaded: true
    })

    expect(html).toContain('扩展已停用')
    expect(html).toContain('data-extension-reason')
    expect(html).toContain('扩展已禁用。')
    expect(html).toContain('隐藏任务栏')
    expect(executeButtonTag(html, 'wugesture.taskbar-control', 'hide')).toContain('disabled')
    expect(executeButtonTag(html, 'wugesture.taskbar-control', 'show')).toContain('disabled')
    expect(html).toMatch(/role="switch"[^>]*aria-checked="false"/)
  })

  it('加载失败的扩展给出状态对应原因并禁用执行', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ status: 'manifestInvalid', error: '缺少 id' })],
      extensionsLoaded: true
    })

    expect(html).toContain('清单无效')
    expect(html).toContain('缺少 id')
    expect(html).toContain('扩展清单无效，无法加载。')
    expect(executeButtonTag(html, 'wugesture.taskbar-control', 'hide')).toContain('disabled')
  })

  it('切换中的启用开关反映目标状态、禁用并显示处理中', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      pendingToggle: { extensionId: 'wugesture.taskbar-control', enabled: false }
    })

    expect(html).toContain('正在切换…')
    expect(html).toMatch(/role="switch"[^>]*disabled/)
    expect(html).toMatch(/role="switch"[^>]*aria-checked="false"/)
  })
})

describe('ExtensionsSettings 动作执行状态与提示', () => {
  it('正在执行的动作按钮禁用并显示执行中，其它动作按钮也禁用', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      pendingAction: { extensionId: 'wugesture.taskbar-control', actionId: 'hide' }
    })

    const hideButton = executeButtonTag(html, 'wugesture.taskbar-control', 'hide')
    const showButton = executeButtonTag(html, 'wugesture.taskbar-control', 'show')
    expect(hideButton).toContain('disabled')
    expect(showButton).toContain('disabled')
    expect(html).toContain('执行中…')
  })

  it('成功结果为 status 提示，失败结果为 alert 提示', async () => {
    const successHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      actionResult: {
        extensionId: 'wugesture.taskbar-control',
        actionId: 'hide',
        success: true,
        error: null,
        message: '已执行扩展动作「隐藏任务栏」。'
      }
    })

    expect(successHtml).toContain('data-extension-result="success"')
    expect(successHtml).toContain('role="status"')
    expect(successHtml).toContain('已执行扩展动作「隐藏任务栏」。')

    const failureHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      actionResult: {
        extensionId: 'wugesture.taskbar-control',
        actionId: 'hide',
        success: false,
        error: '窗口未找到',
        message: '扩展动作「隐藏任务栏」执行失败：窗口未找到'
      }
    })

    expect(failureHtml).toContain('data-extension-result="error"')
    expect(failureHtml).toContain('role="alert"')
    expect(failureHtml).toContain('扩展动作「隐藏任务栏」执行失败：窗口未找到')
  })
})
