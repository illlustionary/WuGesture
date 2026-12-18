<script setup>
import SettingsField from './SettingsField.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import BaseRange from '@/components/form/BaseRange.vue'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'

defineProps({
  draft: { type: Object, required: true }
})

const emit = defineEmits(['queue-persist', 'flush-persist'])
</script>

<template>
  <SettingsSectionCard
    title="手势灵敏度"
    note="调节的是手势识别的判定阈值，不会改变鼠标指针的移动速度。调高后，更短的划动和小幅折弯也更容易被识别为手势，但轨迹抖动更容易被误判成方向；调低后需要更长、更规整的轨迹，识别更稳，但复杂手势更难触发。"
  >
    <SettingsField
      label="灵敏度"
      :note="`${draft.gestureSensitivity.percent}%`"
    >
      <BaseRange
        v-model.number="draft.gestureSensitivity.percent"
        :min="GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.min"
        :max="GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.max"
        :default-value="DEFAULT_UI_SETTINGS.gestureSensitivity.percent"
        step="5"
        @input="emit('queue-persist')"
        @change="emit('flush-persist')"
      />
    </SettingsField>
  </SettingsSectionCard>
</template>
