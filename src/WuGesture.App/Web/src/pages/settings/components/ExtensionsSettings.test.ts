import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import {
  buttonTagWithAttr,
  buttonTagsByLabel,
  extensionCardHtml,
  installSsrDocumentStubs,
  renderComponent,
  resetSsrDocumentStubs,
  statusBadgeText
} from './ExtensionsSettings.testSupport'

beforeEach(installSsrDocumentStubs)
afterEach(resetSsrDocumentStubs)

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
