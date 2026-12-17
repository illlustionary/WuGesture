<script setup lang="ts">
import { computed, useAttrs } from 'vue'
import { getRangeProgress } from '@/utils/rangeProgress'

type RangeValue = string | number

defineOptions({ inheritAttrs: false })

const props = withDefaults(
  defineProps<{
    modelValue: RangeValue
    min: RangeValue
    max: RangeValue
    step?: RangeValue
    modelModifiers?: Record<string, boolean>
    defaultValue?: RangeValue
  }>(),
  {
    step: 1,
    modelModifiers: () => ({})
  }
)

const emit = defineEmits<{
  'update:modelValue': [value: RangeValue]
  input: [event: Event]
  change: [event: Event]
  blur: [event: FocusEvent]
}>()

const attrs = useAttrs()
const rangeStyle = computed(() => ({
  '--range-progress': getRangeProgress(props.modelValue, props.min, props.max)
}))
const hasDefaultValue = computed(
  () => props.defaultValue !== undefined && props.defaultValue !== null && props.defaultValue !== ''
)
const defaultProgress = computed(() => getRangeProgress(props.defaultValue, props.min, props.max))

function update(event: Event) {
  const target = event.target as HTMLInputElement
  const numericValue = target.valueAsNumber
  emit('update:modelValue', props.modelModifiers.number ? numericValue : target.value)
  emit('input', event)
}
</script>

<template>
  <span
    v-if="hasDefaultValue"
    class="base-range-field"
    data-range-default
    :data-range-default-progress="defaultProgress"
  >
    <input
      v-bind="attrs"
      class="base-range"
      type="range"
      :value="modelValue"
      :min="min"
      :max="max"
      :step="step"
      :style="rangeStyle"
      @input="update"
      @change="emit('change', $event)"
      @blur="emit('blur', $event)"
    />
    <span
      class="base-range__default-marker"
      :style="{ left: defaultProgress }"
      aria-hidden="true"
      data-range-default-marker
    />
  </span>
  <input
    v-else
    v-bind="attrs"
    class="base-range"
    type="range"
    :value="modelValue"
    :min="min"
    :max="max"
    :step="step"
    :style="rangeStyle"
    @input="update"
    @change="emit('change', $event)"
    @blur="emit('blur', $event)"
  />
</template>

<style scoped lang="scss">
.base-range {
  width: 100%;
  cursor: pointer;

  &:disabled {
    cursor: not-allowed;
  }
}

.base-range-field {
  position: relative;
  display: block;
  width: 100%;

  > .base-range {
    display: block;
  }
}

.base-range__default-marker {
  position: absolute;
  top: 50%;
  width: 2px;
  height: 10px;
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-outline);
  transform: translate(-50%, -50%);
  pointer-events: none;
}
</style>
