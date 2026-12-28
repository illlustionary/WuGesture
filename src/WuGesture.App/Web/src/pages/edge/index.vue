<script setup>
import { computed, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppShell from '@/components/layout/AppShell.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import EdgeActionDialog from '@/pages/edge/components/EdgeActionDialog.vue'
import EdgeActionSection from '@/pages/edge/components/EdgeActionSection.vue'
import EdgeClickSettings from '@/pages/edge/components/EdgeClickSettings.vue'
import EdgeScreenMap from '@/pages/edge/components/EdgeScreenMap.vue'
import EdgeScrollSettings from '@/pages/edge/components/EdgeScrollSettings.vue'
import { actionKey, useEdgeActionDraft } from '@/pages/edge/composables/useEdgeActionDraft'
import { ACTION_TYPES, EDGE_TRIGGER_TYPES, OPERATIONS, WHEEL_DIRECTIONS } from '@/constants/gestureEditorOptions'
import { getEdgeMouseButtonLabel } from '@/utils/gestureEditorFormatters'
import { formatExtensionActionLabel } from '@/utils/extensions'
import { formatHotkeyKeysText } from '@/utils/hotkeyFormatter'

const props = defineProps({
  section: { type: String, default: 'corner' }
})

const route = useRoute()
const router = useRouter()
const editor = useGestureEditorContext()
const { draft, editingAction, openEditor, closeEditor } = useEdgeActionDraft(editor)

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

// 动作库的“引用位置”可以直接跳到对应的边缘动作并打开编辑弹窗。
watch(
  () => route.query.open,
  rawKey => {
    const openKey = String(Array.isArray(rawKey) ? rawKey[0] : (rawKey ?? '')).trim()
    if (!openKey) {
      return
    }

    const action = editor.state.edgeActions.find(item => actionKey(item) === openKey)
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
  return editor.state.edgeActions.filter(action => action.triggerType === type)
}

function displayName(action) {
  return action.actionName || actionSummary(action)
}

function locationLabel(action) {
  const locations =
    action.triggerType === EDGE_TRIGGER_TYPES.corner ? editor.edgeLocations.corner : editor.edgeLocations.edge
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

function actionSummary(action) {
  if (action.actionType === ACTION_TYPES.window) {
    const operation = editor.windowOperations.find(item => item.value === action.windowOperation)
    return operation?.label ?? '窗口控制'
  }

  if (action.actionType === ACTION_TYPES.volume) {
    const operation = editor.volumeOperations.find(item => item.value === action.volumeOperation)
    return action.volumeOperation === OPERATIONS.mute
      ? (operation?.label ?? '静音')
      : `${operation?.label ?? '音量 +'} ${action.amount}`
  }

  if (action.actionType === ACTION_TYPES.brightness) {
    const operation = editor.brightnessOperations.find(item => item.value === action.brightnessOperation)
    return `${operation?.label ?? '亮度 +'} ${action.amount}`
  }

  if (action.actionType === ACTION_TYPES.program) {
    return action.programName || '打开文件或程序'
  }

  if (action.actionType === ACTION_TYPES.extension) {
    return formatExtensionActionLabel(action.extensionId, action.extensionActionId)
  }

  return formatHotkeyKeysText(action.keysText, editor.keyDisplayNames) || '未设置快捷键'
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
          :model-value="editor.state.uiSettings.appBehavior.edgeClickThickness"
          :hint-enabled="editor.state.uiSettings.appBehavior.edgeClickHintEnabled"
          @update:model-value="saveEdgeClickThickness"
          @update:hint-enabled="saveEdgeClickHintEnabled"
        />
        <EdgeScrollSettings
          v-else-if="activeGroup.type === EDGE_TRIGGER_TYPES.wheel"
          :hint-enabled="editor.state.uiSettings.appBehavior.edgeScrollHintEnabled"
          @update:hint-enabled="saveEdgeScrollHintEnabled"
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
    :key-display-names="editor.keyDisplayNames"
    :actions="editor.state.actions"
    :action-usage-count="editor.getActionUsageCount(draft.actionId)"
    :title="dialogTitle"
    @close="closeEditor"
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
