import { vi } from 'vitest'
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

export const extensionsSettingsSource = [
  extensionsSettingsRootSource,
  extensionDetailDialogSource,
  installedExtensionsListSource,
  extensionLibraryListSource,
  extensionCardStylesSource
].join('\n')

export interface ExtensionsSettingsFixtureProps {
  draft?: { extensions: { hideTaskbarOnLaunch: boolean } }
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

export function renderComponent(props: ExtensionsSettingsFixtureProps = {}): Promise<string> {
  const component = ExtensionsSettings as unknown as Component
  return renderToString(createSSRApp({ render: () => h(component, props) }))
}

export function extensionCardHtml(html: string, extensionId: string): string {
  const marker = `data-extension-id="${extensionId}"`
  const start = html.indexOf(marker)
  if (start < 0) {
    return ''
  }

  const next = html.indexOf('data-extension-id="', start + marker.length)
  return html.slice(start, next >= 0 ? next : undefined)
}

export function buttonTagWithAttr(scope: string, attr: string): string {
  const escaped = attr.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  const pattern = new RegExp(`<button[^>]*\\s${escaped}(?=[\\s=>])[^>]*>`)
  return scope.match(pattern)?.[0] ?? ''
}

export function buttonTagsByLabel(html: string, label: string): string[] {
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

export function detailExecuteButtonTag(html: string, actionId: string): string {
  const actionPattern = new RegExp(
    `data-extension-action="${actionId}"[\\s\\S]*?(<button[^>]*data-extension-execute[^>]*>)`
  )
  return html.match(actionPattern)?.[1] ?? ''
}

export function statusBadgeText(scope: string): string {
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
  handleHideTaskbarOnLaunchChange: () => void
}

export async function captureSetupBindings(props: ExtensionsSettingsFixtureProps = {}) {
  const emit = vi.fn()
  const captured: { value: ExtensionsSettingsSetupBindings | null } = { value: null }
  const component = ExtensionsSettings as unknown as Component & {
    setup: (props: Record<string, unknown>, context: Record<string, unknown>) => unknown
  }
  const wrapper = defineComponent({
    setup() {
      captured.value = component.setup(
        {
          draft: { extensions: { hideTaskbarOnLaunch: false } },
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

export function installSsrDocumentStubs() {
  vi.stubGlobal('document', {
    activeElement: null,
    body: null,
    documentElement: null,
    addEventListener: () => {},
    removeEventListener: () => {}
  })
  vi.stubGlobal('HTMLElement', class {})
}

export function resetSsrDocumentStubs() {
  vi.unstubAllGlobals()
}
