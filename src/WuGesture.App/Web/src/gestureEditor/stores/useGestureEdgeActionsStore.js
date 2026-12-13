import { computed, proxyRefs } from 'vue'
import {
  BRIGHTNESS_OPERATIONS,
  EDGE_LOCATIONS,
  VOLUME_OPERATIONS,
  WINDOW_OPERATIONS
} from '@/constants/gestureEditorOptions'
import { getEdgeActionLabel } from '@/utils/gestureEditorFormatters'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'

export function useGestureEdgeActionsStore() {
  const editor = useGestureEditorContext()

  function saveEdgeClickThickness(value) {
    const settings = editor.getUiSettingsSnapshot()
    settings.appBehavior.edgeClickThickness = value
    editor.saveUiSettings(settings)
  }

  function saveEdgeClickHintEnabled(value) {
    const settings = editor.getUiSettingsSnapshot()
    settings.appBehavior.edgeClickHintEnabled = Boolean(value)
    editor.saveUiSettings(settings)
  }

  function saveEdgeScrollHintEnabled(value) {
    const settings = editor.getUiSettingsSnapshot()
    settings.appBehavior.edgeScrollHintEnabled = Boolean(value)
    editor.saveUiSettings(settings)
  }

  return proxyRefs({
    edgeActions: computed(() => editor.state.edgeActions),
    actions: computed(() => editor.state.actions),
    keyDisplayNames: computed(() => editor.state.keyDisplayNames),
    edgeClickThickness: computed(() => editor.state.uiSettings.appBehavior.edgeClickThickness),
    edgeClickHintEnabled: computed(() => editor.state.uiSettings.appBehavior.edgeClickHintEnabled),
    edgeScrollHintEnabled: computed(() => editor.state.uiSettings.appBehavior.edgeScrollHintEnabled),
    edgeLocations: EDGE_LOCATIONS,
    windowOperations: WINDOW_OPERATIONS,
    volumeOperations: VOLUME_OPERATIONS,
    brightnessOperations: BRIGHTNESS_OPERATIONS,
    getEdgeActionLabel,
    getActionUsageCount: editor.getActionUsageCount,
    applyActionToBinding: editor.applyActionToBinding,
    detachActionBinding: editor.detachActionBinding,
    resolveActionForBinding: (binding, name = '') => editor.resolveActionForBinding(binding, name),
    isRecordingHotkey: editor.isRecordingHotkey,
    startRecording: editor.startRecording,
    updateEdgeAction: editor.updateEdgeAction,
    saveEdgeClickThickness,
    saveEdgeClickHintEnabled,
    saveEdgeScrollHintEnabled,
    selectProgram: editor.openEdgeProgramPicker,
    openApplicationFolder: editor.openApplicationFolder
  })
}
