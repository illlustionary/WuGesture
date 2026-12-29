import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import previewSource from 'virtual:raw-source?path=./src/components/overlay/LevelOsdPreview.vue&raw'
import LevelOsdPreview from './LevelOsdPreview.vue'

async function renderPreview(props: Record<string, unknown>): Promise<string> {
  const component = LevelOsdPreview as unknown as Component
  return renderToString(
    createSSRApp({
      render: () =>
        h(component, {
          kind: 'volume',
          previewStyle: {},
          ...props
        })
    })
  )
}

describe('LevelOsdPreview 与宿主渲染对齐', () => {
  it('卡片阴影使用与宿主一致的多层外阴影变量，无内阴影、旧描边发光与文字阴影', () => {
    const boxShadowLines = previewSource.split('\n').filter(line => /box-shadow\s*:/.test(line))

    expect(boxShadowLines).toHaveLength(1)
    expect(boxShadowLines[0]).toContain('var(--osd-shadow, none)')
    expect(previewSource).not.toContain('inset 0')
    expect(previewSource).not.toContain('text-shadow')
    expect(previewSource).not.toContain('--md-sys-elevation-level2')
    expect(previewSource).not.toContain('stroke-width: 9;')
    expect(previewSource).toContain('stroke-width: var(--osd-ring-stroke, 9);')
  })

  it('Fluent 与极简分段不再叠加宿主没有的背景渐变，Fluent 进度条使用纯强调色', () => {
    expect(previewSource).not.toContain('linear-gradient(180deg, rgba(255, 255, 255, 0.3)')
    expect(previewSource).not.toContain(
      'linear-gradient(90deg, var(--osd-accent), color-mix(in srgb, var(--osd-accent) 66%'
    )
    expect(previewSource).not.toContain('linear-gradient(180deg, rgba(255, 255, 255, 0.2)')
  })

  it('隐藏图标或文字时保留进度条，并在卡片上标记居中布局状态', async () => {
    const classicIconHidden = await renderPreview({ styleKey: 'classic', hideIcon: true })
    expect(classicIconHidden).toContain('is-icon-hidden')
    expect(classicIconHidden).not.toContain('osd-icon')
    expect(classicIconHidden).toContain('osd-label')
    expect(classicIconHidden).toContain('72%')
    expect(classicIconHidden).toContain('osd-track')

    const classicTextHidden = await renderPreview({ styleKey: 'classic', hideText: true })
    expect(classicTextHidden).toContain('is-text-hidden')
    expect(classicTextHidden).toContain('osd-icon')
    expect(classicTextHidden).not.toContain('osd-label')
    expect(classicTextHidden).not.toContain('>72%<')
    expect(classicTextHidden).toContain('osd-track')

    const fluentIconHidden = await renderPreview({ styleKey: 'fluent', hideIcon: true })
    expect(fluentIconHidden).toContain('is-icon-hidden')
    expect(fluentIconHidden).not.toContain('osd-icon')
    expect(fluentIconHidden).toContain('osd-fluent__number')
    expect(fluentIconHidden).toContain('osd-fluent__track')

    const fluentTextHidden = await renderPreview({ styleKey: 'fluent', hideText: true })
    expect(fluentTextHidden).toContain('is-text-hidden')
    expect(fluentTextHidden).toContain('osd-icon')
    expect(fluentTextHidden).not.toContain('osd-fluent__number')
    expect(fluentTextHidden).toContain('osd-fluent__track')

    const fluentBothHidden = await renderPreview({ styleKey: 'fluent', hideIcon: true, hideText: true })
    expect(fluentBothHidden).toContain('is-icon-hidden')
    expect(fluentBothHidden).toContain('is-text-hidden')
    expect(fluentBothHidden).not.toContain('osd-icon')
    expect(fluentBothHidden).not.toContain('osd-fluent__number')
    expect(fluentBothHidden).toContain('osd-fluent__track')

    const expressiveIconHidden = await renderPreview({ styleKey: 'expressive', hideIcon: true })
    expect(expressiveIconHidden).not.toContain('osd-icon')
    expect(expressiveIconHidden).toContain('osd-expressive__reading')
    expect(expressiveIconHidden).toContain('osd-expressive__track')

    const minimalTextHidden = await renderPreview({ styleKey: 'minimal', hideText: true })
    expect(minimalTextHidden).toContain('is-text-hidden')
    expect(minimalTextHidden).toContain('osd-minimal__badge')
    expect(minimalTextHidden).not.toContain('osd-minimal__number')
    expect(minimalTextHidden).toContain('osd-minimal__track')

    const ringBothHidden = await renderPreview({ styleKey: 'ring', hideIcon: true, hideText: true })
    expect(ringBothHidden).not.toContain('osd-ring__icon')
    expect(ringBothHidden).not.toContain('osd-ring__reading')
    expect(ringBothHidden).toContain('osd-ring__track')
    expect(ringBothHidden).toContain('osd-ring__fill')

    const segmentedIconHidden = await renderPreview({ styleKey: 'segmented', hideIcon: true, hideText: true })
    expect(segmentedIconHidden).toContain('is-icon-hidden')
    expect(segmentedIconHidden).not.toContain('is-text-hidden')
    expect(segmentedIconHidden).not.toContain('osd-segmented__icon')
    expect(segmentedIconHidden).toContain('osd-segmented__segments')
  })
})
