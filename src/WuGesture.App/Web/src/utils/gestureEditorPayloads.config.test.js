import { describe, expect, it } from 'vitest'
import {
  buildConfigPayload,
  getWebDavSignature,
  toPayloadAction,
  toPayloadActionDefinition,
  toPayloadEdgeAction,
  toPayloadRule
} from './gestureEditorPayloads'

describe('toPayloadActionDefinition', () => {
  it('输出动作库的 id、名称和命令字段', () => {
    expect(
      toPayloadActionDefinition({
        id: ' act_1 ',
        name: ' 任务视图 ',
        actionType: 'hotkey',
        keysText: 'Win + Tab'
      })
    ).toEqual({
      id: 'act_1',
      name: '任务视图',
      type: 'hotkey',
      keys: ['Win', 'Tab']
    })
  })
})

describe('buildConfigPayload', () => {
  it('组装完整配置并去重分类', () => {
    const payload = buildConfigPayload({
      rules: [{ patternText: 'Left', actionType: 'hotkey', keysText: 'Alt + Left', actionName: '返回' }],
      applications: [{ name: ' code ', displayName: '', path: '', categories: [] }],
      categories: [' 工具 ', '', '工具'],
      edgeActions: [{ triggerType: 'corner', location: 'top-left', action: { type: 'hotkey', keys: ['Win'] } }],
      actions: [{ id: 'act_1', name: '任务视图', actionType: 'hotkey', keysText: 'Win + Tab' }],
      uiSettings: {}
    })

    expect(payload.rules).toHaveLength(1)
    expect(payload.actions).toEqual([{ id: 'act_1', name: '任务视图', type: 'hotkey', keys: ['Win', 'Tab'] }])
    expect(payload.applications[0]).toMatchObject({ name: 'code', displayName: 'code' })
    expect(payload.categories).toEqual(['工具'])
    expect(payload.edgeActions[0]).toMatchObject({ triggerType: 'corner', location: 'top-left' })
    expect(payload.uiSettings.appBehavior).toBeDefined()
  })

  it('保留 WebDAV 密码加密开关和待提交的加密密码', () => {
    const payload = buildConfigPayload({
      rules: [{ patternText: 'Left', actionType: 'hotkey', keysText: 'Alt + Left' }],
      applications: [],
      categories: [],
      edgeActions: [],
      uiSettings: {
        webDav: {
          address: 'https://dav.example.com',
          password: 'dav-secret',
          passwordEncryptionEnabled: true,
          encryptionPassword: 'enc-secret'
        }
      }
    })

    expect(payload.uiSettings.webDav).toMatchObject({
      address: 'https://dav.example.com',
      password: 'dav-secret',
      passwordEncryptionEnabled: true,
      encryptionPassword: 'enc-secret'
    })
  })
})

describe('getWebDavSignature', () => {
  it('忽略空白差异但保留密码原样', () => {
    const first = getWebDavSignature({ address: ' https://dav.example.com ', password: ' secret ' })
    const second = getWebDavSignature({ address: 'https://dav.example.com', password: ' secret ' })

    expect(first).toBe(second)
    expect(first).not.toBe(getWebDavSignature({ address: 'https://dav.example.com', password: 'secret' }))
  })
})

describe('扩展动作负载', () => {
  it('toPayloadAction 只输出扩展类型与扩展/动作标识，不带普通动作字段', () => {
    expect(
      toPayloadAction({
        actionType: 'extension',
        extensionId: ' wugesture.taskbar-control ',
        extensionActionId: ' hide ',
        keysText: 'Alt + Left',
        programPath: 'C:\\a.exe'
      })
    ).toEqual({
      type: 'extension',
      extensionId: 'wugesture.taskbar-control',
      extensionActionId: 'hide'
    })
  })

  it('规则、动作库与边缘操作负载均保留扩展字段', () => {
    const rule = toPayloadRule({
      scopeKind: 'global',
      patternText: 'Left',
      mouseButton: 'right',
      actionType: 'extension',
      actionName: '隐藏任务栏',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })
    expect(rule.actionName).toBe('隐藏任务栏')
    expect(rule.action).toEqual({ type: 'extension', extensionId: 'ext', extensionActionId: 'hide' })

    expect(
      toPayloadActionDefinition({
        id: 'act_1',
        name: '隐藏任务栏',
        actionType: 'extension',
        extensionId: 'ext',
        extensionActionId: 'hide'
      })
    ).toEqual({
      id: 'act_1',
      name: '隐藏任务栏',
      type: 'extension',
      extensionId: 'ext',
      extensionActionId: 'hide'
    })

    const edge = toPayloadEdgeAction({
      triggerType: 'corner',
      location: 'top-left',
      action: { type: 'extension', extensionId: 'ext', extensionActionId: 'hide' }
    })
    expect(edge.action).toEqual({ type: 'extension', extensionId: 'ext', extensionActionId: 'hide' })
  })
})
