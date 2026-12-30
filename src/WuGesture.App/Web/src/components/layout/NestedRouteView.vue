<script setup>
import { computed } from 'vue'
import { RouterView, useRoute } from 'vue-router'
import { resolveNestedRouteTransitionName, resolveNestedRouteViewKey } from '@/router/routeTransition'

const route = useRoute()
const transitionName = computed(() => resolveNestedRouteTransitionName(route))
</script>

<template>
  <RouterView v-slot="{ Component, route: viewRoute }">
    <div
      v-if="transitionName"
      class="nested-route-frame"
    >
      <Transition :name="transitionName">
        <div
          :key="resolveNestedRouteViewKey(viewRoute)"
          class="nested-route-view"
        >
          <component :is="Component" />
        </div>
      </Transition>
    </div>
    <component
      v-else
      :is="Component"
    />
  </RouterView>
</template>

<style scoped lang="scss">
.nested-route-frame {
  position: relative;
  display: flex;
  flex: 1 1 auto;
  align-items: flex-start;
  width: 100%;
  min-height: 100%;
  /* 过渡期间以 surface 铺底，避免页面透明处露出外层内容。 */
  background: var(--md-sys-color-surface);
}

.nested-route-view {
  display: flex;
  flex: 1 1 auto;
  align-items: flex-start;
  width: 100%;
  min-height: 100%;
}

/* M3 FadeForwards 风格设置子页过渡：新页自右侧偏移位置滑入并淡入（前 75% 时间完成淡入），
   旧页向右移动并快速淡出（前 25% 时间完成淡出）。 */
.settings-fade-forwards-enter-active {
  position: relative;
  z-index: 1;
  transition:
    opacity var(--md-sys-motion-duration-route-fade-in) var(--md-sys-motion-easing-emphasized),
    transform var(--md-sys-motion-duration-route-fade) var(--md-sys-motion-easing-emphasized);
}

.settings-fade-forwards-leave-active {
  position: absolute;
  inset: 0;
  z-index: 0;
  width: 100%;
  pointer-events: none;
  transition:
    opacity var(--md-sys-motion-duration-route-fade-out) var(--md-sys-motion-easing-emphasized),
    transform var(--md-sys-motion-duration-route-fade) var(--md-sys-motion-easing-emphasized);
}

.settings-fade-forwards-enter-from {
  opacity: 0;
  transform: translateX(var(--md-sys-motion-route-fade-offset));
}

.settings-fade-forwards-leave-to {
  opacity: 0;
  transform: translateX(var(--md-sys-motion-route-fade-offset));
}
</style>
