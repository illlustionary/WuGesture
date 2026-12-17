<script setup>
import AppButton from '@/components/ui/AppButton.vue'
import BaseRange from '@/components/form/BaseRange.vue'
import SettingsField from './SettingsField.vue'

const props = defineProps({
  title: { type: String, required: true },
  offsetX: { type: Number, required: true },
  offsetY: { type: Number, required: true },
  min: { type: Number, default: -2000 },
  max: { type: Number, default: 2000 },
  positionTarget: { type: String, default: '' },
  positioning: { type: Boolean, default: false }
})

const emit = defineEmits(['update:offsetX', 'update:offsetY', 'queue-persist', 'flush-persist', 'locate'])

function updateX(value) {
  emit('update:offsetX', Math.round(Number(value) || 0))
  emit('queue-persist')
}

function updateY(value) {
  emit('update:offsetY', Math.round(Number(value) || 0))
  emit('queue-persist')
}

function resetCenter() {
  emit('update:offsetX', 0)
  emit('update:offsetY', 0)
  emit('queue-persist')
  emit('flush-persist')
}
</script>

<template>
  <div class="overlay-offset-card">
    <div class="overlay-offset-card__head">
      <span class="overlay-offset-card__title">{{ props.title }}</span>
      <div class="overlay-offset-card__actions">
        <AppButton
          v-if="props.positionTarget"
          variant="tonal"
          size="sm"
          @click="emit('locate')"
        >
          {{ props.positioning ? '完成定位' : '在屏幕中定位' }}
        </AppButton>
        <AppButton
          variant="outlined"
          size="sm"
          @click="resetCenter"
        >
          居中重置
        </AppButton>
      </div>
    </div>
    <div class="overlay-offset-card__fields">
      <SettingsField
        label="水平偏移 X"
        :note="`${props.offsetX} px`"
      >
        <BaseRange
          :model-value="props.offsetX"
          :min="props.min"
          :max="props.max"
          :default-value="0"
          step="10"
          @update:model-value="updateX"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField
        label="垂直偏移 Y"
        :note="`${props.offsetY} px`"
      >
        <BaseRange
          :model-value="props.offsetY"
          :min="props.min"
          :max="props.max"
          :default-value="0"
          step="10"
          @update:model-value="updateY"
          @change="emit('flush-persist')"
        />
      </SettingsField>
    </div>
  </div>
</template>

<style scoped lang="scss">
.overlay-offset-card {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container);
}

.overlay-offset-card__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
}

.overlay-offset-card__title {
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: 600;
}

.overlay-offset-card__actions {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
}

.overlay-offset-card__fields {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--md-sys-spacing-sm);
}

@media (max-width: 720px) {
  .overlay-offset-card__fields {
    grid-template-columns: 1fr;
  }
}
</style>
