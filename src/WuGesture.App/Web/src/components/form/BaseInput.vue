<script setup lang="ts">
import { computed, useAttrs } from 'vue'

type InputValue = string | number

const props = withDefaults(
  defineProps<{
    modelValue?: InputValue
    type?: string
    modelModifiers?: Record<string, boolean>
  }>(),
  {
    modelValue: '',
    type: 'text',
    modelModifiers: () => ({})
  }
)

const emit = defineEmits<{
  'update:modelValue': [value: InputValue]
  input: [event: Event]
  change: [event: Event]
  blur: [event: FocusEvent]
}>()

const attrs = useAttrs()
const value = computed(() => props.modelValue ?? '')

/** 已由全局原生控件样式接管外观的类型，不再套 Filled Text Field。 */
const NATIVE_TYPES = new Set(['color', 'range', 'checkbox', 'radio', 'file', 'date', 'time'])

const isField = computed(() => !NATIVE_TYPES.has(props.type))

function normalizeValue(event: Event) {
  const target = event.target as HTMLInputElement
  let nextValue: InputValue = target.value

  if (props.modelModifiers.trim) {
    nextValue = nextValue.trim()
  }

  if (props.modelModifiers.number) {
    const numericValue = target.valueAsNumber
    nextValue = Number.isNaN(numericValue) ? target.value : numericValue
  }

  return nextValue
}

function update(event: Event) {
  emit('update:modelValue', normalizeValue(event))
  emit('input', event)
}

function change(event: Event) {
  emit('change', event)
}
</script>

<template>
  <input
    v-bind="attrs"
    class="base-input"
    :class="{ 'base-input--field': isField }"
    :type="type"
    :value="value"
    @input="update"
    @change="change"
    @blur="emit('blur', $event)"
  />
</template>

<style scoped lang="scss">
@use '../../styles/tokens/control' as *;

.base-input {
  width: 100%;
}

/* 单行输入统一视觉：40 高、8 圆角、1px outline-variant 描边、surface-container-highest 底，
   hover 提亮，focus 主色描边 + 1px 内嵌环；与 .scope-input / 原生输入 / CustomSelect 一致。 */
.base-input.base-input--field {
  @include control-field;

  min-height: var(--wg-field-height);
  padding: 0 var(--wg-field-padding-inline);
}
</style>
