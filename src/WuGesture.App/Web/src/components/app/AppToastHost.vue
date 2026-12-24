<script setup lang="ts">
import AppIcon from '@/components/ui/AppIcon.vue'
import { useAppToast, type AppToastTone } from '@/composables/useAppToast'

const { toasts, dismiss, pause, resume } = useAppToast()

const TOAST_ICON_NAMES: Record<AppToastTone, string> = {
  success: 'check',
  error: 'ban',
  info: 'info'
}
</script>

<template>
  <div
    class="app-toast-host"
    aria-live="polite"
    aria-atomic="false"
    data-app-toast-host
  >
    <TransitionGroup
      name="app-toast"
      tag="div"
      class="app-toast-host__stack"
    >
      <div
        v-for="toast in toasts"
        :key="toast.id"
        class="app-toast"
        :class="`app-toast--${toast.tone}`"
        :role="toast.tone === 'error' ? 'alert' : 'status'"
        :data-app-toast="toast.tone"
        @mouseenter="pause(toast.id)"
        @mouseleave="resume(toast.id)"
        @click="dismiss(toast.id)"
      >
        <span
          class="app-toast__icon"
          aria-hidden="true"
        >
          <AppIcon
            :name="TOAST_ICON_NAMES[toast.tone]"
            :size="16"
          />
        </span>
        <span class="app-toast__message">{{ toast.message }}</span>
        <button
          type="button"
          class="app-toast__close"
          aria-label="关闭提示"
          @click.stop="dismiss(toast.id)"
        >
          <AppIcon
            name="close"
            :size="16"
          />
        </button>
      </div>
    </TransitionGroup>
  </div>
</template>

<style scoped lang="scss">
.app-toast-host {
  position: fixed;
  top: var(--wg-toast-offset-top);
  right: 0;
  left: 0;
  z-index: 60;
  display: flex;
  justify-content: center;
  padding: 0 var(--md-sys-spacing-lg);
  pointer-events: none;
}

.app-toast-host__stack {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: var(--wg-toast-gap);
  width: 100%;
  max-width: var(--wg-toast-max-width);
}

.app-toast {
  display: flex;
  align-items: center;
  gap: var(--wg-toast-gap);
  width: fit-content;
  max-width: 100%;
  min-height: 48px;
  padding: var(--wg-toast-padding-block) var(--wg-toast-padding-inline);
  border: var(--wg-toast-border-width) solid var(--wg-toast-border-color);
  border-radius: var(--wg-toast-radius);
  background: var(--wg-toast-surface);
  box-shadow: var(--wg-toast-shadow);
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  cursor: pointer;
  pointer-events: auto;
}

.app-toast__icon {
  display: grid;
  flex: 0 0 auto;
  place-items: center;
  width: var(--wg-toast-icon-size);
  height: var(--wg-toast-icon-size);
  border-radius: var(--md-sys-shape-corner-full);
}

.app-toast--success .app-toast__icon {
  background: var(--md-sys-color-success-container);
  color: var(--md-sys-color-on-success-container);
}

.app-toast--error .app-toast__icon {
  background: var(--md-sys-color-error-container);
  color: var(--md-sys-color-on-error-container);
}

.app-toast--info .app-toast__icon {
  background: var(--md-sys-color-primary-container);
  color: var(--md-sys-color-on-primary-container);
}

.app-toast__message {
  min-width: 0;
  overflow-wrap: anywhere;
}

.app-toast__close {
  display: grid;
  flex: 0 0 auto;
  place-items: center;
  width: var(--wg-toast-close-size);
  height: var(--wg-toast-close-size);
  padding: 0;
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: color-mix(in srgb, var(--md-sys-color-on-surface) 8%, transparent);
    color: var(--md-sys-color-on-surface);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset-inset);
  }
}

.app-toast-enter-active,
.app-toast-leave-active {
  transition:
    opacity var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized-decelerate),
    transform var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized-decelerate);
}

.app-toast-enter-from,
.app-toast-leave-to {
  opacity: 0;
  transform: translateY(-8px) scale(0.98);
}

.app-toast-leave-active {
  pointer-events: none;
}

.app-toast-move {
  transition: transform var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard);
}
</style>
