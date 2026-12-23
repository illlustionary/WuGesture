import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import ExtensionsSettings from './ExtensionsSettings.vue'
import type {
  ExtensionActionResultView,
  ExtensionCatalogEntry,
  ExtensionOperationResultView,
  ExtensionSnapshot
} from '@/utils/extensions'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'
import type { ExtensionSettingsTab } from './extensionsSettingsModel'

interface ExtensionsSettingsFixtureProps {
  extensions?: ExtensionSnapshot[]
  extensionsDirectory?: string
  extensionsLoaded?: boolean
  pendingAction?: { extensionId: string; actionId: string } | null
  pendingToggle?: { extensionId: string; enabled: boolean } | null
  actionResult?: ExtensionActionResultView | null
  catalog?: ExtensionCatalogEntry[]
  catalogLoaded?: boolean
  catalogError?: string | null
  catalogLoading?: boolean
  pendingOperation?: PendingExtensionOperation | null
  operationResult?: ExtensionOperationResultView | null
  initialTab?: ExtensionSettingsTab
  initialSelectedId?: string | null
  initialUninstallConfirm?: boolean
}

function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: '完全隐藏任务栏，并在需要时恢复；这是一段只应在详情页出现的完整描述。',
    license: 'MIT',
    keywords: ['taskbar', 'windows', 'productivity', 'fourth-keyword'],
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

function createCatalogEntry(overrides: Partial<ExtensionCatalogEntry> = {}): ExtensionCatalogEntry {
  return {
    id: 'wugesture.volume-wheel',
    name: '滚轮音量',
    version: '2.1.0',
    author: 'catalog-author',
    description: '通过滚轮调节系统音量；这是一段只应在详情页出现的完整描述。',
    license: 'Apache-2.0',
    homepage: 'https://example.com/volume-wheel',
    keywords: ['volume', 'wheel', 'audio', 'extra-catalog-keyword'],
    minHostVersion: '1.18.0',
    apiVersion: 1,
    size: 20480,
    ...overrides
  }
}

function renderComponent(props: ExtensionsSettingsFixtureProps = {}): Promise<string> {
  const component = ExtensionsSettings as unknown as Component
  return renderToString(createSSRApp({ render: () => h(component, props) }))
}

function extensionCardHtml(html: string, extensionId: string): string {
  const marker = `data-extension-id="${extensionId}"`
  const start = html.indexOf(marker)
  if (start < 0) {
    return ''
  }

  const next = html.indexOf('data-extension-id="', start + marker.length)
  return html.slice(start, next >= 0 ? next : undefined)
}

function buttonTagWithAttr(scope: string, attr: string): string {
  const escaped = attr.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  const pattern = new RegExp(`<button[^>]*\\s${escaped}(?=[\\s=>])[^>]*>`)
  return scope.match(pattern)?.[0] ?? ''
}

function detailExecuteButtonTag(html: string, actionId: string): string {
  const actionPattern = new RegExp(
    `data-extension-action="${actionId}"[\\s\\S]*?(<button[^>]*data-extension-execute[^>]*>)`
  )
  return html.match(actionPattern)?.[1] ?? ''
}

describe('ExtensionsSettings 空态与工具区', () => {
  it('展示安全提示、重载/打开目录按钮、标签页，并在空态说明扩展目录', async () => {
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
    expect(html).toContain('data-extension-tab="installed"')
    expect(html).toContain('data-extension-tab="browse"')
    expect(html).toContain('已安装 (0)')
    expect(html).toContain('可浏览 (0)')
    expect(html).not.toContain('data-extension-detail-view')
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

describe('ExtensionsSettings 已安装列表', () => {
  it('紧凑列表展示名称、版本、状态、最多 3 个关键词与详情按钮，不展开描述/元信息/动作', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry(), createCatalogEntry({ id: 'ext.second', name: '另一个插件' })]
    })

    const card = extensionCardHtml(html, 'wugesture.taskbar-control')
    expect(card).not.toBe('')
    expect(card).toContain('任务栏控制')
    expect(card).toContain('v1.0.0')
    expect(card).toContain('已加载')
    expect(card).toContain('data-extension-status-badge')
    expect(card).toContain('data-extension-detail')
    expect(card).toContain('详情')
    expect(card.match(/data-extension-keyword/g)).toHaveLength(3)
    expect(card).toContain('taskbar')
    expect(card).toContain('windows')
    expect(card).toContain('productivity')
    expect(card).not.toContain('fourth-keyword')

    // 列表不显示完整描述、作者/许可元信息、动作与错误原因
    expect(html).not.toContain('这是一段只应在详情页出现的完整描述')
    expect(html).not.toContain('作者：')
    expect(html).not.toContain('data-extension-action')
    expect(html).not.toContain('data-extension-reason')
    expect(html).not.toContain('data-extension-uninstall')

    // 标签计数：2 个可浏览索引条目均未安装
    expect(html).toContain('已安装 (1)')
    expect(html).toContain('可浏览 (2)')
  })

  it('没有 keywords 的扩展不渲染关键词标签；错误与不可用原因不在列表展开', async () => {
    const html = await renderComponent({
      extensions: [
        createExtension({
          enabled: false,
          status: 'disabled',
          error: '扩展已停用',
          keywords: []
        })
      ],
      extensionsLoaded: true
    })

    expect(html).not.toContain('data-extension-keyword')
    expect(html).not.toContain('扩展已停用')
    expect(html).not.toContain('data-extension-reason')
    expect(html).toContain('已禁用')
  })
})

describe('ExtensionsSettings 可浏览列表', () => {
  it('过滤掉已安装条目，展示索引条目的名称、版本、关键词与详情/安装按钮', async () => {
    const installed = createExtension()
    const installedEntry = createCatalogEntry({ id: installed.id, name: '索引里的任务栏控制' })
    const fresh = createCatalogEntry()
    const html = await renderComponent({
      extensions: [installed],
      extensionsLoaded: true,
      catalog: [installedEntry, fresh],
      catalogLoaded: true,
      initialTab: 'browse'
    })

    expect(html).toContain('data-extension-list="browse"')
    expect(html).not.toContain('data-extension-list="installed"')
    expect(html).toContain('已安装 (1)')
    expect(html).toContain('可浏览 (1)')
    expect(html).not.toContain('索引里的任务栏控制')

    const card = extensionCardHtml(html, 'wugesture.volume-wheel')
    expect(card).toContain('滚轮音量')
    expect(card).toContain('v2.1.0')
    expect(card).toContain('data-extension-detail')
    expect(card).toContain('data-extension-install')
    expect(card).toContain('安装')
    expect(card.match(/data-extension-keyword/g)).toHaveLength(3)
    expect(card).toContain('volume')
    expect(card).not.toContain('extra-catalog-keyword')
    expect(card).not.toContain('这是一段只应在详情页出现的完整描述')
    expect(buttonTagWithAttr(card, 'data-extension-install')).not.toContain('disabled')
  })

  it('安装中的条目显示安装中…并禁用，任意操作进行中时其它安装按钮也禁用', async () => {
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      catalog: [
        createCatalogEntry({ id: 'ext.first', name: '插件一' }),
        createCatalogEntry({ id: 'ext.second', name: '插件二' })
      ],
      catalogLoaded: true,
      initialTab: 'browse',
      pendingOperation: { extensionId: 'ext.first', operation: 'install' }
    })

    const firstCard = extensionCardHtml(html, 'ext.first')
    const secondCard = extensionCardHtml(html, 'ext.second')
    expect(firstCard).toContain('安装中…')
    expect(buttonTagWithAttr(firstCard, 'data-extension-install')).toContain('disabled')
    expect(secondCard).not.toContain('安装中…')
    expect(secondCard).toContain('安装')
    expect(buttonTagWithAttr(secondCard, 'data-extension-install')).toContain('disabled')
  })

  it('卸载进行中时安装按钮同样禁用且不显示安装中', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ id: 'ext.installed' })],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: 'ext.fresh', name: '新插件' })],
      catalogLoaded: true,
      initialTab: 'browse',
      pendingOperation: { extensionId: 'ext.installed', operation: 'uninstall' }
    })

    const card = extensionCardHtml(html, 'ext.fresh')
    expect(card).not.toContain('安装中…')
    expect(buttonTagWithAttr(card, 'data-extension-install')).toContain('disabled')
  })

  it('未加载时显示正在获取插件索引…并显示刷新索引按钮', async () => {
    const html = await renderComponent({
      initialTab: 'browse',
      catalogLoaded: false,
      catalogLoading: true
    })

    expect(html).toContain('正在获取插件索引…')
    expect(html).toContain('data-extension-catalog-refresh')
    expect(html).toContain('刷新索引')
    expect(html).not.toContain('暂无可浏览的插件')
  })

  it('索引出错时展示错误文案与刷新索引按钮（含浏览器预览文案）', async () => {
    const errorText = '浏览器预览中无法获取插件索引，请在 WuGesture 桌面应用中浏览插件。'
    const html = await renderComponent({
      initialTab: 'browse',
      catalog: [],
      catalogLoaded: true,
      catalogError: errorText
    })

    expect(html).toContain(errorText)
    expect(html).toContain('data-extension-catalog-retry')
    expect(html).toContain('刷新索引')
    expect(html).not.toContain('暂无可浏览的插件')
  })

  it('索引为空或全部已安装时显示暂无可浏览的插件', async () => {
    const emptyHtml = await renderComponent({
      initialTab: 'browse',
      catalog: [],
      catalogLoaded: true
    })
    expect(emptyHtml).toContain('暂无可浏览的插件')

    const allInstalledHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', name: '索引里的任务栏控制' })],
      catalogLoaded: true,
      initialTab: 'browse'
    })
    expect(allInstalledHtml).toContain('暂无可浏览的插件')
    expect(allInstalledHtml).toContain('可浏览 (0)')
    expect(allInstalledHtml).not.toContain('索引里的任务栏控制')
  })
})

describe('ExtensionsSettings 已安装扩展详情', () => {
  it('详情页展示完整描述、元信息、关键词、主页、动作与卸载/打开目录按钮', async () => {
    const extension = createExtension()
    const html = await renderComponent({
      extensions: [extension],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: extension.id, homepage: 'https://example.com/taskbar' })],
      catalogLoaded: true,
      initialSelectedId: extension.id
    })

    expect(html).toContain('data-extension-detail-view="installed"')
    expect(html).toContain('data-extension-back')
    expect(html).toContain('返回')
    expect(html).not.toContain('data-extension-tab=')
    expect(html).toContain('任务栏控制')
    expect(html).toContain('v1.0.0')
    expect(html).toContain('已加载')
    expect(html).toContain('fourth-keyword')
    expect(html).toContain('作者：tester')
    expect(html).toContain('许可：MIT')
    expect(html).toContain('标识：wugesture.taskbar-control')
    expect(html).toContain('主页：https://example.com/taskbar')
    expect(html).toContain('这是一段只应在详情页出现的完整描述')
    expect(html).toContain('data-extension-action="hide"')
    expect(html).toContain('data-extension-action="show"')
    expect(detailExecuteButtonTag(html, 'hide')).not.toContain('disabled')
    expect(html).not.toContain('data-extension-reason')
    expect(html).toContain('data-extension-detail-open-folder')
    expect(html).toContain('data-extension-uninstall')
    expect(html).not.toContain('data-extension-install')

    // 默认不展开卸载确认区
    expect(html).not.toContain('确认卸载')
    expect(html).not.toContain('data-extension-uninstall-confirm-button')
    expect(html).not.toContain('data-extension-uninstall-cancel')
    expect(/data-extension-uninstall-confirm(?![-\w])/.test(html)).toBe(false)
  })

  it('没有索引主页时不展示主页字段', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control'
    })

    expect(html).not.toContain('data-extension-homepage')
    expect(html).not.toContain('主页：')
  })

  it('禁用扩展在详情页展示错误、不可用原因，开关与动作执行禁用', async () => {
    const html = await renderComponent({
      extensions: [
        createExtension({
          enabled: false,
          status: 'disabled',
          error: '扩展已停用'
        })
      ],
      extensionsLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control'
    })

    expect(html).toContain('扩展已停用')
    expect(html).toContain('data-extension-reason')
    expect(html).toContain('扩展已禁用。')
    expect(html).toContain('隐藏任务栏')
    expect(detailExecuteButtonTag(html, 'hide')).toContain('disabled')
    expect(detailExecuteButtonTag(html, 'show')).toContain('disabled')
    expect(html).toMatch(/role="switch"[^>]*aria-checked="false"/)
  })

  it('切换中的启用开关与执行中的动作在详情页反映等待态', async () => {
    const pendingToggleHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control',
      pendingToggle: { extensionId: 'wugesture.taskbar-control', enabled: false }
    })

    expect(pendingToggleHtml).toContain('正在切换…')
    expect(pendingToggleHtml).toMatch(/role="switch"[^>]*disabled/)
    expect(pendingToggleHtml).toMatch(/role="switch"[^>]*aria-checked="false"/)

    const pendingActionHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control',
      pendingAction: { extensionId: 'wugesture.taskbar-control', actionId: 'hide' }
    })

    expect(detailExecuteButtonTag(pendingActionHtml, 'hide')).toContain('disabled')
    expect(detailExecuteButtonTag(pendingActionHtml, 'show')).toContain('disabled')
    expect(pendingActionHtml).toContain('执行中…')
  })

  it('卸载确认区展示删除目录且不可恢复的提示，并提供确认卸载与取消按钮', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control',
      initialUninstallConfirm: true
    })

    expect(/data-extension-uninstall-confirm(?![-\w])/.test(html)).toBe(true)
    expect(html).toContain('无法恢复')
    expect(html).toContain('wugesture.taskbar-control')
    expect(html).toContain('确认卸载')
    expect(html).toContain('取消')
    expect(html).toContain('data-extension-uninstall-cancel')

    const confirmButton = buttonTagWithAttr(html, 'data-extension-uninstall-confirm-button')
    expect(confirmButton).not.toBe('')
    expect(confirmButton).not.toContain('disabled')
    expect(html).not.toContain('卸载中…')
  })

  it('卸载进行中时卸载与确认卸载按钮禁用并显示卸载中…', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control',
      initialUninstallConfirm: true,
      pendingOperation: { extensionId: 'wugesture.taskbar-control', operation: 'uninstall' }
    })

    const confirmButton = buttonTagWithAttr(html, 'data-extension-uninstall-confirm-button')
    expect(confirmButton).toContain('disabled')
    expect(html).toContain('卸载中…')
    expect(buttonTagWithAttr(html, 'data-extension-uninstall')).toContain('disabled')
  })

  it('选中 id 不在已安装与索引中时回落到列表页', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'missing.ext'
    })

    expect(html).not.toContain('data-extension-detail-view')
    expect(html).toContain('data-extension-tab="installed"')
    expect(html).toContain('data-extension-list="installed"')
  })
})

describe('ExtensionsSettings 可浏览条目详情', () => {
  it('展示条目完整信息与安装按钮，不出现卸载按钮', async () => {
    const entry = createCatalogEntry()
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      catalog: [entry],
      catalogLoaded: true,
      initialTab: 'browse',
      initialSelectedId: entry.id
    })

    expect(html).toContain('data-extension-detail-view="catalog"')
    expect(html).toContain('data-extension-back')
    expect(html).toContain('滚轮音量')
    expect(html).toContain('v2.1.0')
    expect(html).toContain('作者：catalog-author')
    expect(html).toContain('许可：Apache-2.0')
    expect(html).toContain('标识：wugesture.volume-wheel')
    expect(html).toContain('主页：https://example.com/volume-wheel')
    expect(html).toContain('extra-catalog-keyword')
    expect(html).toContain('这是一段只应在详情页出现的完整描述')
    expect(html).toContain('data-extension-install')
    expect(html).not.toContain('data-extension-uninstall')
    expect(buttonTagWithAttr(html, 'data-extension-install')).not.toContain('disabled')
  })

  it('安装中的条目详情按钮禁用并显示安装中…', async () => {
    const entry = createCatalogEntry()
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      catalog: [entry],
      catalogLoaded: true,
      initialSelectedId: entry.id,
      pendingOperation: { extensionId: entry.id, operation: 'install' }
    })

    expect(html).toContain('安装中…')
    expect(buttonTagWithAttr(html, 'data-extension-install')).toContain('disabled')
  })

  it('同 id 条目已安装时以已安装详情为准', async () => {
    const extension = createExtension()
    const html = await renderComponent({
      extensions: [extension],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: extension.id })],
      catalogLoaded: true,
      initialSelectedId: extension.id
    })

    expect(html).toContain('data-extension-detail-view="installed"')
    expect(html).toContain('data-extension-uninstall')
    expect(html).not.toContain('data-extension-install')
  })
})

describe('ExtensionsSettings 动作执行状态与提示', () => {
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

  it('安装/卸载结果横幅展示成功或失败文案并带关闭按钮', async () => {
    const successHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      operationResult: {
        extensionId: 'wugesture.taskbar-control',
        operation: 'uninstall',
        success: true,
        error: null,
        message: '已卸载扩展「任务栏控制」。'
      }
    })

    expect(successHtml).toContain('data-extension-operation-result="success"')
    expect(successHtml).toContain('role="status"')
    expect(successHtml).toContain('已卸载扩展「任务栏控制」。')
    expect(successHtml).toContain('data-extension-operation-result-dismiss')

    const failureHtml = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      operationResult: {
        extensionId: 'wugesture.volume-wheel',
        operation: 'install',
        success: false,
        error: '下载失败',
        message: '安装扩展失败：下载失败'
      }
    })

    expect(failureHtml).toContain('data-extension-operation-result="error"')
    expect(failureHtml).toContain('role="alert"')
    expect(failureHtml).toContain('安装扩展失败：下载失败')
  })
})
