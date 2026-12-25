import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createSSRApp, defineComponent, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import extensionsSettingsRootSource from 'virtual:raw-source?path=./src/pages/settings/components/ExtensionsSettings.vue&raw'
import extensionDetailDialogSource from 'virtual:raw-source?path=./src/pages/settings/components/extensions/ExtensionDetailDialog.vue&raw'
import installedExtensionsListSource from 'virtual:raw-source?path=./src/pages/settings/components/extensions/InstalledExtensionsList.vue&raw'
import extensionLibraryListSource from 'virtual:raw-source?path=./src/pages/settings/components/extensions/ExtensionLibraryList.vue&raw'
import extensionCardStylesSource from 'virtual:raw-source?path=./src/pages/settings/components/extensions/_extensionCards.scss&raw'
import ExtensionsSettings from './ExtensionsSettings.vue'
import type {
  ExtensionActionResultView,
  ExtensionCatalogEntry,
  ExtensionOperationResultView,
  ExtensionSnapshot
} from '@/utils/extensions'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'
import type { ExtensionSettingsTab } from './extensionsSettingsModel'

const extensionsSettingsSource = [
  extensionsSettingsRootSource,
  extensionDetailDialogSource,
  installedExtensionsListSource,
  extensionLibraryListSource,
  extensionCardStylesSource
].join('\n')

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
  pendingReload?: boolean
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
    directory: '',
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

function buttonTagsByLabel(html: string, label: string): string[] {
  const pattern = /<button[^>]*>[\s\S]*?<\/button>/g
  const tags: string[] = []
  for (const match of html.matchAll(pattern)) {
    if (match[0].includes(label)) {
      const opening = match[0].match(/^<button[^>]*>/)?.[0]
      if (opening) {
        tags.push(opening)
      }
    }
  }
  return tags
}

function detailExecuteButtonTag(html: string, actionId: string): string {
  const actionPattern = new RegExp(
    `data-extension-action="${actionId}"[\\s\\S]*?(<button[^>]*data-extension-execute[^>]*>)`
  )
  return html.match(actionPattern)?.[1] ?? ''
}

function statusBadgeText(scope: string): string {
  return (
    scope
      .match(/<span[^>]*data-extension-status-badge[^>]*>([\s\S]*?)<\/span>/)?.[1]
      ?.replace(/<[^>]+>/g, '')
      .trim() ?? ''
  )
}

// SFC 在测试环境下按 SSR 编译（无客户端 render），无法直接挂载并派发点击事件。
// 这里在 SSR 渲染上下文中调用组件 setup 拿到与模板同一份绑定，再直接触发模板点击绑定的处理函数，
// 配合 SSR 输出中的按钮/属性断言与源码绑定断言，验证事件 emit 的参数与接线。
interface ExtensionsSettingsSetupBindings {
  detailDirectory: { value: string }
  rowActions: {
    updateClick: (event: { stopPropagation: () => void }, extensionId: string) => void
  }
  toolbarActions: { openFolder: () => void }
  openDetailFolder: () => void
  requestUpdate: (extensionId: string) => void
}

async function captureSetupBindings(props: ExtensionsSettingsFixtureProps = {}) {
  const emit = vi.fn()
  const captured: { value: ExtensionsSettingsSetupBindings | null } = { value: null }
  const component = ExtensionsSettings as unknown as Component & {
    setup: (props: Record<string, unknown>, context: Record<string, unknown>) => unknown
  }
  const wrapper = defineComponent({
    setup() {
      captured.value = component.setup(
        {
          extensions: [],
          extensionsDirectory: '',
          extensionsLoaded: false,
          pendingAction: null,
          pendingToggle: null,
          actionResult: null,
          catalog: [],
          catalogLoaded: false,
          catalogError: null,
          catalogLoading: false,
          pendingOperation: null,
          pendingReload: false,
          operationResult: null,
          initialTab: 'installed',
          initialSelectedId: null,
          initialUninstallConfirm: false,
          ...props
        },
        { emit, expose: () => {}, attrs: {}, slots: {} }
      ) as ExtensionsSettingsSetupBindings
      return () => h('div')
    }
  })
  await renderToString(createSSRApp(wrapper))
  if (!captured.value) {
    throw new Error('ExtensionsSettings setup 未返回绑定')
  }

  return { bindings: captured.value, emit }
}

// BaseDialog 在 SSR 下仍会读写 document 来做焦点管理；与非浏览器测试一致，提供最小桩对象。
beforeEach(() => {
  vi.stubGlobal('document', {
    activeElement: null,
    body: null,
    documentElement: null,
    addEventListener: () => {},
    removeEventListener: () => {}
  })
  vi.stubGlobal('HTMLElement', class {})
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('ExtensionsSettings 空态与工具区', () => {
  it('展示安全提示、重载按钮、可点击目录与标签页，并在空态说明扩展目录', async () => {
    const directory = 'C:/Users/demo/AppData/Roaming/WuGesture/extensions'
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      extensionsDirectory: directory
    })

    expect(html).toContain('扩展以完全信任方式在宿主进程内运行，仅安装可信来源')
    expect(html).toContain('data-extension-reload')
    expect(html).toContain('重载')
    expect(html).not.toContain('打开扩展目录')
    expect(html).toContain('尚未安装扩展')
    expect(html).toContain(directory)
    expect(html).not.toContain('data-extension-id=')
    expect(html).toContain('data-extension-tab="installed"')
    expect(html).toContain('data-extension-tab="browse"')
    expect(html).toContain('aria-label="已安装与扩展库"')
    expect(html).toContain('已安装 (0)')
    expect(html).toContain('扩展库 (0)')
    expect(html).not.toContain('可浏览')
    expect(html).not.toContain('拓展')
    expect(html).not.toContain('data-extension-detail-view')

    const pathButton = buttonTagWithAttr(html, 'data-extension-open-folder')
    expect(pathButton).not.toBe('')
    expect(pathButton).toContain(`title="${directory}"`)
    expect(pathButton).not.toContain('disabled')
    expect(html).not.toContain('<code')
  })

  it('浏览器预览没有目录时路径文本不可点击并给回退文案', async () => {
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      extensionsDirectory: ''
    })

    expect(html).toContain('浏览器预览中不可用')
    expect(html).not.toContain('data-extension-open-folder')
    expect(html).not.toContain('打开扩展目录')
  })

  it('重载进行中时重载按钮禁用并显示加载态', async () => {
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      pendingReload: true
    })

    expect(html).toContain('重载中…')
    const reloadButton = buttonTagWithAttr(html, 'data-extension-reload')
    expect(reloadButton).toContain('disabled')
    expect(reloadButton).toContain('aria-busy="true"')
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
  it('紧凑列表展示名称、版本、状态、最多 3 个关键词与整行详情入口，不显示详情按钮、不展开描述/元信息/动作', async () => {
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
    expect(card).toContain('已安装')
    expect(card).toContain('data-extension-status-badge')
    expect(card).toContain('role="button"')
    expect(card).toContain('tabindex="0"')
    expect(card).toContain('aria-label="查看扩展详情：任务栏控制"')
    expect(card).not.toContain('data-extension-detail')
    expect(buttonTagsByLabel(card, '详情')).toHaveLength(0)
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

    // 标签计数：已安装 1 个，扩展库展示索引全部 2 个条目
    expect(html).toContain('已安装 (1)')
    expect(html).toContain('扩展库 (2)')
  })

  it('扩展列表非空时列表页正常渲染，不被原生 template 元素包裹', async () => {
    const directory = 'C:/extensions'
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      extensionsDirectory: directory
    })

    // 裸 <template> 会被 Vue 渲染成惰性原生元素，导致浏览器中列表与标签页不可见。
    expect(html).not.toMatch(/<template[\s>]/)
    expect(html).toContain('class="extensions-tabs"')
    expect(html).toContain('role="tablist"')
    expect(html).toContain('data-extension-tab="installed"')
    expect(html).toContain('已安装 (1)')
    expect(html).toContain('扩展库 (0)')

    const pathButton = buttonTagWithAttr(html, 'data-extension-open-folder')
    expect(pathButton).not.toBe('')
    expect(pathButton).toContain(`title="${directory}"`)

    expect(html).toContain('data-extension-list="installed"')
    const card = extensionCardHtml(html, 'wugesture.taskbar-control')
    expect(card).not.toBe('')
    expect(card).toMatch(/<h4[^>]*>任务栏控制<\/h4>/)
    expect(card).toContain('role="button"')
    expect(card).toContain('tabindex="0"')
    expect(card).not.toContain('data-extension-detail')
    expect(buttonTagsByLabel(card, '详情')).toHaveLength(0)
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

  it('已安装且索引版本更高时徽标显示「可更新」并使用 update 色调，controls 提供更新按钮', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.1.0' })],
      catalogLoaded: true
    })

    const card = extensionCardHtml(html, 'wugesture.taskbar-control')
    expect(statusBadgeText(card)).toBe('可更新')
    expect(card).toContain('extension-card__status--update')
    expect(card).not.toContain('extension-card__status--success')
    const updateButton = buttonTagWithAttr(card, 'data-extension-update')
    expect(updateButton).not.toBe('')
    expect(updateButton).not.toContain('disabled')
    expect(card).toContain('更新')
  })

  it('索引版本不高于已安装版本时徽标保持「已安装」且不显示更新按钮', async () => {
    const equalVersionHtml = await renderComponent({
      extensions: [createExtension({ version: '2.1.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.1.0' })],
      catalogLoaded: true
    })
    const equalCard = extensionCardHtml(equalVersionHtml, 'wugesture.taskbar-control')
    expect(statusBadgeText(equalCard)).toBe('已安装')
    expect(equalCard).toContain('extension-card__status--success')
    expect(equalCard).not.toContain('extension-card__status--update')
    expect(equalCard).not.toContain('data-extension-update')

    const noCatalogHtml = await renderComponent({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: []
    })
    const noCatalogCard = extensionCardHtml(noCatalogHtml, 'wugesture.taskbar-control')
    expect(statusBadgeText(noCatalogCard)).toBe('已安装')
    expect(noCatalogCard).not.toContain('data-extension-update')
  })

  it('禁用但可更新的扩展状态徽标保持「已禁用」，仍提供更新按钮', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ version: '1.0.0', enabled: false, status: 'disabled' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true
    })

    const card = extensionCardHtml(html, 'wugesture.taskbar-control')
    expect(statusBadgeText(card)).toBe('已禁用')
    expect(card).toContain('extension-card__status--neutral')
    expect(card).not.toContain('extension-card__status--update')
    expect(card).toContain('data-extension-update')
    expect(buttonTagWithAttr(card, 'data-extension-update')).not.toContain('disabled')
  })

  it('更新进行中时更新按钮禁用并显示更新中…', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true,
      pendingOperation: { extensionId: 'wugesture.taskbar-control', operation: 'update' }
    })

    const card = extensionCardHtml(html, 'wugesture.taskbar-control')
    expect(card).toContain('更新中…')
    expect(buttonTagWithAttr(card, 'data-extension-update')).toContain('disabled')
  })
})

describe('ExtensionsSettings 扩展库列表', () => {
  it('展示索引全部条目（含已安装项），已安装项显示已安装且无安装按钮，未安装项显示安装按钮；列表行内无详情按钮', async () => {
    const installed = createExtension()
    const installedEntry = createCatalogEntry({ id: installed.id, name: '索引里的任务栏控制', version: '1.0.0' })
    const fresh = createCatalogEntry()
    const html = await renderComponent({
      extensions: [installed],
      extensionsLoaded: true,
      catalog: [installedEntry, fresh],
      catalogLoaded: true,
      initialTab: 'browse'
    })

    expect(html).toContain('data-extension-list="browse"')
    expect(html).toContain('aria-label="扩展库"')
    expect(html).not.toContain('data-extension-list="installed"')
    expect(html).toContain('已安装 (1)')
    expect(html).toContain('扩展库 (2)')

    const installedCard = extensionCardHtml(html, installed.id)
    expect(installedCard).not.toBe('')
    expect(installedCard).toContain('索引里的任务栏控制')
    expect(installedCard).toContain('v1.0.0')
    expect(installedCard).not.toContain('-&gt;')
    expect(installedCard).toContain('data-extension-library-state="installed"')
    expect(installedCard).not.toContain('data-extension-detail')
    expect(buttonTagsByLabel(installedCard, '详情')).toHaveLength(0)
    expect(installedCard).toContain('role="button"')
    expect(installedCard).toContain('tabindex="0"')
    expect(installedCard).toContain('aria-label="查看扩展详情：索引里的任务栏控制"')
    expect(installedCard).not.toContain('data-extension-install')
    expect(installedCard).toContain('已安装')
    expect(installedCard).toContain('data-extension-library-badge="installed"')
    expect(buttonTagWithAttr(installedCard, 'data-extension-library-badge')).toBe('')

    const freshCard = extensionCardHtml(html, 'wugesture.volume-wheel')
    expect(freshCard).toContain('滚轮音量')
    expect(freshCard).toContain('v2.1.0')
    expect(freshCard).not.toContain('-&gt;')
    expect(freshCard).not.toContain('data-extension-detail')
    expect(buttonTagsByLabel(freshCard, '详情')).toHaveLength(0)
    expect(freshCard).toContain('role="button"')
    expect(freshCard).toContain('tabindex="0"')
    expect(freshCard).toContain('data-extension-install')
    expect(freshCard).toContain('安装')
    expect(freshCard).not.toContain('data-extension-library-state="installed"')
    expect(freshCard.match(/data-extension-keyword/g)).toHaveLength(3)
    expect(freshCard).toContain('volume')
    expect(freshCard).not.toContain('extra-catalog-keyword')
    expect(freshCard).not.toContain('这是一段只应在详情页出现的完整描述')
    expect(buttonTagWithAttr(freshCard, 'data-extension-install')).not.toContain('disabled')
  })

  it('安装完成后条目无需刷新即刻显示已安装且不再提供安装按钮（基于 extensions 响应式状态）', async () => {
    const entry = createCatalogEntry()
    const before = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      catalog: [entry],
      catalogLoaded: true,
      initialTab: 'browse'
    })
    expect(extensionCardHtml(before, entry.id)).toContain('data-extension-install')
    expect(extensionCardHtml(before, entry.id)).not.toContain('data-extension-library-state="installed"')

    const after = await renderComponent({
      extensions: [createExtension({ id: entry.id, name: entry.name, version: entry.version })],
      extensionsLoaded: true,
      catalog: [entry],
      catalogLoaded: true,
      initialTab: 'browse'
    })
    const afterCard = extensionCardHtml(after, entry.id)
    expect(afterCard).toContain('data-extension-library-state="installed"')
    expect(afterCard).toContain('已安装')
    expect(afterCard).not.toContain('data-extension-install')
  })

  it('扩展库中已安装且可更新的条目行内不显示徽标，只保留更新按钮并显示 v旧版本 -> v新版本；未安装条目保持安装按钮', async () => {
    const installed = createExtension({ version: '1.1.2' })
    const updatableEntry = createCatalogEntry({ id: installed.id, name: '索引里的任务栏控制', version: '1.1.3' })
    const fresh = createCatalogEntry({ id: 'ext.fresh', name: '全新插件', version: '1.0.0' })
    const html = await renderComponent({
      extensions: [installed],
      extensionsLoaded: true,
      catalog: [updatableEntry, fresh],
      catalogLoaded: true,
      initialTab: 'browse'
    })

    const installedCard = extensionCardHtml(html, installed.id)
    expect(installedCard).toContain('data-extension-library-state="installed"')
    expect(installedCard).not.toContain('data-extension-library-badge')
    expect(installedCard).not.toContain('extension-card__installed--update')
    expect(installedCard).not.toContain('可更新')
    expect(installedCard).not.toContain('data-extension-install')
    expect(installedCard).toContain('v1.1.2 -&gt; v1.1.3')
    expect(installedCard).toContain('role="button"')
    expect(installedCard).toContain('tabindex="0"')
    expect(installedCard).toContain('aria-label="查看扩展详情：索引里的任务栏控制"')
    const updateButton = buttonTagWithAttr(installedCard, 'data-extension-update')
    expect(updateButton).not.toBe('')
    expect(updateButton).not.toContain('disabled')
    expect(installedCard).toContain('更新')

    const freshCard = extensionCardHtml(html, 'ext.fresh')
    expect(freshCard).toContain('data-extension-install')
    expect(freshCard).not.toContain('data-extension-update')
    expect(freshCard).not.toContain('data-extension-library-badge')
    expect(freshCard).toContain('v1.0.0')
    expect(freshCard).not.toContain('-&gt;')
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

  it('未加载时显示正在获取扩展索引…并显示刷新索引按钮', async () => {
    const html = await renderComponent({
      initialTab: 'browse',
      catalogLoaded: false,
      catalogLoading: true
    })

    expect(html).toContain('正在获取扩展索引…')
    expect(html).toContain('data-extension-catalog-refresh')
    expect(html).toContain('刷新索引')
    expect(html).not.toContain('扩展库暂无条目')
  })

  it('索引出错时展示错误文案与刷新索引按钮（含浏览器预览文案）', async () => {
    const errorText = '浏览器预览中无法获取扩展索引，请在 WuGesture 桌面应用中打开扩展库。'
    const html = await renderComponent({
      initialTab: 'browse',
      catalog: [],
      catalogLoaded: true,
      catalogError: errorText
    })

    expect(html).toContain(errorText)
    expect(html).toContain('data-extension-catalog-retry')
    expect(html).toContain('刷新索引')
    expect(html).not.toContain('扩展库暂无条目')
  })

  it('索引为空时显示扩展库暂无条目；全部已安装时仍展示全部条目并计数不变', async () => {
    const emptyHtml = await renderComponent({
      initialTab: 'browse',
      catalog: [],
      catalogLoaded: true
    })
    expect(emptyHtml).toContain('扩展库暂无条目')
    expect(emptyHtml).not.toContain('暂无可浏览的插件')

    const allInstalledHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', name: '索引里的任务栏控制', version: '1.0.0' })],
      catalogLoaded: true,
      initialTab: 'browse'
    })
    expect(allInstalledHtml).not.toContain('扩展库暂无条目')
    expect(allInstalledHtml).toContain('扩展库 (1)')
    expect(allInstalledHtml).toContain('索引里的任务栏控制')
    const card = extensionCardHtml(allInstalledHtml, 'wugesture.taskbar-control')
    expect(card).toContain('data-extension-library-state="installed"')
    expect(card).toContain('已安装')
    expect(card).not.toContain('data-extension-install')
  })
})

describe('ExtensionsSettings 已安装扩展详情', () => {
  it('以弹窗展示详情内容与目录路径点击，列表页保持在背后', async () => {
    const extension = createExtension()
    const directory = 'C:/extensions'
    const html = await renderComponent({
      extensions: [extension],
      extensionsLoaded: true,
      extensionsDirectory: directory,
      catalog: [createCatalogEntry({ id: extension.id, homepage: 'https://example.com/taskbar' })],
      catalogLoaded: true,
      initialSelectedId: extension.id
    })

    // 详情在 BaseDialog 弹窗内展示，列表页（含标签页）仍保留在背后。
    expect(html).toContain('role="dialog"')
    expect(html).toContain('aria-modal="true"')
    expect(html).toContain('id="extension-detail-title"')
    expect(html).toContain('扩展详情')
    expect(html).toContain('aria-label="关闭"')
    expect(html).toContain('data-extension-detail-view="installed"')
    expect(html).toContain('data-extension-tab="installed"')
    expect(html).not.toContain('data-extension-back')
    expect(html).not.toContain('打开扩展目录')
    expect(html).toContain('任务栏控制')
    expect(html).toContain('v1.0.0')
    expect(html).toContain('已安装')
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
    expect(html).toContain('data-extension-uninstall')

    // 扩展未提供 directory 时，详情展示由扩展根目录 + 扩展 id 拼接出的自身目录。
    const detailDirectory = `${directory}\\${extension.id}`
    const detailPathButton = buttonTagWithAttr(html, 'data-extension-detail-open-folder')
    expect(detailPathButton).not.toBe('')
    expect(detailPathButton).toContain(`title="${detailDirectory}"`)
    expect(detailPathButton).toContain('data-extension-open-folder')
    expect(html).not.toContain('data-extension-install')

    // 默认不打开卸载确认弹窗
    expect(html).not.toContain('确认卸载')
    expect(/data-extension-uninstall-confirm(?![-\w])/.test(html)).toBe(false)
  })

  it('详情展示扩展自己的目录（优先 directory），没有自身目录时由根目录与 id 拼接', async () => {
    const ownDirectory = 'C:\\custom\\extensions\\wugesture.taskbar-control'
    const html = await renderComponent({
      extensions: [createExtension({ directory: ownDirectory })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:\\extensions',
      initialSelectedId: 'wugesture.taskbar-control'
    })

    const detailPathButton = buttonTagWithAttr(html, 'data-extension-detail-open-folder')
    expect(detailPathButton).toContain(`title="${ownDirectory}"`)
    expect(html).toContain(ownDirectory)
    // 工具栏仍展示整体扩展目录，不被扩展自身目录替换。
    const toolbarPathButton = buttonTagsByLabel(html, 'C:\\extensions').find(tag =>
      tag.includes('data-extension-open-folder')
    )
    expect(toolbarPathButton).toBeDefined()
    expect(toolbarPathButton).not.toContain('data-extension-detail-open-folder')

    const fallbackHtml = await renderComponent({
      extensions: [createExtension({ directory: '' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:\\extensions\\',
      initialSelectedId: 'wugesture.taskbar-control'
    })
    expect(buttonTagWithAttr(fallbackHtml, 'data-extension-detail-open-folder')).toContain(
      'title="C:\\extensions\\wugesture.taskbar-control"'
    )
  })

  it('已安装详情可更新时在卸载按钮前显示「可更新」徽标与更新按钮，更新中禁用', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control'
    })

    expect(statusBadgeText(html)).toBe('可更新')
    expect(html).toContain('extension-card__status--update')
    const updateButton = buttonTagWithAttr(html, 'data-extension-update')
    expect(updateButton).not.toBe('')
    expect(updateButton).not.toContain('disabled')
    expect(html).toContain('data-extension-uninstall')
    expect(html.indexOf('data-extension-update')).toBeLessThan(html.indexOf('data-extension-uninstall'))

    const pendingHtml = await renderComponent({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control',
      pendingOperation: { extensionId: 'wugesture.taskbar-control', operation: 'update' }
    })
    expect(pendingHtml).toContain('更新中…')
    expect(buttonTagWithAttr(pendingHtml, 'data-extension-update')).toContain('disabled')
  })

  it('已安装详情不可更新时不显示更新按钮', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ version: '2.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control'
    })

    expect(statusBadgeText(html)).toBe('已安装')
    expect(html).not.toContain('data-extension-update')
    expect(html).toContain('data-extension-uninstall')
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

  it('卸载确认使用 ConfirmDialog 展示删除目录且不可恢复的提示，并提供确认卸载与取消', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'wugesture.taskbar-control',
      initialUninstallConfirm: true
    })

    expect(/data-extension-uninstall-confirm(?![-\w])/.test(html)).toBe(true)
    expect(html).toContain('卸载扩展')
    expect(html).toContain('无法恢复')
    expect(html).toContain('wugesture.taskbar-control')
    expect(html).toContain('确认卸载')
    expect(html).toContain('取消')
    // 旧的页内 role="alertdialog" 确认区已移除，改为复用 ConfirmDialog。
    expect(html).not.toContain('role="alertdialog"')

    const confirmButtons = buttonTagsByLabel(html, '确认卸载')
    expect(confirmButtons).toHaveLength(1)
    expect(confirmButtons[0]).not.toContain('disabled')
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

    const pendingButtons = buttonTagsByLabel(html, '卸载中…')
    expect(pendingButtons.length).toBeGreaterThanOrEqual(2)
    expect(pendingButtons.every(tag => tag.includes('disabled'))).toBe(true)
    expect(buttonTagWithAttr(html, 'data-extension-uninstall')).toContain('disabled')
  })

  it('选中 id 不在已安装与索引中时不打开详情弹窗', async () => {
    const html = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      initialSelectedId: 'missing.ext'
    })

    expect(html).not.toContain('data-extension-detail-view')
    expect(html).not.toContain('role="dialog"')
    expect(html).toContain('data-extension-tab="installed"')
    expect(html).toContain('data-extension-list="installed"')
  })
})

describe('ExtensionsSettings 扩展库条目详情', () => {
  it('以弹窗展示条目完整信息与安装按钮，不出现卸载按钮', async () => {
    const entry = createCatalogEntry()
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [entry],
      catalogLoaded: true,
      initialTab: 'browse',
      initialSelectedId: entry.id
    })

    expect(html).toContain('role="dialog"')
    expect(html).toContain('data-extension-detail-view="catalog"')
    expect(html).toContain('data-extension-tab="browse"')
    expect(html).not.toContain('data-extension-back')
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

  it('同 id 条目已安装时以已安装详情为准，扩展库不出现可点击的安装按钮', async () => {
    const extension = createExtension()
    const html = await renderComponent({
      extensions: [extension],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: extension.id })],
      catalogLoaded: true,
      initialTab: 'browse',
      initialSelectedId: extension.id
    })

    expect(html).toContain('data-extension-tab="browse"')
    expect(html).toContain('data-extension-detail-view="installed"')
    expect(html).toContain('data-extension-uninstall')
    expect(html).not.toContain('data-extension-install')
  })

  it('从扩展库打开同 id 已安装且可更新条目时，详情弹窗仍显示「可更新」徽标与更新按钮（列表行内不显示徽标）', async () => {
    const extension = createExtension({ version: '1.1.2' })
    const html = await renderComponent({
      extensions: [extension],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: extension.id, version: '1.1.3' })],
      catalogLoaded: true,
      initialTab: 'browse',
      initialSelectedId: extension.id
    })

    expect(html).toContain('data-extension-detail-view="installed"')
    expect(statusBadgeText(html)).toBe('可更新')
    expect(html).toContain('extension-card__status--update')
    expect(buttonTagWithAttr(html, 'data-extension-update')).not.toBe('')
    expect(html).toContain('data-extension-uninstall')
    // 详情弹窗中的版本保持原样，列表行内则显示版本变化且不展示徽标。
    expect(html).toContain('v1.1.2')
    expect(html.match(/v1\.1\.2 -&gt; v1\.1\.3/g)).toHaveLength(1)
    const card = extensionCardHtml(html, extension.id)
    expect(card).toContain('v1.1.2 -&gt; v1.1.3')
    expect(card).not.toContain('data-extension-library-badge')
    expect(card).not.toContain('可更新')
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

  it('重载结果不渲染页内横幅，只由全局提示弹窗展示', async () => {
    const successHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      operationResult: {
        extensionId: '',
        operation: 'reload',
        success: true,
        error: null,
        changed: true,
        message: '扩展已重载。'
      }
    })

    expect(successHtml).not.toContain('data-extension-operation-result')
    expect(successHtml).not.toContain('扩展已重载。')

    const failureHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      operationResult: {
        extensionId: '',
        operation: 'reload',
        success: false,
        error: '重载扩展失败：目录不可读',
        changed: false,
        message: '重载扩展失败：目录不可读'
      }
    })

    expect(failureHtml).not.toContain('data-extension-operation-result')
    expect(failureHtml).not.toContain('重载扩展失败：目录不可读')
  })
})

describe('ExtensionsSettings 交互事件与可更新徽标样式', () => {
  it('可更新徽标使用 tertiary 语义色，与已安装绿色徽标区分', () => {
    const updateBlocks = extensionsSettingsSource.match(/&--update\s*\{[^}]*\}/g) ?? []
    expect(updateBlocks.length).toBeGreaterThanOrEqual(2)
    for (const block of updateBlocks) {
      expect(block).toContain('var(--md-sys-color-tertiary-container)')
      expect(block).toContain('var(--md-sys-color-on-tertiary-container)')
    }
  })

  it('更新按钮与详情目录在模板中绑定到对应处理函数', () => {
    expect(extensionsSettingsSource).toContain('@click="requestUpdate(detailExtension.id)"')
    expect(extensionsSettingsSource).toContain('@click.stop="rowActions.updateClick($event, extension.id)"')
    expect(extensionsSettingsSource).toContain('@click.stop="rowActions.updateClick($event, entry.id)"')
    expect(extensionsSettingsSource).toContain('@click="requestUpdate(detailCatalogEntry.id)"')
    expect(extensionsSettingsSource).toContain('@click="openDetailFolder"')
  })

  it('行内更新处理函数阻止冒泡并只触发 update 事件，携带扩展 id', async () => {
    const { bindings, emit } = await captureSetupBindings({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true
    })

    const stopPropagation = vi.fn()
    bindings.rowActions.updateClick({ stopPropagation }, 'wugesture.taskbar-control')
    expect(stopPropagation).toHaveBeenCalledTimes(1)
    expect(emit).toHaveBeenCalledTimes(1)
    expect(emit).toHaveBeenCalledWith('update', 'wugesture.taskbar-control')
  })

  it('直接请求更新 emit update；已有操作进行中时不触发', async () => {
    const idle = await captureSetupBindings({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true
    })
    idle.bindings.requestUpdate(' wugesture.taskbar-control ')
    expect(idle.emit).toHaveBeenCalledTimes(1)
    expect(idle.emit).toHaveBeenCalledWith('update', 'wugesture.taskbar-control')

    const pending = await captureSetupBindings({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true,
      pendingOperation: { extensionId: 'wugesture.taskbar-control', operation: 'update' }
    })
    pending.bindings.requestUpdate('wugesture.taskbar-control')
    expect(pending.emit).not.toHaveBeenCalled()
  })

  it('详情目录为扩展自身目录，点击 emit open-folder 带 extensionId；工具栏 emit open-folder 不带参数', async () => {
    const extension = createExtension({ id: 'wugesture.taskbar-control', directory: 'C:\\custom\\ext.dir' })
    const { bindings, emit } = await captureSetupBindings({
      extensions: [extension],
      extensionsLoaded: true,
      extensionsDirectory: 'C:\\extensions',
      initialSelectedId: extension.id
    })

    expect(bindings.detailDirectory.value).toBe('C:\\custom\\ext.dir')
    bindings.openDetailFolder()
    expect(emit).toHaveBeenCalledTimes(1)
    expect(emit).toHaveBeenLastCalledWith('open-folder', extension.id)

    bindings.toolbarActions.openFolder()
    expect(emit).toHaveBeenCalledTimes(2)
    expect(emit).toHaveBeenLastCalledWith('open-folder')
  })

  it('详情目录在扩展缺少自身目录时回退为扩展根目录与 id 拼接，点击仍携带 extensionId', async () => {
    const extension = createExtension({ id: 'wugesture.taskbar-control', directory: '' })
    const { bindings, emit } = await captureSetupBindings({
      extensions: [extension],
      extensionsLoaded: true,
      extensionsDirectory: 'C:\\extensions\\',
      initialSelectedId: extension.id
    })

    expect(bindings.detailDirectory.value).toBe('C:\\extensions\\wugesture.taskbar-control')
    bindings.openDetailFolder()
    expect(emit).toHaveBeenCalledWith('open-folder', extension.id)
  })
})
