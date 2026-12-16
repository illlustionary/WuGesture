import { describe, expect, it } from 'vitest'
import { formatListCount } from './listCount'

describe('formatListCount', () => {
  it('未过滤时输出「共 N 单位」', () => {
    expect(formatListCount({ total: 8, unit: '条手势' })).toBe('共 8 条手势')
    expect(formatListCount({ total: 0, unit: '项' })).toBe('共 0 项')
  })

  it('过滤后显示当前显示数与总数', () => {
    expect(formatListCount({ total: 8, shown: 2, unit: '条手势' })).toBe('显示 2 / 8 条手势')
    expect(formatListCount({ total: 4, shown: 0, unit: '个动作' })).toBe('显示 0 / 4 个动作')
  })

  it('过滤结果与总数一致时仍按总数口径输出', () => {
    expect(formatListCount({ total: 5, shown: 5, unit: '条' })).toBe('共 5 条')
  })

  it('inline 模式无过滤时只输出数量，过滤时同样显示比例', () => {
    expect(formatListCount({ total: 3, unit: '个', inline: true })).toBe('3 个')
    expect(formatListCount({ total: 5, shown: 1, unit: '条', inline: true })).toBe('显示 1 / 5 条')
  })

  it('非法数值按 0 处理并夹紧 shown', () => {
    expect(formatListCount({ total: Number.NaN, unit: '项' })).toBe('共 0 项')
    expect(formatListCount({ total: 3, shown: 9, unit: '项' })).toBe('共 3 项')
    expect(formatListCount({ total: 3, shown: -2, unit: '项' })).toBe('显示 0 / 3 项')
  })
})
