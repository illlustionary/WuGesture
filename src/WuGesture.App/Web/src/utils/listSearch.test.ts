import { describe, expect, it } from 'vitest'
import { matchesSearchQuery, normalizeSearchQuery } from './listSearch'

describe('normalizeSearchQuery', () => {
  it('去除首尾空格并转成小写', () => {
    expect(normalizeSearchQuery('  Copy  ')).toBe('copy')
  })

  it('把 null / undefined 归一为空串', () => {
    expect(normalizeSearchQuery(null)).toBe('')
    expect(normalizeSearchQuery(undefined)).toBe('')
  })
})

describe('matchesSearchQuery', () => {
  it('空查询匹配任意条目', () => {
    expect(matchesSearchQuery(['复制', '右键 ↑'], '')).toBe(true)
  })

  it('任意字段包含查询即匹配，忽略大小写', () => {
    expect(matchesSearchQuery(['Copy', '右键 ↑'], 'copy')).toBe(true)
    expect(matchesSearchQuery(['复制', '右键 ↑'], '↑')).toBe(true)
  })

  it('字段都不包含查询时不匹配', () => {
    expect(matchesSearchQuery(['复制', '右键 ↑'], '粘贴')).toBe(false)
  })

  it('忽略字段中的 null / undefined', () => {
    expect(matchesSearchQuery([null, undefined, '保存'], '保存')).toBe(true)
  })
})
