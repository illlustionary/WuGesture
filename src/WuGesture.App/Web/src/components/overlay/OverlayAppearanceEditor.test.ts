import { beforeEach, describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import editorSource from 'virtual:raw-source?path=./src/components/overlay/OverlayAppearanceEditor.vue&raw'
import OverlayAppearanceEditor from './OverlayAppearanceEditor.vue'
import { editorState } from '@/gestureEditor/context/editorState'
import { createDefaultUiSettings } from '@/utils/normalizers'

function resetEditorState() {
  editorState.uiSettings = createDefaultUiSettings()
  editorState.overlayAppearanceEditorOpen = false
  editorState.overlayAppearanceEditorTarget = 'volume'
}

async function renderEditor(props: { open?: boolean; initialTarget?: string } = {}): Promise<string> {
  const component = OverlayAppearanceEditor as unknown as Component
  return renderToString(
    createSSRApp({
      render: () => h(component, { open: true, initialTarget: 'volume', ...props })
    })
  )
}

describe('OverlayAppearanceEditor', () => {
  beforeEach(resetEditorState)

  it('关闭时不渲染覆盖层', async () => {
    const html = await renderEditor({ open: false })
    expect(html).not.toContain('data-overlay-editor')
    expect(html).not.toContain('自定义外观')
  })

  it('以音量提示为初始对象渲染三对象切换、预览、参数卡、当前项重置与底部测试按钮（取消/保存已移除）', async () => {
    const html = await renderEditor({ initialTarget: 'volume' })

    expect(html).toContain('role="dialog"')
    expect(html).toContain('aria-modal="true"')
    expect(html).toContain('自定义外观')
    expect(html).toContain('data-editor-target="volume"')
    expect(html).toContain('data-editor-target="brightness"')
    expect(html).toContain('data-editor-target="gestureHint"')
    expect(html).toContain('aria-pressed="true"')

    // 预览只渲染当前对象（音量提示）的卡片。
    expect(html).toContain('data-overlay-editor-preview')
    expect(html).toContain('data-osd-preview-kind="volume"')
    expect(html).not.toContain('data-osd-preview-kind="brightness"')
    expect(html).toContain('72%')
    // OSD 造型选项包含全部六种（含极简分段与环形进度）。
    expect(html).toContain('data-style-option="segmented"')
    expect(html).toContain('data-style-option="ring"')

    // 三组参数卡；自动尺寸开关已移除，改为当前项「重置」按钮；缩放范围 25–400。
    expect(html).toContain('data-overlay-editor-group="layout"')
    expect(html).toContain('data-overlay-editor-group="colors"')
    expect(html).toContain('data-overlay-editor-group="content"')
    expect(html).toContain('修改后自动保存')
    expect(html).toContain('data-editor-reset')
    expect(html).toContain('data-range-default')
    expect(html).toContain('data-range-default-marker')
    expect(html).toContain('跟随造型预设')
    expect(html).toContain('max="210"')
    expect(html).toContain('> 重置 <!--')
    expect(html).not.toContain('>自动尺寸</span>')
    expect(html).not.toContain('恢复默认')
    expect(html).toContain('行间距')
    expect(html).toContain('24 DIP')
    expect(html).toContain('data-editor-auto-width')
    expect(html).toContain('data-editor-auto-height')
    expect(html).toContain('自适应宽度')
    expect(html).toContain('自适应高度')
    expect(html).toContain('自适应（预设 260 px）')
    expect(html).toContain('预设高度 120 px × 100% = 实际 120 px（默认 100%）')
    expect(html).toContain('data-osd-width-range="auto"')
    expect(html).toContain('data-osd-height-percent-range')
    expect(html).toContain('min="50"')
    expect(html).toContain('max="200"')
    expect(html).not.toContain('含宽高恢复自动尺寸')
    expect(html).not.toContain('自动尺寸')
    expect(html).toContain('文字大小')
    expect(html).toContain('图标大小')
    expect(html).toContain('min="25"')
    expect(html).toContain('max="400"')
    expect(html).toContain('100%（25–400%，渲染上限 150%）')
    expect(html).toContain('显示时长')
    expect(html).toContain('300 ms（默认 300 ms）')
    expect(html).toContain('max="5000"')
    expect(html).toContain('淡出时长')

    // 编辑器内不包含留在设置页的定位控件。
    expect(html).not.toContain('在屏幕中定位')

    // 底部操作：保留三个测试按钮，取消/保存改为修改后自动保存；不再有全局恢复默认。
    expect(html).toContain('data-editor-test-volume')
    expect(html).toContain('data-editor-test-brightness')
    expect(html).toContain('data-editor-test-gesture-hint')
    expect(html).toContain('测试音量提示')
    expect(html).toContain('测试亮度提示')
    expect(html).toContain('测试手势提示')
    expect(html).not.toContain('data-editor-cancel')
    expect(html).not.toContain('data-editor-save')
    expect(html).not.toContain('>取消')
    expect(html).not.toContain('app-button--danger')
  })

  it('OSD 宽度/高度滑杆与自适应按钮各自独立：预设宽度、默认高度百分比与默认标记', async () => {
    const html = await renderEditor({ initialTarget: 'volume' })

    // 宽度滑杆 120–480、步进 10，默认 210；高度滑杆 50–200%，默认 100%。
    expect(html).toContain('min="120"')
    expect(html).toContain('max="480"')
    expect(html).toContain('step="10"')
    expect(html).toContain('data-range-default-progress="25%"')
    expect(html).toContain('data-range-default-progress="33.33%"')
    expect(html).toContain('aria-pressed="true"')
    expect(html).toMatch(/data-editor-auto-width[\s\S]*?自适应宽度/)
    expect(html).toMatch(/data-editor-auto-height[\s\S]*?自适应高度/)
    // 旧的像素高度滑杆已移除，高度以百分比与预设高度换算显示。
    expect(html).not.toContain('data-osd-height-range')
    expect(html).toContain('预设高度')
    expect(html).toContain('实际 120 px')
  })

  it('亮度提示初始对象展示独立预览与默认黄色强调色', async () => {
    const html = await renderEditor({ initialTarget: 'brightness' })

    expect(html).toContain('data-osd-preview-kind="brightness"')
    expect(html).not.toContain('data-osd-preview-kind="volume"')
    expect(html).toContain('62%')
    expect(html).toContain('亮度提示')
  })

  it('共享配置开启时亮度编辑页锁定并显示提示，预览沿用音量外观但保留亮度黄色强调色', async () => {
    editorState.uiSettings.levelOsd.volume.appearanceTheme = 'classic'
    editorState.uiSettings.levelOsd.volume.backgroundColor = '#112233'
    const html = await renderEditor({ initialTarget: 'brightness' })

    expect(html).toContain('data-osd-preview-kind="brightness"')
    expect(html).toContain('--osd-background:rgba(17, 34, 51, 0.88)')
    expect(html).toContain('--osd-accent:#FFC828')
    expect(html).toContain('data-editor-lock-note')
    expect(html).toContain('亮度提示当前跟随音量配置，参数已锁定')
    expect(html).toContain('亮度提示沿用音量配置，外观与位置随音量同步')
    expect(html).toContain('inert')
    expect(html).toContain('is-locked overlay-appearance-editor__controls')
  })

  it('手势提示初始对象展示手势提示预览与内容参数，宽度开关改为左右内边距与圆角跟随开关', async () => {
    const html = await renderEditor({ initialTarget: 'gestureHint' })

    expect(html).toContain('触发的规则')
    expect(html).toContain('左右内边距')
    expect(html).toContain('跟随造型预设')
    expect(html).toContain('显示手势路径')
    expect(html).toContain('字体大小')
    expect(html).toContain('--hint-padding-x')
    expect(html).toContain('--hint-min-height')
    expect(html).toContain('--hint-radius')
    expect(html).toContain('min="2"')
    expect(html).toContain('max="25"')
    expect(html).toContain('max="64"')
    expect(html).toContain('max="80"')
    expect(html).toContain('data-range-default')
    expect(html).not.toContain('自动适应内容宽度')
    expect(html).not.toContain('宽度')
    expect(html).toContain('data-style-option="classic"')
    expect(html).toContain('data-style-option="expressive"')
    expect(html).toContain('data-style-option="fluent"')
    expect(html).toContain('data-style-option="minimal"')
    // 极简分段与环形进度仅用于音量/亮度 OSD，手势提示不显示这两个选项。
    expect(html).not.toContain('data-style-option="segmented"')
    expect(html).not.toContain('data-style-option="ring"')
    expect(html).not.toContain('行间距')
    expect(html).not.toContain('文字大小')
    expect(html).not.toContain('图标大小')
    expect(html).not.toContain('阴影偏移 X')
    expect(html).not.toContain('阴影模糊')
    expect(html).not.toContain('阴影扩散')
    expect(html).not.toContain('阴影不透明度')
    expect(html).not.toContain('阴影颜色')
    expect(html).not.toContain('隐藏图标')
    expect(html).not.toContain('隐藏文字')
  })

  it('行间距仅在音量/亮度提示解析为 classic 造型时显示，文字图标缩放在 OSD 各造型始终显示', async () => {
    editorState.uiSettings.levelOsd.volume.appearanceTheme = 'classic'
    const classicHtml = await renderEditor({ initialTarget: 'volume' })
    expect(classicHtml).toContain('行间距')
    expect(classicHtml).toContain('24 DIP')
    expect(classicHtml).toContain('文字大小')
    expect(classicHtml).toContain('阴影偏移 X')
    expect(classicHtml).toContain('阴影偏移 Y')
    expect(classicHtml).toContain('阴影扩散')
    expect(classicHtml).toContain('阴影不透明度')
    expect(classicHtml).toContain('0 关闭阴影')
    expect(classicHtml).not.toContain('颜色固定黑色')
    expect(classicHtml).toContain('阴影模糊')
    expect(classicHtml).toContain('0–64 DIP')
    expect(classicHtml).toContain('阴影颜色')
    expect(classicHtml).toContain('隐藏图标')
    expect(classicHtml).toContain('隐藏文字')
    expect(classicHtml).toContain('max="64"')

    resetEditorState()
    editorState.uiSettings.levelOsd.volume.appearanceTheme = 'follow'
    editorState.uiSettings.appearance.uiStyle = 'expressive'
    const expressiveHtml = await renderEditor({ initialTarget: 'volume' })
    expect(expressiveHtml).not.toContain('行间距')
    expect(expressiveHtml).toContain('文字大小')
    expect(expressiveHtml).toContain('图标大小')

    resetEditorState()
    editorState.uiSettings.levelOsd.volume.appearanceTheme = 'fluent'
    const fluentHtml = await renderEditor({ initialTarget: 'volume' })
    expect(fluentHtml).not.toContain('行间距')
    expect(fluentHtml).toContain('文字大小')

    resetEditorState()
    editorState.uiSettings.levelOsd.shareConfig = false
    editorState.uiSettings.levelOsd.brightness.appearanceTheme = 'minimal'
    const minimalHtml = await renderEditor({ initialTarget: 'brightness' })
    expect(minimalHtml).not.toContain('行间距')
    expect(minimalHtml).toContain('文字大小')

    resetEditorState()
    editorState.uiSettings.levelOsd.volume.appearanceTheme = 'segmented'
    const segmentedHtml = await renderEditor({ initialTarget: 'volume' })
    expect(segmentedHtml).toContain('osd-card--segmented')
    expect(segmentedHtml).not.toContain('行间距')
    expect(segmentedHtml).toContain('图标大小')
    expect(segmentedHtml).toContain('隐藏图标')
    expect(segmentedHtml).not.toContain('隐藏文字')
    expect(segmentedHtml).toContain('预设高度 144 px × 100% = 实际 144 px')

    resetEditorState()
    editorState.uiSettings.levelOsd.shareConfig = false
    editorState.uiSettings.levelOsd.brightness.appearanceTheme = 'ring'
    const ringHtml = await renderEditor({ initialTarget: 'brightness' })
    expect(ringHtml).toContain('osd-card--ring')
    expect(ringHtml).toContain('osd-ring__svg')
    expect(ringHtml).not.toContain('行间距')
    expect(ringHtml).toContain('预设高度 168 px × 100% = 实际 168 px')
  })

  it('按对象显示支持的颜色参数组：仅 follow 显示色板说明，其它造型含显式 Fluent 显示颜色输入', async () => {
    editorState.uiSettings.levelOsd.volume.appearanceTheme = 'classic'
    const classicHtml = await renderEditor({ initialTarget: 'volume' })
    expect(classicHtml).toContain('data-palette-colors="false"')
    expect(classicHtml).toContain('背景颜色')
    expect(classicHtml).toContain('强调色')
    expect(classicHtml).not.toContain('颜色随当前界面配色与浅/深色自动切换')

    resetEditorState()
    const followHtml = await renderEditor({ initialTarget: 'volume' })
    expect(followHtml).toContain('data-palette-colors="true"')
    expect(followHtml).not.toContain('背景颜色')
    expect(followHtml).toContain('跟随界面风格：颜色随当前界面配色与浅/深色自动切换')

    resetEditorState()
    editorState.uiSettings.levelOsd.volume.appearanceTheme = 'fluent'
    const fluentHtml = await renderEditor({ initialTarget: 'volume' })
    expect(fluentHtml).toContain('data-palette-colors="false"')
    expect(fluentHtml).toContain('背景颜色')
    expect(fluentHtml).toContain('强调色')
    expect(fluentHtml).not.toContain('Fluent 造型取用界面色板')

    resetEditorState()
    editorState.uiSettings.gestureHint.appearanceTheme = 'fluent'
    const fluentHintHtml = await renderEditor({ initialTarget: 'gestureHint' })
    expect(fluentHintHtml).toContain('data-palette-colors="false"')
    expect(fluentHintHtml).toContain('字体颜色')
    expect(fluentHintHtml).toContain('背景颜色')

    resetEditorState()
    editorState.uiSettings.gestureHint.appearanceTheme = 'minimal'
    const minimalHtml = await renderEditor({ initialTarget: 'gestureHint' })
    expect(minimalHtml).toContain('data-palette-colors="false"')
    expect(minimalHtml).toContain('字体颜色')
    expect(minimalHtml).not.toContain('>显示手势路径</span>')
    expect(minimalHtml).toContain('极简胶囊造型仅显示动作名称')
  })

  it('草稿自动保存文案与重置提示不再要求点击保存', () => {
    expect(editorSource).toContain('修改后自动保存')
    expect(editorSource).toContain('确认后立即应用并保存')
    expect(editorSource).not.toContain('点击保存后生效')
    expect(editorSource).not.toContain('data-editor-cancel')
    expect(editorSource).not.toContain('data-editor-save')
  })

  it('预览内容使用固定舞台尺寸，避免自动缩放抵消高度/字号变化', () => {
    expect(editorSource).toContain('width: 560px;')
    expect(editorSource).toContain('height: 360px;')
    expect(editorSource).toContain('height: 100%;')
    expect(editorSource).not.toContain('zoom:')
  })

  it('覆盖层层级压过侧栏与全局弹窗，窄屏断点压缩预览并单列参数卡', () => {
    expect(editorSource).toContain('z-index: 1000;')
    expect(editorSource).toContain('grid-template-columns: minmax(0, 2fr) minmax(0, 3fr);')
    expect(editorSource).toContain('@media (max-width: 960px)')
    expect(editorSource).toContain('grid-template-rows: auto minmax(0, 1fr);')
    expect(editorSource).toContain('grid-template-columns: minmax(0, 1fr);')
    expect(editorSource).toContain('height: 220px;')
    expect(editorSource).not.toContain('zoom:')
  })
})
