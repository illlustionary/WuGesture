<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import BaseDialog from './BaseDialog.vue'

interface WelcomeStep {
  key: 'gesture' | 'defaults' | 'modifier' | 'scope' | 'feedback'
  title: string
  lead: string
  note: string
}

const props = withDefaults(
  defineProps<{
    open?: boolean
  }>(),
  {
    open: false
  }
)

const emit = defineEmits<{
  complete: []
}>()

const steps: WelcomeStep[] = [
  {
    key: 'gesture',
    title: '按住右键，划一笔',
    lead: '按住右键向下划，松开就是「粘贴」。',
    note: '划得太短会当作普通右键单击，菜单照常弹出。'
  },
  {
    key: 'defaults',
    title: '开箱即用，这些已经配好',
    lead: '默认手势：右键 ← 返回、→ 前进、↑ 复制、↓ 粘贴、↓→ 关闭窗口、↙ 最小化、↓← Enter、↗ 最大化/还原。',
    note: '默认边缘：左上/右上角 Win+Tab、左下角 Win、右侧摩擦边任务管理器（Ctrl+Shift+Esc）、右侧滚轮调音量、顶部滚轮调亮度；都可在左侧「全局」页和「边缘操作」分组里修改或关闭。'
  },
  {
    key: 'modifier',
    title: '一笔手势，多个动作',
    lead: '按住右键划动时，点一下左键或滚动滚轮，就能给手势加修饰。',
    note: '先按下的键决定触发键；方向支持上下左右与对角线，可多笔画组合；规则里用到斜向的笔画按 8 方向精确识别，其余按正交方向宽容识别。左键只能做修饰。'
  },
  {
    key: 'scope',
    title: '同一个手势，不同范围',
    lead: '程序 › 分类 › 全局，越具体越优先。',
    note: '在「程序」页添加程序后，就能为它单独覆盖手势；多条规则共用同一条命令时，到「动作库」统一维护。'
  },
  {
    key: 'feedback',
    title: '效果看得见，也能调',
    lead: '轨迹线、手势提示和音量亮度都在「设置 > 外观&提示」里。',
    note: '觉得不跟手，就去「设置 > 应用行为 > 手势灵敏度」调整；侧栏底部的放大镜或 Ctrl+K 可以快速搜索规则与程序。'
  }
]

const stepIndex = ref(0)
const primaryButton = ref<{ $el: HTMLButtonElement } | null>(null)
const step = computed(() => steps[stepIndex.value])
const isLastStep = computed(() => stepIndex.value === steps.length - 1)

watch(
  () => props.open,
  open => {
    if (!open) {
      return
    }

    stepIndex.value = 0
    focusPrimary()
  }
)

watch(stepIndex, () => focusPrimary())

function focusPrimary() {
  nextTick(() => primaryButton.value?.$el?.focus())
}

function next() {
  if (isLastStep.value) {
    emit('complete')
    return
  }

  stepIndex.value += 1
}

function previous() {
  if (stepIndex.value > 0) {
    stepIndex.value -= 1
  }
}
</script>

<template>
  <BaseDialog
    :open="open"
    title="欢迎使用 WuGesture"
    description="五步了解手势怎么用；之后可以从侧栏底部的「?」重新查看。"
    title-id="welcome-dialog-title"
    :show-close="true"
    :show-actions="false"
    panel-class="welcome-dialog"
    @close="emit('complete')"
  >
    <div
      class="welcome-dialog__body"
      aria-live="polite"
    >
      <div class="welcome-dialog__visual">
        <svg
          v-if="step.key === 'gesture'"
          viewBox="0 0 200 140"
          aria-hidden="true"
        >
          <rect
            x="76"
            y="4"
            width="48"
            height="70"
            rx="24"
            class="wd-mouse"
          />
          <path
            d="M100 4a24 24 0 0 1 24 24v4h-24z"
            class="wd-mouse-button"
          />
          <path
            d="M100 4v28M76 32h48"
            class="wd-mouse-line"
          />
          <path
            d="M100 82v20"
            class="wd-arrow"
          />
          <path
            d="M94 96l6 7 6-7"
            class="wd-arrow"
          />
          <rect
            x="62"
            y="112"
            width="76"
            height="24"
            rx="12"
            class="wd-result"
          />
          <text
            x="100"
            y="128"
            text-anchor="middle"
            class="wd-result-text"
          >
            粘贴
          </text>
        </svg>

        <svg
          v-else-if="step.key === 'defaults'"
          viewBox="0 0 200 140"
          aria-hidden="true"
        >
          <rect
            x="26"
            y="8"
            width="148"
            height="92"
            rx="14"
            class="wd-screen"
          />
          <path
            d="M76 8h48"
            class="wd-edge"
          />
          <circle
            cx="38"
            cy="20"
            r="4.5"
            class="wd-hot"
          />
          <circle
            cx="162"
            cy="20"
            r="4.5"
            class="wd-hot"
          />
          <circle
            cx="38"
            cy="88"
            r="4.5"
            class="wd-hot"
          />
          <circle
            cx="162"
            cy="88"
            r="4.5"
            class="wd-idle"
          />
          <path
            d="M174 32v22M174 62v12"
            class="wd-edge"
          />
          <path
            d="M100 44v10M96 48l4-4 4 4"
            class="wd-arrow"
          />
          <path
            d="M100 62v10M96 68l4 4 4-4"
            class="wd-arrow"
          />
          <path
            d="M82 58h10M86 54l-4 4 4 4"
            class="wd-arrow"
          />
          <path
            d="M108 58h10M114 54l4 4-4 4"
            class="wd-arrow"
          />
          <rect
            x="52"
            y="112"
            width="96"
            height="24"
            rx="12"
            class="wd-result"
          />
          <text
            x="100"
            y="128"
            text-anchor="middle"
            class="wd-result-text"
          >
            默认配置
          </text>
        </svg>

        <svg
          v-else-if="step.key === 'modifier'"
          viewBox="0 0 200 140"
          aria-hidden="true"
        >
          <rect
            x="30"
            y="10"
            width="44"
            height="64"
            rx="22"
            class="wd-mouse"
          />
          <path
            d="M52 10a22 22 0 0 1 22 22v4H52z"
            class="wd-mouse-button"
          />
          <path
            d="M52 10v26M30 36h44"
            class="wd-mouse-line"
          />
          <text
            x="94"
            y="50"
            text-anchor="middle"
            class="wd-plus"
          >
            +
          </text>
          <rect
            x="114"
            y="10"
            width="44"
            height="64"
            rx="22"
            class="wd-mouse"
          />
          <path
            d="M114 36h22V10a22 22 0 0 0-22 22z"
            class="wd-mouse-button"
          />
          <path
            d="M136 10v26M114 36h44"
            class="wd-mouse-line"
          />
          <path
            d="M100 88v20"
            class="wd-arrow"
          />
          <path
            d="M94 102l6 7 6-7"
            class="wd-arrow"
          />
          <rect
            x="62"
            y="112"
            width="76"
            height="24"
            rx="12"
            class="wd-result"
          />
          <text
            x="100"
            y="128"
            text-anchor="middle"
            class="wd-result-text"
          >
            复制
          </text>
        </svg>

        <svg
          v-else-if="step.key === 'scope'"
          viewBox="0 0 200 140"
          aria-hidden="true"
        >
          <rect
            x="20"
            y="10"
            width="112"
            height="28"
            rx="14"
            class="wd-pill wd-pill--accent"
          />
          <text
            x="76"
            y="29"
            text-anchor="middle"
            class="wd-pill-text wd-pill-text--accent"
          >
            程序
          </text>
          <rect
            x="20"
            y="48"
            width="112"
            height="28"
            rx="14"
            class="wd-pill"
          />
          <text
            x="76"
            y="67"
            text-anchor="middle"
            class="wd-pill-text"
          >
            分类
          </text>
          <rect
            x="20"
            y="86"
            width="112"
            height="28"
            rx="14"
            class="wd-pill"
          />
          <text
            x="76"
            y="105"
            text-anchor="middle"
            class="wd-pill-text"
          >
            全局
          </text>
          <path
            d="M156 104V36"
            class="wd-arrow"
          />
          <path
            d="M150 43l6-7 6 7"
            class="wd-arrow"
          />
        </svg>

        <svg
          v-else
          viewBox="0 0 200 140"
          aria-hidden="true"
        >
          <path
            d="M16 108c26-4 24-34 50-34s24 30 50 26 26-32 60-40"
            class="wd-trail"
          />
          <rect
            x="56"
            y="12"
            width="88"
            height="26"
            rx="13"
            class="wd-result"
          />
          <text
            x="100"
            y="30"
            text-anchor="middle"
            class="wd-result-text"
          >
            粘贴
          </text>
          <rect
            x="56"
            y="116"
            width="88"
            height="8"
            rx="4"
            class="wd-track"
          />
          <rect
            x="56"
            y="116"
            width="56"
            height="8"
            rx="4"
            class="wd-track-fill"
          />
        </svg>
      </div>

      <div class="welcome-dialog__copy">
        <h4 class="welcome-dialog__title">{{ step.title }}</h4>
        <p class="welcome-dialog__lead">{{ step.lead }}</p>
        <p class="welcome-dialog__note">{{ step.note }}</p>
      </div>
    </div>

    <template #actions>
      <div class="welcome-dialog__actions">
        <AppButton
          variant="text"
          @click="emit('complete')"
        >
          跳过
        </AppButton>

        <div
          class="welcome-dialog__progress"
          aria-hidden="true"
        >
          <span
            v-for="(item, index) in steps"
            :key="item.key"
            class="welcome-dialog__dot"
            :class="{ 'is-active': index === stepIndex }"
          />
        </div>

        <AppButton
          v-if="stepIndex > 0"
          variant="outlined"
          @click="previous"
        >
          上一步
        </AppButton>
        <AppButton
          ref="primaryButton"
          @click="next"
        >
          {{ isLastStep ? '开始使用' : '下一步' }}
        </AppButton>
      </div>
    </template>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.welcome-dialog) {
  width: min(560px, calc(100vw - 36px));
}

.welcome-dialog__body {
  display: grid;
  grid-template-columns: minmax(0, 172px) minmax(0, 1fr);
  gap: var(--md-sys-spacing-xl);
  align-items: center;
}

.welcome-dialog__visual {
  display: grid;
  place-items: center;
  padding: var(--md-sys-spacing-md);
  border: 0;
  border-radius: var(--wg-dialog-block-radius);
  background: var(--wg-dialog-block-surface);

  svg {
    width: 100%;
    height: auto;
  }

  text {
    font-family: inherit;
  }
}

.welcome-dialog__copy {
  display: grid;
  gap: var(--md-sys-spacing-sm);
}

.welcome-dialog__title {
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-title-small-size);
  line-height: var(--md-sys-typescale-title-small-line-height);
  font-weight: 600;
}

.welcome-dialog__lead {
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: 1.65;
}

.welcome-dialog__note {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: 1.6;
}

.wd-mouse {
  fill: var(--md-sys-color-surface-container-lowest);
  stroke: var(--md-sys-color-outline);
  stroke-width: 1.5;
}

.wd-mouse-button {
  fill: var(--md-sys-color-primary-container);
  stroke: var(--md-sys-color-primary);
  stroke-width: 1.5;
}

.wd-mouse-line {
  fill: none;
  stroke: var(--md-sys-color-outline);
  stroke-width: 1.5;
}

.wd-screen {
  fill: var(--md-sys-color-surface-container-lowest);
  stroke: var(--md-sys-color-outline);
  stroke-width: 1.5;
}

.wd-hot {
  fill: var(--md-sys-color-primary-container);
  stroke: var(--md-sys-color-primary);
  stroke-width: 1.5;
}

.wd-idle {
  fill: var(--md-sys-color-surface-container-lowest);
  stroke: var(--md-sys-color-outline-variant);
  stroke-width: 1.5;
}

.wd-edge {
  fill: none;
  stroke: var(--md-sys-color-primary);
  stroke-width: 4;
  stroke-linecap: round;
}

.wd-plus {
  fill: var(--md-sys-color-on-surface-variant);
  font-size: 20px;
  font-weight: 700;
}

.wd-arrow {
  fill: none;
  stroke: var(--md-sys-color-primary);
  stroke-width: 2;
  stroke-linecap: round;
  stroke-linejoin: round;
}

.wd-result {
  fill: var(--md-sys-color-primary-container);
  stroke: var(--md-sys-color-primary);
  stroke-width: 1;
}

.wd-result-text {
  fill: var(--md-sys-color-on-primary-container);
  font-size: 12px;
  font-weight: 600;
}

.wd-pill {
  fill: var(--md-sys-color-surface-container-lowest);
  stroke: var(--md-sys-color-outline-variant);
  stroke-width: 1;
}

.wd-pill--accent {
  fill: var(--md-sys-color-primary-container);
  stroke: var(--md-sys-color-primary);
}

.wd-pill-text {
  fill: var(--md-sys-color-on-surface-variant);
  font-size: 12px;
  font-weight: 600;
}

.wd-pill-text--accent {
  fill: var(--md-sys-color-on-primary-container);
}

.wd-trail {
  fill: none;
  stroke: var(--md-sys-color-primary);
  stroke-width: 3;
  stroke-linecap: round;
}

.wd-track {
  fill: var(--md-sys-color-outline-variant);
}

.wd-track-fill {
  fill: var(--md-sys-color-primary);
}

.welcome-dialog__actions {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  width: 100%;
}

.welcome-dialog__progress {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
  margin: 0 auto;
}

.welcome-dialog__dot {
  width: 6px;
  height: 6px;
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-outline-variant);
  transition:
    width var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized),
    background-color var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized);

  &.is-active {
    width: 18px;
    background: var(--md-sys-color-primary);
  }
}

@media (max-width: 520px) {
  .welcome-dialog__body {
    grid-template-columns: minmax(0, 1fr);
    gap: var(--md-sys-spacing-lg);
  }

  .welcome-dialog__copy {
    text-align: center;
  }
}
</style>
