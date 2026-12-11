import { describe, expect, it } from 'vitest'
import {
  ACTION_TYPES,
  EDGE_ACTION_TYPE_OPTIONS_BASE,
  EDGE_TRIGGER_TYPES,
  getEdgeActionTypeOptions
} from './gestureEditorOptions'

function optionValues(options) {
  return options.map(option => option.value)
}

describe('getEdgeActionTypeOptions', () => {
  it('四类边缘操作都直接继承同一个基类', () => {
    const baseValues = optionValues(EDGE_ACTION_TYPE_OPTIONS_BASE)

    for (const triggerType of Object.values(EDGE_TRIGGER_TYPES)) {
      const options = getEdgeActionTypeOptions(triggerType)

      expect(optionValues(options)).toEqual(baseValues)
      expect(options).not.toBe(EDGE_ACTION_TYPE_OPTIONS_BASE)
    }
  })

  it('基类包含打开文件/程序，因此触发角、摩擦边、滚动和点击都支持', () => {
    expect(optionValues(EDGE_ACTION_TYPE_OPTIONS_BASE)).toContain(ACTION_TYPES.program)

    for (const triggerType of Object.values(EDGE_TRIGGER_TYPES)) {
      expect(optionValues(getEdgeActionTypeOptions(triggerType))).toContain(ACTION_TYPES.program)
    }
  })

  it('未知触发方式回退到基类', () => {
    expect(optionValues(getEdgeActionTypeOptions('unknown'))).toEqual(optionValues(EDGE_ACTION_TYPE_OPTIONS_BASE))
  })
})
