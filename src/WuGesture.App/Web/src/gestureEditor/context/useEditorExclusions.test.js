import { describe, expect, it, vi } from 'vitest'
import { useEditorExclusions } from './useEditorExclusions'

function createHarness() {
  const saveRules = vi.fn()
  const setMessage = vi.fn()
  const state = {
    uiSettings: {
      appBehavior: {
        excludedApplications: []
      }
    }
  }
  const exclusions = useEditorExclusions({
    state,
    saveRules,
    setMessage,
    removeAction: vi.fn()
  })
  return { state, exclusions, saveRules, setMessage }
}

describe('useEditorExclusions', () => {
  it('新增排除项默认禁用手势、不禁用边缘操作并保存', () => {
    const { state, exclusions, saveRules, setMessage } = createHarness()

    exclusions.addExcludedApplication({
      name: 'notepad',
      displayName: '记事本',
      path: 'C:\\Windows\\notepad.exe',
      icon: 'data:image/png'
    })

    expect(state.uiSettings.appBehavior.excludedApplications).toHaveLength(1)
    expect(state.uiSettings.appBehavior.excludedApplications[0]).toMatchObject({
      name: 'notepad',
      displayName: '记事本',
      path: 'C:\\Windows\\notepad.exe',
      disableGestures: true,
      disableEdgeActions: false
    })
    expect(saveRules).toHaveBeenCalledTimes(1)
    expect(saveRules).toHaveBeenCalledWith({ notifyPreview: false })
    expect(setMessage).toHaveBeenCalledWith('已添加排除项。', 'success')
  })

  it('重复添加已有排除项时只更新身份信息，不重置用户已选的开关', () => {
    const { state, exclusions, saveRules } = createHarness()
    state.uiSettings.appBehavior.excludedApplications.push({
      name: 'code',
      displayName: '旧名称',
      path: 'C:\\Tools\\code.exe',
      icon: '',
      disableGestures: false,
      disableEdgeActions: true
    })

    exclusions.addExcludedApplication({
      name: 'code.exe',
      displayName: '新名称',
      path: 'C:\\Tools\\code.exe',
      icon: 'data:image/png'
    })

    expect(state.uiSettings.appBehavior.excludedApplications).toHaveLength(1)
    expect(state.uiSettings.appBehavior.excludedApplications[0]).toMatchObject({
      name: 'code',
      displayName: '新名称',
      path: 'C:\\Tools\\code.exe',
      icon: 'data:image/png',
      disableGestures: false,
      disableEdgeActions: true
    })
    expect(saveRules).toHaveBeenCalledTimes(1)
  })

  it('更新单个开关时保留另一个开关并保存归一化后的列表', () => {
    const { state, exclusions, saveRules } = createHarness()
    const application = {
      name: 'notepad',
      displayName: '记事本',
      path: 'C:\\Windows\\notepad.exe',
      icon: '',
      disableGestures: true,
      disableEdgeActions: false
    }
    state.uiSettings.appBehavior.excludedApplications.push(application)

    application.disableGestures = false
    exclusions.updateExcludedApplication(application, { disableGestures: false })
    expect(state.uiSettings.appBehavior.excludedApplications[0]).toMatchObject({
      disableGestures: false,
      disableEdgeActions: false
    })
    expect(saveRules).toHaveBeenCalledTimes(1)

    const current = state.uiSettings.appBehavior.excludedApplications[0]
    current.disableEdgeActions = true
    exclusions.updateExcludedApplication(current, { disableEdgeActions: true })
    expect(state.uiSettings.appBehavior.excludedApplications[0]).toMatchObject({
      disableGestures: false,
      disableEdgeActions: true
    })
    expect(saveRules).toHaveBeenCalledTimes(2)
    expect(saveRules).toHaveBeenLastCalledWith({ notifyPreview: false })
  })
})
