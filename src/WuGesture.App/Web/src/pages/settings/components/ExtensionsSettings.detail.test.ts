import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import {
  buttonTagWithAttr,
  buttonTagsByLabel,
  detailExecuteButtonTag,
  installSsrDocumentStubs,
  renderComponent,
  resetSsrDocumentStubs,
  statusBadgeText
} from './ExtensionsSettings.testSupport'

beforeEach(installSsrDocumentStubs)
afterEach(resetSsrDocumentStubs)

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
