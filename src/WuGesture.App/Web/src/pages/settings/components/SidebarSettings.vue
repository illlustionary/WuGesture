<script setup>
import { computed } from 'vue'
import BaseRange from '@/components/form/BaseRange.vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import SettingsField from './SettingsField.vue'
import SettingsFormGrid from './SettingsFormGrid.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'

const props = defineProps({
  draft: { type: Object, required: true }
})

const emit = defineEmits(['queue-persist', 'flush-persist'])

const SIDEBAR_MODE_OPTIONS = [
  { value: 'expanded', label: '展开（显示文字）' },
  { value: 'rail', label: '仅图标' },
  { value: 'collapsed', label: '收起（悬浮展开）' }
]

const sidebarMode = computed(() => {
  if (props.draft.sidebar.collapsed) {
    return 'collapsed'
  }

  return props.draft.sidebar.iconOnly ? 'rail' : 'expanded'
})

function setSidebarMode(mode) {
  if (mode === 'expanded') {
    props.draft.sidebar.collapsed = false
    props.draft.sidebar.iconOnly = false
  } else if (mode === 'rail') {
    props.draft.sidebar.collapsed = false
    props.draft.sidebar.iconOnly = true
  } else if (mode === 'collapsed') {
    props.draft.sidebar.collapsed = true
  }

  emit('queue-persist')
  emit('flush-persist')
}
</script>

<template>
  <SettingsSectionCard
    title="侧栏"
    note="固定展开时可拖拽侧栏右边缘调整宽度；仅图标模式下侧栏收窄为 72px，点击分组图标可临时展开对应列表；收起后，鼠标移动到窗口左边缘该距离内会自动悬浮展开。"
  >
    <SettingsFormGrid>
      <SettingsField label="显示模式">
        <CustomSelect
          :model-value="sidebarMode"
          :options="SIDEBAR_MODE_OPTIONS"
          placeholder="选择侧栏显示模式"
          @change="setSidebarMode"
        />
      </SettingsField>
      <SettingsField
        label="侧栏宽度"
        :note="`${draft.sidebar.width}px`"
      >
        <BaseRange
          v-model.number="draft.sidebar.width"
          :min="GESTURE_EDITOR_LIMITS.sidebarWidth.min"
          :max="GESTURE_EDITOR_LIMITS.sidebarWidth.max"
          :default-value="DEFAULT_UI_SETTINGS.sidebar.width"
          step="4"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField
        label="唤醒距离"
        :note="`${draft.sidebar.revealDistance}px`"
      >
        <BaseRange
          v-model.number="draft.sidebar.revealDistance"
          :min="GESTURE_EDITOR_LIMITS.sidebarRevealDistance.min"
          :max="GESTURE_EDITOR_LIMITS.sidebarRevealDistance.max"
          :default-value="DEFAULT_UI_SETTINGS.sidebar.revealDistance"
          step="2"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
    </SettingsFormGrid>
  </SettingsSectionCard>
</template>
