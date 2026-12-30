import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import LevelOsdSettings from './LevelOsdSettings.vue'
import GestureHintSettings from './GestureHintSettings.vue'
import GestureSensitivitySettings from './GestureSensitivitySettings.vue'
import MouseTrailSettings from './MouseTrailSettings.vue'
import OverlayOffsetControls from './OverlayOffsetControls.vue'
import SidebarSettings from './SidebarSettings.vue'
import { createDefaultUiSettings } from '@/utils/normalizers'
import { resolveEffectiveLevelOsdCard } from '@/utils/overlayAppearance'
import {
  buildGestureHintPreviewStyle,
  buildLevelOsdPreviewStyle,
  resolveOverlayPreviewPalette
} from '@/utils/overlayPreview'

function renderComponent(component: Component, props: Record<string, unknown>): Promise<string> {
  return renderToString(createSSRApp({ render: () => h(component, props) }))
}

function createSettingsProps(draft = createDefaultUiSettings()) {
  const palette = resolveOverlayPreviewPalette(draft.appearance, { dark: false })
  return {
    draft,
    volumePreviewStyle: buildLevelOsdPreviewStyle(draft.levelOsd.volume, {
      uiStyle: draft.appearance.uiStyle,
      palette,
      kind: 'volume'
    }),
    brightnessPreviewStyle: buildLevelOsdPreviewStyle(
      resolveEffectiveLevelOsdCard(
        draft.levelOsd.volume,
        draft.levelOsd.brightness,
        'brightness',
        draft.levelOsd.shareConfig
      ),
      {
        uiStyle: draft.appearance.uiStyle,
        palette,
        kind: 'brightness'
      }
    ),
    hintPreviewStyle: buildGestureHintPreviewStyle(draft.gestureHint, {
      uiStyle: draft.appearance.uiStyle,
      palette
    }),
    positioningTarget: ''
  }
}

describe('设置页外观入口精简', () => {
  it('音量&亮度提示设置页保留启用/双预览/定位与「自定义外观…」入口，移除外观主题与测试按钮', async () => {
    const props = createSettingsProps()
    const html = await renderComponent(LevelOsdSettings as unknown as Component, {
      draft: props.draft,
      volumePreviewStyle: props.volumePreviewStyle,
      brightnessPreviewStyle: props.brightnessPreviewStyle,
      positioningTarget: props.positioningTarget
    })

    // 保留的核心项与双预览、定位。
    expect(html).toContain('显示音量/亮度提示')
    expect(html).toContain('亮度跟随音量配置')
    expect(html).toContain('data-level-osd-share-config')
    expect(html).toContain(
      '开启后亮度提示沿用音量的外观、时长与屏幕位置，仅保留亮度自身的强调色；关闭后恢复亮度独立配置。'
    )
    expect(html).toContain('共享音量提示的位置')
    expect(html).toContain('自定义外观…')
    expect(html).toContain('音量提示位置')
    expect(html).toContain('亮度提示位置')
    expect(html).toContain('在屏幕中定位')
    expect(html).toContain('居中重置')
    expect(html).toContain('data-osd-preview-kind="volume"')
    expect(html).toContain('data-osd-preview-kind="brightness"')
    expect(html).toContain('72%')
    expect(html).toContain('62%')

    // 已移除：外层外观主题、设置页测试按钮，以及收进编辑器的参数。
    expect(html).not.toContain('外观主题')
    expect(html).not.toContain('custom-select')
    expect(html).not.toContain('测试音量提示')
    expect(html).not.toContain('测试亮度提示')
    expect(html).not.toContain('背景颜色')
    expect(html).not.toContain('背景透明度')
    expect(html).not.toContain('显示时长')
    expect(html).not.toContain('淡出时长')
    expect(html).not.toContain('自动尺寸')
    expect(html).not.toContain('>圆角 <small')
  })

  it('亮度共享开启时预览沿用音量外观与强调色分离，关闭后恢复亮度独立配置与位置控件', async () => {
    const sharedDraft = createDefaultUiSettings()
    sharedDraft.levelOsd.volume.appearanceTheme = 'classic'
    sharedDraft.levelOsd.brightness.appearanceTheme = 'expressive'
    sharedDraft.levelOsd.volume.backgroundColor = '#112233'
    sharedDraft.levelOsd.volume.backgroundOpacity = 100
    sharedDraft.levelOsd.brightness.backgroundColor = '#445566'
    sharedDraft.levelOsd.brightness.backgroundOpacity = 100
    const shared = createSettingsProps(sharedDraft)
    const sharedHtml = await renderComponent(LevelOsdSettings as unknown as Component, {
      draft: shared.draft,
      volumePreviewStyle: shared.volumePreviewStyle,
      brightnessPreviewStyle: shared.brightnessPreviewStyle,
      positioningTarget: ''
    })

    expect(shared.brightnessPreviewStyle['--osd-background']).toBe(shared.volumePreviewStyle['--osd-background'])
    expect(shared.brightnessPreviewStyle['--osd-accent']).toBe('#FFC828')
    expect(sharedHtml).toContain('亮度沿用音量配置（仅保留亮度强调色）')
    expect(sharedHtml).toContain('is-disabled')
    expect(sharedHtml).toContain('亮度提示跟随音量配置，共享音量提示的位置')
    expect(sharedHtml).toMatch(/disabled/)
    expect(sharedHtml).toContain('rgba(100, 100, 111, 0.2)')

    const independentDraft = createDefaultUiSettings()
    independentDraft.levelOsd.shareConfig = false
    independentDraft.levelOsd.volume.appearanceTheme = 'classic'
    independentDraft.levelOsd.brightness.appearanceTheme = 'classic'
    independentDraft.levelOsd.volume.backgroundColor = '#112233'
    independentDraft.levelOsd.volume.backgroundOpacity = 100
    independentDraft.levelOsd.brightness.backgroundColor = '#445566'
    independentDraft.levelOsd.brightness.backgroundOpacity = 100
    const independent = createSettingsProps(independentDraft)
    const independentHtml = await renderComponent(LevelOsdSettings as unknown as Component, {
      draft: independent.draft,
      volumePreviewStyle: independent.volumePreviewStyle,
      brightnessPreviewStyle: independent.brightnessPreviewStyle,
      positioningTarget: ''
    })

    expect(independent.brightnessPreviewStyle['--osd-background']).not.toBe(
      independent.volumePreviewStyle['--osd-background']
    )
    expect(independent.brightnessPreviewStyle['--osd-accent']).toBe('#FFC828')
    expect(independentHtml).not.toContain('共享音量提示的位置')
    expect(independentHtml).not.toContain('is-disabled')
  })

  it('手势提示设置页保留启用/预览/定位与「自定义外观…」入口，移除外观主题与内容参数', async () => {
    const props = createSettingsProps()
    const html = await renderComponent(GestureHintSettings as unknown as Component, {
      draft: props.draft,
      previewStyle: props.hintPreviewStyle,
      positioningTarget: props.positioningTarget
    })

    expect(html).toContain('显示触发提示')
    expect(html).toContain('启用彩蛋')
    expect(html).toContain('彩蛋音效')
    // 彩蛋开关刻意不配说明文字，保持彩蛋神秘感；只有「显示触发提示」保留说明。
    expect(html).not.toContain('未匹配手势方向超过 20 个')
    expect(html).not.toContain('关闭后仍显示方向箭头，不播放语音')
    expect(html).not.toContain('彩蛋语句')
    expect(html.match(/toggle-checkbox__note/g)).toHaveLength(1)
    expect(html).toContain('自定义外观…')
    expect(html).toContain('手势提示位置')
    expect(html).toContain('在屏幕中定位')
    expect(html).toContain('居中重置')
    expect(html).toContain('触发的规则')
    expect(html).toContain('--hint-padding-x')

    expect(html).not.toContain('外观主题')
    expect(html).not.toContain('custom-select')
    expect(html).not.toContain('>显示手势路径</span>')
    expect(html).not.toContain('字体颜色')
    expect(html).not.toContain('背景透明度')
    expect(html).not.toContain('显示时长')
    expect(html).not.toContain('淡出时长')
    expect(html).not.toContain('字体大小')
    expect(html).not.toContain('自动适应内容宽度')
    expect(html).not.toContain('>圆角 <small')
  })

  it('设置页双预览与手势提示预览使用新尺寸默认值（autoWidth=true、heightPercent=100、手势提示高度 2–25 映射）', async () => {
    const props = createSettingsProps()

    // 默认 classic 造型：宽 260、高 120 × 100% → 预览 223.6×103.2px。
    expect(props.volumePreviewStyle['--osd-width']).toBe('223.6px')
    expect(props.volumePreviewStyle['--osd-height']).toBe('103.2px')
    expect(props.brightnessPreviewStyle['--osd-height']).toBe('103.2px')
    // 手势提示默认 5%（2–25 区间）映射到可见预览高度 51.3px。
    expect(props.hintPreviewStyle['--hint-min-height']).toBe('51.3px')
    expect(props.hintPreviewStyle.width).toBe('fit-content')

    const osdHtml = await renderComponent(LevelOsdSettings as unknown as Component, {
      draft: props.draft,
      volumePreviewStyle: props.volumePreviewStyle,
      brightnessPreviewStyle: props.brightnessPreviewStyle,
      positioningTarget: ''
    })
    expect(osdHtml).toContain('--osd-height:103.2px')

    const hintHtml = await renderComponent(GestureHintSettings as unknown as Component, {
      draft: props.draft,
      previewStyle: props.hintPreviewStyle,
      positioningTarget: ''
    })
    expect(hintHtml).toContain('--hint-min-height:51.3px')
  })

  it('设置页各滑杆传入默认值并渲染默认位置标记，标记位于区间内部比例位置', async () => {
    const draft = createDefaultUiSettings()

    const sensitivityHtml = await renderComponent(GestureSensitivitySettings as unknown as Component, { draft })
    expect(sensitivityHtml).toContain('data-range-default')
    expect(sensitivityHtml).toContain('data-range-default-progress="55%"')
    expect(sensitivityHtml).toMatch(/left:\s*55%/)
    expect(sensitivityHtml).toContain('鼠标指针')
    expect(sensitivityHtml).toContain('识别')

    const trailHtml = await renderComponent(MouseTrailSettings as unknown as Component, {
      draft,
      previewStyle: {}
    })
    expect(trailHtml.match(/data-range-default-progress/g)).toHaveLength(4)
    expect(trailHtml).toContain('data-range-default-progress="74%"')
    expect(trailHtml).toContain('data-range-default-progress="100%"')
    expect(trailHtml).toContain('data-range-default-marker')

    const sidebarHtml = await renderComponent(SidebarSettings as unknown as Component, { draft })
    expect(sidebarHtml).toContain('data-range-default-progress="26.32%"')

    const offsetHtml = await renderComponent(OverlayOffsetControls as unknown as Component, {
      title: '音量提示位置',
      offsetX: 400,
      offsetY: -400
    })
    const offsetProgresses = offsetHtml.match(/data-range-default-progress="[^"]+"/g) ?? []
    expect(offsetProgresses).toHaveLength(2)
    expect(offsetProgresses).toEqual(['data-range-default-progress="50%"', 'data-range-default-progress="50%"'])
  })
})
