import { reactive } from 'vue'
import { cloneUiSettings, createDefaultUiSettings, normalizeUiSettings } from '@/utils/normalizers'

export function createEditorStub() {
  const state = reactive({
    uiSettings: createDefaultUiSettings()
  })
  const saved = []
  const previewedOsd = []
  let previewHintCount = 0
  return {
    state,
    saved,
    previewedOsd,
    get previewHintCount() {
      return previewHintCount
    },
    getUiSettingsSnapshot: () => cloneUiSettings(state.uiSettings),
    saveUiSettings: next => {
      const normalized = normalizeUiSettings(next)
      saved.push(normalized)
      state.uiSettings = normalized
    },
    previewLevelOsd: kind => previewedOsd.push(kind),
    previewGestureHint: () => {
      previewHintCount += 1
    }
  }
}
