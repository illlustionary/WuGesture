<script setup>
import { computed } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import GestureRuleField from './GestureRuleField.vue'
import {
  DIRECTION_SYMBOLS,
  MODIFIER_BUTTON_OPTIONS,
  MOUSE_BUTTON_OPTIONS,
  WHEEL_MODIFIER_OPTIONS,
  WHEEL_TRIGGER_OPTIONS,
  WHEEL_DIRECTIONS
} from '@/constants/gestureEditorOptions'
import { normalizeModifierButtons, normalizeWheelModifier, parsePattern } from '@/utils/gestureEditorNormalizers'

const props = defineProps({
  draft: { type: Object, required: true },
  isRecording: { type: Boolean, default: false },
  message: { type: String, default: '' }
})

defineEmits(['record'])

const directionSymbols = computed(() =>
  parsePattern(props.draft.patternText)
    .map(direction => DIRECTION_SYMBOLS[direction] ?? '')
    .filter(Boolean)
)

const directionLabel = computed(() => directionSymbols.value.join(''))

const hasWheelModifier = computed(() => normalizeWheelModifier(props.draft.wheelModifier) !== '')

const BUTTON_LABELS = Object.fromEntries(
  [...MOUSE_BUTTON_OPTIONS, ...MODIFIER_BUTTON_OPTIONS].map(option => [option.value, option.label])
)

const primaryButtonLabel = computed(() => BUTTON_LABELS[props.draft.mouseButton] ?? '右键')

const modifierButtonLabels = computed(() =>
  normalizeModifierButtons(props.draft.modifierButtons, props.draft.mouseButton)
    .map(button => BUTTON_LABELS[button])
    .filter(Boolean)
)

const triggerLabel = computed(() => [primaryButtonLabel.value, ...modifierButtonLabels.value].join(' + '))

const wheelDirectionLabel = computed(() =>
  normalizeWheelModifier(props.draft.wheelModifier) === WHEEL_DIRECTIONS.down ? '向下' : '向上'
)

const wheelTrigger = computed({
  get: () => (props.draft.executeOnWheel ? 'repeat' : 'once'),
  set: value => {
    props.draft.executeOnWheel = value === 'repeat'
  }
})

const recordText = computed(() => {
  if (props.isRecording) {
    return '录制中...'
  }

  if (!directionLabel.value) {
    return hasWheelModifier.value ? '点击录制方向手势' : '点击录制手势'
  }

  return [triggerLabel.value, directionLabel.value].filter(Boolean).join(' ')
})

const hint = computed(() => {
  if (!hasWheelModifier.value) {
    return `按住${triggerLabel.value}划动，松开触发键时执行；划得太短会当作普通点击。`
  }

  const prefix = directionLabel.value
    ? `先按住${triggerLabel.value}画 ${directionLabel.value}，再滚动滚轮${wheelDirectionLabel.value}。`
    : `按住${triggerLabel.value}直接滚动滚轮${wheelDirectionLabel.value}即可触发。`
  return props.draft.executeOnWheel
    ? `${prefix}每滚动一格执行一次。`
    : `${prefix}滚轮只用于选择动作，松开触发键时执行一次。`
})
</script>

<template>
  <section class="gesture-rule-gesture-field">
    <GestureRuleField label="手势">
      <button
        type="button"
        class="gesture-rule-gesture-field__record"
        :class="{ 'is-recording': isRecording }"
        @click="$emit('record')"
      >
        <AppIcon
          name="mouse"
          class="gesture-rule-gesture-field__record-icon"
          aria-hidden="true"
        />
        <span class="gesture-rule-gesture-field__record-text">{{ recordText }}</span>
      </button>
    </GestureRuleField>

    <p class="gesture-rule-gesture-field__notice">打开此弹窗期间，手势和边缘操作会暂停，关闭后自动恢复。</p>

    <div class="gesture-rule-gesture-field__options">
      <GestureRuleField label="滚轮修饰">
        <CustomSelect
          v-model="draft.wheelModifier"
          :options="WHEEL_MODIFIER_OPTIONS"
          placeholder="选择滚轮修饰"
        />
      </GestureRuleField>
      <GestureRuleField
        v-if="hasWheelModifier"
        label="触发方式"
      >
        <CustomSelect
          v-model="wheelTrigger"
          :options="WHEEL_TRIGGER_OPTIONS"
          placeholder="选择触发方式"
        />
      </GestureRuleField>
    </div>

    <p class="gesture-rule-gesture-field__message">
      {{ hint }}
    </p>
    <ul class="gesture-rule-gesture-field__tips">
      <li>方向只支持 ↑ ↓ ← → 的组合；单独一笔可以用 ↖ ↗ ↙ ↘。</li>
      <li>绘制中点一下左键或另一个鼠标键，会一直作为这一笔的修饰。</li>
      <li>左键只能做修饰，不能起手；先按下的右键/中键决定触发键。</li>
    </ul>
    <p
      v-if="message"
      class="gesture-rule-gesture-field__message"
    >
      {{ message }}
    </p>
  </section>
</template>

<style scoped lang="scss">
.gesture-rule-gesture-field {
  display: grid;
  gap: var(--md-sys-spacing-sm);
}

.gesture-rule-gesture-field__options {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: var(--md-sys-spacing-md);
  margin-top: var(--md-sys-spacing-sm);
}

.gesture-rule-gesture-field__record {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  align-items: center;
  gap: var(--md-sys-spacing-md);
  width: 100%;
  min-height: var(--md-sys-size-field-height);
  padding: 0 var(--md-sys-spacing-lg);
  overflow: hidden;
  border: 0;
  border-bottom: 1px solid var(--md-sys-color-on-surface-variant);
  border-radius: var(--md-sys-shape-corner-extra-small) var(--md-sys-shape-corner-extra-small) 0 0;
  color: var(--md-sys-color-on-surface);
  background: var(--md-sys-color-surface-container-highest);
  font-size: var(--md-sys-typescale-body-large-size);
  line-height: var(--md-sys-typescale-body-large-line-height);
  font-weight: var(--md-sys-typescale-body-large-weight);
  text-align: left;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    border-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    box-shadow var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: color-mix(in srgb, var(--md-sys-color-on-surface) 6%, var(--md-sys-color-surface-container-highest));
  }

  &:focus-visible {
    outline: none;
    border-bottom-color: var(--md-sys-color-primary);
    box-shadow: inset 0 -2px 0 0 var(--md-sys-color-primary);
  }

  &.is-recording {
    border-bottom-color: transparent;
    color: var(--md-sys-color-on-tertiary-container);
    background: var(--md-sys-color-tertiary-container);
  }
}

.gesture-rule-gesture-field__record-text {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.gesture-rule-gesture-field__record-icon {
  width: 18px;
  height: 18px;
  flex: 0 0 auto;
  color: var(--md-sys-color-primary);
}

.gesture-rule-gesture-field__record.is-recording .gesture-rule-gesture-field__record-icon {
  color: var(--md-sys-color-on-tertiary-container);
}

.gesture-rule-gesture-field__notice {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.gesture-rule-gesture-field__message {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.gesture-rule-gesture-field__tips {
  display: grid;
  gap: 2px;
  margin: 0;
  padding-left: 1.1em;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}
</style>
