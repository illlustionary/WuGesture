<script setup>
import { computed } from 'vue'
import BaseInput from '@/components/form/BaseInput.vue'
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

function normalizeRailHoverDelay(value) {
  const limits = GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay
  const parsed = Number.parseInt(String(value ?? ''), 10)
  if (!Number.isFinite(parsed)) {
    return limits.fallback
  }

  return Math.min(limits.max, Math.max(limits.min, parsed))
}

function commitRailHoverDelay(event) {
  props.draft.sidebar.railHoverDelay = normalizeRailHoverDelay(
    event?.target?.value ?? props.draft.sidebar.railHoverDelay
  )
  emit('flush-persist')
}
</script>

<template>
  <SettingsSectionCard
    title="侧栏"
    note="固定展开时可拖拽侧栏右边缘调整宽度；仅图标模式下侧栏收窄为 72px，悬停或点击分组图标可临时展开对应列表；收起后，鼠标移动到窗口左边缘该距离内会自动悬浮展开。"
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
      <SettingsField
        label="悬浮弹出延迟"
        :note="`${draft.sidebar.railHoverDelay}ms`"
      >
        <div class="sidebar-settings__delay">
          <BaseRange
            v-model.number="draft.sidebar.railHoverDelay"
            :min="GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay.min"
            :max="GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay.max"
            :default-value="DEFAULT_UI_SETTINGS.sidebar.railHoverDelay"
            step="1"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
          <div class="sidebar-settings__delay-input">
            <BaseInput
              v-model.number="draft.sidebar.railHoverDelay"
              type="number"
              :min="GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay.min"
              :max="GESTURE_EDITOR_LIMITS.sidebarRailHoverDelay.max"
              step="1"
              @input="emit('queue-persist')"
              @change="commitRailHoverDelay"
            />
            <span class="sidebar-settings__delay-suffix">ms</span>
          </div>
        </div>
        <p class="sidebar-settings__hint">仅图标模式下悬停分组图标多久后弹出列表，0 表示立即弹出。</p>
      </SettingsField>
    </SettingsFormGrid>
  </SettingsSectionCard>
</template>

<style scoped lang="scss">
.sidebar-settings__delay {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 112px;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
}

.sidebar-settings__delay-input {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
}

.sidebar-settings__delay-suffix,
.sidebar-settings__hint {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.sidebar-settings__delay-suffix {
  flex: 0 0 auto;
}

.sidebar-settings__hint {
  margin: 0;
}
</style>
