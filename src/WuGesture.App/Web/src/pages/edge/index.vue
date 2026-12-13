<script setup>
import { computed, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppShell from '@/components/layout/AppShell.vue'
import { useGestureEdgeActionsStore } from '@/gestureEditor/stores/useGestureEdgeActionsStore'
import EdgeActionDialog from '@/pages/edge/components/EdgeActionDialog.vue'
import EdgeActionSection from '@/pages/edge/components/EdgeActionSection.vue'
import EdgeClickSettings from '@/pages/edge/components/EdgeClickSettings.vue'
import EdgeScreenMap from '@/pages/edge/components/EdgeScreenMap.vue'
import EdgeScrollSettings from '@/pages/edge/components/EdgeScrollSettings.vue'
import { actionKey, useEdgeActionDraft } from '@/pages/edge/composables/useEdgeActionDraft'
import { ACTION_TYPES, EDGE_TRIGGER_TYPES, OPERATIONS, WHEEL_DIRECTIONS } from '@/constants/gestureEditorOptions'
import { getEdgeMouseButtonLabel } from '@/utils/gestureEditorFormatters'
import { formatHotkeyKeysText } from '@/utils/hotkeyFormatter'

const props = defineProps({
  section: { type: String, default: 'corner' }
})

const route = useRoute()
const router = useRouter()
const edgeActionsStore = useGestureEdgeActionsStore()
const { draft, editingAction, openEditor, closeEditor } = useEdgeActionDraft(edgeActionsStore)

// 动作库的“引用位置”可以直接跳到对应的边缘动作并打开编辑弹窗。
watch(
  () => route.query.open,
  rawKey => {
    const openKey = String(Array.isArray(rawKey) ? rawKey[0] : (rawKey ?? '')).trim()
    if (!openKey) {
      return
    }

    const action = edgeActionsStore.edgeActions.find(item => actionKey(item) === openKey)
    if (!action) {
      return
    }

    openEditor(action)
    const query = { ...route.query }
    delete query.open
    router.replace({ path: route.path, query })
  },
  { immediate: true }
)

const groups = [
  {
    type: EDGE_TRIGGER_TYPES.corner,
    title: '触发角',
    description: '鼠标移动到屏幕角落时执行的动作'
  },
  {
    type: EDGE_TRIGGER_TYPES.friction,
    title: '摩擦边',
    description: '鼠标移动到屏幕边缘时执行的动作'
  },
  {
    type: EDGE_TRIGGER_TYPES.wheel,
    title: '边缘滚动',
    description: '鼠标在屏幕边缘滚动滚轮时执行的动作'
  },
  {
    type: EDGE_TRIGGER_TYPES.click,
    title: '边缘点击',
    description: '在屏幕边缘按下并原地松开鼠标键时执行的动作'
  }
]

const activeGroup = computed(() => groups.find(group => group.type === props.section) ?? groups[0])

const triggerLabels = {
  [EDGE_TRIGGER_TYPES.corner]: '触发角',
  [EDGE_TRIGGER_TYPES.friction]: '摩擦边',
  [EDGE_TRIGGER_TYPES.wheel]: '边缘滚动',
  [EDGE_TRIGGER_TYPES.click]: '边缘点击'
}

const dialogTitle = computed(() => {
  const action = editingAction.value ?? draft

  return [locationLabel(action), detailLabel(action) || triggerLabels[action.triggerType]].filter(Boolean).join(' · ')
})

function groupActions(type) {
  return edgeActionsStore.edgeActions.filter(action => action.triggerType === type)
}

function displayName(action) {
  return action.actionName || actionSummary(action)
}

function locationLabel(action) {
  const locations =
    action.triggerType === EDGE_TRIGGER_TYPES.corner
      ? edgeActionsStore.edgeLocations.corner
      : edgeActionsStore.edgeLocations.edge
  return locations.find(item => item.value === action.location)?.label ?? action.location
}

function detailLabel(action) {
  if (action.triggerType === EDGE_TRIGGER_TYPES.wheel) {
    return action.wheelDirection === WHEEL_DIRECTIONS.down ? '滚轮下' : '滚轮上'
  }

  if (action.triggerType === EDGE_TRIGGER_TYPES.click) {
    return getEdgeMouseButtonLabel(action.mouseButton)
  }

  return ''
}

function operationOptions(action) {
  if (action.actionType === ACTION_TYPES.volume) {
    return edgeActionsStore.volumeOperations
  }

  if (action.actionType === ACTION_TYPES.brightness) {
    return edgeActionsStore.brightnessOperations
  }

  return edgeActionsStore.windowOperations
}

function operationModel(action) {
  if (action.actionType === ACTION_TYPES.volume) {
    return action.volumeOperation
  }

  if (action.actionType === ACTION_TYPES.brightness) {
    return action.brightnessOperation
  }

  return action.windowOperation
}

function actionSummary(action) {
  if (action.actionType === ACTION_TYPES.window) {
    const operation = edgeActionsStore.windowOperations.find(item => item.value === action.windowOperation)
    return operation?.label ?? '窗口控制'
  }

  if (action.actionType === ACTION_TYPES.volume) {
    const operation = edgeActionsStore.volumeOperations.find(item => item.value === action.volumeOperation)
    return action.volumeOperation === OPERATIONS.mute
      ? (operation?.label ?? '静音')
      : `${operation?.label ?? '音量 +'} ${action.amount}`
  }

  if (action.actionType === ACTION_TYPES.brightness) {
    const operation = edgeActionsStore.brightnessOperations.find(item => item.value === action.brightnessOperation)
    return `${operation?.label ?? '亮度 +'} ${action.amount}`
  }

  if (action.actionType === ACTION_TYPES.program) {
    return action.programName || '打开文件或程序'
  }

  return formatHotkeyKeysText(action.keysText, edgeActionsStore.keyDisplayNames) || '未设置快捷键'
}

function updateDraftOperation(value) {
  if (draft.actionType === ACTION_TYPES.volume) {
    draft.volumeOperation = value
    return
  }

  if (draft.actionType === ACTION_TYPES.brightness) {
    draft.brightnessOperation = value
    return
  }

  draft.windowOperation = value
}

function recordHotkey() {
  edgeActionsStore.startRecording(draft)
}
</script>

<template>
  <AppShell
    :title="activeGroup.title"
    :description="activeGroup.description"
    layout-class="page-shell__grid--edge"
  >
    <template #left>
      <div class="edge-left-stack">
        <EdgeClickSettings
          v-if="activeGroup.type === EDGE_TRIGGER_TYPES.click"
          :model-value="edgeActionsStore.edgeClickThickness"
          :hint-enabled="edgeActionsStore.edgeClickHintEnabled"
          @update:model-value="edgeActionsStore.saveEdgeClickThickness"
          @update:hint-enabled="edgeActionsStore.saveEdgeClickHintEnabled"
        />
        <EdgeScrollSettings
          v-else-if="activeGroup.type === EDGE_TRIGGER_TYPES.wheel"
          :hint-enabled="edgeActionsStore.edgeScrollHintEnabled"
          @update:hint-enabled="edgeActionsStore.saveEdgeScrollHintEnabled"
        />
        <EdgeScreenMap
          :trigger-type="activeGroup.type"
          :actions="groupActions(activeGroup.type)"
          :action-summary="actionSummary"
          :display-name="displayName"
          @open="openEditor"
        />
      </div>
    </template>

    <template #right>
      <div class="page-stack">
        <EdgeActionSection
          :group="activeGroup"
          title="动作列表"
          :actions="groupActions(activeGroup.type)"
          :trigger-labels="triggerLabels"
          :location-label="locationLabel"
          :detail-label="detailLabel"
          :action-summary="actionSummary"
          :display-name="displayName"
          @open="openEditor"
        />
      </div>
    </template>
  </AppShell>

  <EdgeActionDialog
    :open="Boolean(editingAction)"
    :draft="draft"
    :is-recording-hotkey="edgeActionsStore.isRecordingHotkey"
    :key-display-names="edgeActionsStore.keyDisplayNames"
    :actions="edgeActionsStore.actions"
    :action-usage-count="edgeActionsStore.getActionUsageCount(draft.actionId)"
    :title="dialogTitle"
    :operation-options="operationOptions"
    :operation-model="operationModel"
    @close="closeEditor"
    @record-hotkey="recordHotkey"
    @update-operation="updateDraftOperation"
    @select-program="edgeActionsStore.selectProgram(draft)"
    @open-application-folder="edgeActionsStore.openApplicationFolder"
  />
</template>

<style scoped lang="scss">
.edge-left-stack {
  display: flex;
  flex-direction: column;
  gap: var(--md-sys-spacing-lg);
  min-width: 0;
}
</style>
