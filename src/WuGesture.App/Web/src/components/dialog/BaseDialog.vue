<script setup lang="ts">
import { ref, watch } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import { useModalFocusTrap } from '@/composables/useModalFocusTrap'

type ClassBinding = string | unknown[] | Record<string, unknown>

const props = withDefaults(
  defineProps<{
    open: boolean
    title: string
    description?: string
    titleId: string
    showHead?: boolean
    showClose?: boolean
    closeOnMask?: boolean
    showActions?: boolean
    cancelText?: string
    confirmText?: string
    confirmTone?: 'primary' | 'danger'
    confirmDisabled?: boolean
    keepMounted?: boolean
    backdropClass?: ClassBinding
    panelClass?: ClassBinding
  }>(),
  {
    description: '',
    showHead: true,
    showClose: false,
    closeOnMask: true,
    showActions: true,
    cancelText: '取消',
    confirmText: '确认',
    confirmTone: 'primary',
    confirmDisabled: false,
    keepMounted: false,
    backdropClass: '',
    panelClass: ''
  }
)

const emit = defineEmits<{
  close: []
  confirm: []
}>()

const panel = ref<HTMLElement | null>(null)
const focusTrap = useModalFocusTrap({
  container: panel,
  isOpen: () => props.open
})

watch(
  () => props.open,
  open => {
    if (open) {
      focusTrap.activate()
      return
    }

    focusTrap.deactivate()
  },
  { immediate: true }
)

function closeFromMask(event: PointerEvent) {
  if (props.closeOnMask && event.target === event.currentTarget) {
    emit('close')
  }
}
</script>

<template>
  <Transition name="base-dialog">
    <div
      v-if="keepMounted || open"
      v-show="open"
      class="base-dialog__backdrop"
      :class="backdropClass"
      @pointerdown="closeFromMask"
    >
      <section
        ref="panel"
        class="base-dialog__panel"
        :class="panelClass"
        role="dialog"
        aria-modal="true"
        :aria-labelledby="titleId"
        tabindex="-1"
        @keydown.esc.prevent="emit('close')"
      >
        <header
          v-if="showHead"
          class="base-dialog__head"
        >
          <div class="base-dialog__heading">
            <h3 :id="titleId">{{ title }}</h3>
            <p v-if="description">{{ description }}</p>
          </div>
          <slot name="header-action">
            <IconActionButton
              v-if="showClose"
              icon="close"
              label="关闭"
              class="base-dialog__close"
              tone="muted"
              @click="emit('close')"
            />
          </slot>
        </header>

        <div class="base-dialog__body">
          <slot />
        </div>

        <footer
          v-if="showActions || $slots.actions"
          class="base-dialog__actions"
        >
          <slot name="actions">
            <AppButton
              variant="text"
              @click="emit('close')"
            >
              {{ cancelText }}
            </AppButton>
            <AppButton
              :variant="confirmTone === 'danger' ? 'danger' : 'filled'"
              :disabled="confirmDisabled"
              @click="emit('confirm')"
            >
              {{ confirmText }}
            </AppButton>
          </slot>
        </footer>
      </section>
    </div>
  </Transition>
</template>

<style scoped lang="scss">
.base-dialog__backdrop {
  position: fixed;
  inset: 0;
  z-index: 20;
  display: grid;
  place-items: center;
  padding: var(--wg-dialog-backdrop-padding);
  background: var(--wg-dialog-scrim);
}

.base-dialog__panel {
  display: flex;
  flex-direction: column;
  width: var(--wg-dialog-width);
  max-height: var(--wg-dialog-max-height);
  /* 面板自身不滚，改由正文区滚动，保证底栏按钮在矮视口下始终可见。 */
  overflow: hidden;
  padding: var(--wg-dialog-padding);
  border: var(--wg-dialog-border-width) solid var(--wg-dialog-border-color);
  border-radius: var(--wg-dialog-radius);
  background: var(--wg-dialog-surface);
  box-shadow: var(--md-sys-elevation-level3);

  /* 面板只作为程序初始焦点容器，不显示焦点环；聚焦到内部控件时仍按全局规则显示。 */
  &:focus,
  &:focus-visible {
    outline: none;
  }
}

.base-dialog__head {
  display: flex;
  flex: 0 0 auto;
  align-items: flex-start;
  justify-content: space-between;
  gap: var(--wg-dialog-head-gap);
}

.base-dialog__heading {
  min-width: 0;

  h3 {
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-title-large-size);
    line-height: var(--md-sys-typescale-title-large-line-height);
    font-weight: var(--md-sys-typescale-title-large-weight);
  }

  p {
    margin-top: var(--wg-dialog-description-gap);
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
  }
}

:deep(.base-dialog__close) {
  flex: 0 0 auto;
  color: var(--wg-dialog-close-color);
}

.base-dialog__body {
  min-width: 0;
  min-height: 0;
  margin-top: var(--wg-dialog-body-gap);
  overflow-y: auto;
  overscroll-behavior: contain;
}

.base-dialog__actions {
  display: flex;
  flex: 0 0 auto;
  align-items: center;
  justify-content: flex-end;
  gap: var(--wg-dialog-actions-gap);
  margin-top: var(--wg-dialog-actions-margin-top);
}

.base-dialog-enter-active,
.base-dialog-leave-active {
  transition: background-color var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized-decelerate);

  .base-dialog__panel {
    transition:
      opacity var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized-decelerate),
      transform var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized-decelerate);
  }
}

.base-dialog-enter-from,
.base-dialog-leave-to {
  background: transparent;

  .base-dialog__panel {
    opacity: 0;
    transform: translateY(-16px);
  }
}
</style>
