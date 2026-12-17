import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import BaseRange from './BaseRange.vue'

function renderRange(props: Record<string, unknown>): Promise<string> {
  return renderToString(
    createSSRApp({
      render: () => h(BaseRange as unknown as Component, props)
    })
  )
}

describe('BaseRange 默认值位置标记', () => {
  it('传入 defaultValue 时在滑轨按比例渲染默认值标记', async () => {
    const html = await renderRange({ modelValue: 110, min: 0, max: 200, defaultValue: 110 })

    expect(html).toContain('data-range-default')
    expect(html).toContain('data-range-default-progress="55%"')
    expect(html).toContain('data-range-default-marker')
    expect(html).toMatch(/left:\s*55%/)
    expect(html).toContain('--range-progress:55%')
  })

  it('支持 0 作为默认值；未提供 defaultValue 时保持单 input 行为', async () => {
    const zero = await renderRange({ modelValue: 0, min: 0, max: 64, defaultValue: 0 })
    expect(zero).toContain('data-range-default-progress="0%"')

    const plain = await renderRange({ modelValue: 30, min: 0, max: 100 })
    expect(plain).not.toContain('data-range-default')
    expect(plain).not.toContain('base-range-field')
    expect(plain).toMatch(/^<input/)
  })

  it('透传禁用/步进/类名等 attrs 到原生 input 且保留当前进度样式', async () => {
    const html = await renderRange({
      modelValue: 50,
      min: 0,
      max: 100,
      defaultValue: 90,
      disabled: true,
      step: 5,
      class: 'custom-range'
    })

    expect(html).toContain('type="range"')
    expect(html).toContain('disabled')
    expect(html).toContain('step="5"')
    expect(html).toContain('custom-range')
    expect(html).toContain('base-range')
    expect(html).toContain('--range-progress:50%')
    expect(html).toContain('data-range-default-progress="90%"')
  })
})
