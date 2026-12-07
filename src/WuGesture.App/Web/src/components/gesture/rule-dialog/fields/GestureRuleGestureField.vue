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
  <section
    class="gesture-rule-gesture-field"
    aria-labelledby="gesture-dialog-gesture-label"
  >
    <div class="gesture-rule-gesture-field__header">
      <span
        id="gesture-dialog-gesture-label"
        class="gesture-rule-gesture-field__label"
        >手势</span
      >
    </div>

    <div class="gesture-rule-gesture-field__control">
      <div class="gesture-rule-gesture-field__value">
        <span
          v-if="directionLabel"
          class="gesture-rule-gesture-field__keys"
        >
          <span class="keycap keycap--subtle">{{ primaryButtonLabel }}</span>
          <span
            v-for="(symbol, index) in directionSymbols"
            :key="`direction-${index}`"
            class="keycap keycap--subtle gesture-rule-gesture-field__direction"
            >{{ symbol }}</span
          >
          <span
            v-for="label in modifierButtonLabels"
            :key="`modifier-${label}`"
            class="keycap keycap--subtle"
            >{{ label }}</span
          >
        </span>
        <strong
          v-if="!directionLabel"
          class="is-empty"
        >
          {{ hasWheelModifier ? '未录制方向手势' : '尚未录制' }}
        </strong>
      </div>
      <button
        type="button"
        class="gesture-rule-gesture-field__record"
        :class="{ 'is-recording': isRecording }"
        @click="$emit('record')"
      >
        <AppIcon
          name="record"
          class="gesture-rule-gesture-field__record-icon"
          aria-hidden="true"
        />
        <span>{{ isRecording ? '停止录制' : directionLabel ? '重新录制' : '录制手势' }}</span>
      </button>
    </div>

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

.gesture-rule-gesture-field__header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.gesture-rule-gesture-field__label {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
}

.gesture-rule-gesture-field__options {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: var(--md-sys-spacing-md);
  margin-top: var(--md-sys-spacing-sm);
}

.gesture-rule-gesture-field__control {
  display: flex;
  align-items: center;
  min-height: var(--md-sys-size-field-height);
  overflow: hidden;
  border: 1px solid var(--md-sys-color-outline-variant);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container);
}

.gesture-rule-gesture-field__value {
  display: flex;
  flex: 1 1 auto;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-width: 0;
  padding: 0 var(--md-sys-spacing-lg);
  overflow: hidden;

  strong {
    min-width: 0;
    overflow: hidden;
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
    text-overflow: ellipsis;
    white-space: nowrap;

    &.is-empty {
      color: var(--md-sys-color-on-surface-variant);
      font-weight: 500;
    }
  }
}

.gesture-rule-gesture-field__keys {
  display: inline-flex;
  flex: 0 0 auto;
  align-items: center;
  gap: 6px;
}

.gesture-rule-gesture-field__direction {
  font-size: 14px;
}

.gesture-rule-gesture-field__record {
  display: flex;
  align-self: stretch;
  align-items: center;
  justify-content: center;
  gap: var(--md-sys-spacing-sm);
  min-width: 128px;
  padding: 0 var(--md-sys-spacing-lg);
  border: 0;
  border-left: 1px solid color-mix(in srgb, var(--md-sys-color-outline-variant) 60%, transparent);
  background: transparent;
  color: var(--md-sys-color-primary);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: color-mix(in srgb, var(--md-sys-color-primary) 12%, transparent);
  }

  &.is-recording {
    background: var(--md-sys-color-tertiary-container);
    color: var(--md-sys-color-on-tertiary-container);
  }
}

.gesture-rule-gesture-field__record-icon {
  width: 16px;
  height: 16px;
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

@media (max-width: 720px) {
  .gesture-rule-gesture-field__control {
    flex-direction: column;

    .gesture-rule-gesture-field__value {
      width: 100%;
      min-height: 40px;
    }

    .gesture-rule-gesture-field__record {
      width: 100%;
      min-height: 40px;
      border-top: 1px solid color-mix(in srgb, var(--md-sys-color-outline-variant) 60%, transparent);
      border-left: 0;
    }
  }
}
</style>
