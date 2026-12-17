import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import LevelOsdSettings from './LevelOsdSettings.vue'
import GestureHintSettings from './GestureHintSettings.vue'
import { createDefaultUiSettings } from '@/utils/gestureEditorNormalizers'
import {
  buildGestureHintPreviewStyle,
  buildLevelOsdPreviewStyle,
  resolveOverlayPreviewPalette
} from '@/utils/overlayPreview'

function renderComponent(component: Component, props: Record<string, unknown>): Promise<string> {
  return renderToString(createSSRApp({ render: () => h(component, props) }))
}

function createSettingsProps() {
  const draft = createDefaultUiSettings()
  const palette = resolveOverlayPreviewPalette(draft.appearance, { dark: false })
  return {
    draft,
    volumePreviewStyle: buildLevelOsdPreviewStyle(draft.levelOsd.volume, {
      uiStyle: draft.appearance.uiStyle,
      palette,
      kind: 'volume'
    }),
    brightnessPreviewStyle: buildLevelOsdPreviewStyle(draft.levelOsd.brightness, {
      uiStyle: draft.appearance.uiStyle,
      palette,
      kind: 'brightness'
    }),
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

  it('手势提示设置页保留启用/预览/定位与「自定义外观…」入口，移除外观主题与内容参数', async () => {
    const props = createSettingsProps()
    const html = await renderComponent(GestureHintSettings as unknown as Component, {
      draft: props.draft,
      previewStyle: props.hintPreviewStyle,
      positioningTarget: props.positioningTarget
    })

    expect(html).toContain('显示触发提示')
    expect(html).toContain('启用彩蛋')
    expect(html).toContain('未匹配手势方向超过 20 个时随机显示彩蛋语句并播放语音')
    expect(html).toContain('关闭后仍显示方向箭头，不播放语音')
    expect(html).toContain('自定义外观…')
    expect(html).toContain('手势提示位置')
    expect(html).toContain('在屏幕中定位')
    expect(html).toContain('居中重置')
    expect(html).toContain('触发的规则')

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
})
