<script setup lang="ts">
import SidebarAppStatus from '@/components/sidebar/SidebarAppStatus.vue'
import SidebarAboutLink from '@/components/sidebar/SidebarAboutLink.vue'
import SidebarApplicationSection from '@/components/sidebar/SidebarApplicationSection.vue'
import SidebarBackupLink from '@/components/sidebar/SidebarBackupLink.vue'
import SidebarCategorySection from '@/components/sidebar/SidebarCategorySection.vue'
import SidebarEdgeSection from '@/components/sidebar/SidebarEdgeSection.vue'
import SidebarFixedNavigation from '@/components/sidebar/SidebarFixedNavigation.vue'
import SidebarFooter from '@/components/sidebar/SidebarFooter.vue'
import SidebarSettingsSection from '@/components/sidebar/SidebarSettingsSection.vue'
import { useSidebarOverlay } from '@/composables/useSidebarOverlay'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import type { ThemeMode } from '@/theme/scheme'

const props = withDefaults(
  defineProps<{
    isDarkTheme?: boolean
    themeMode?: ThemeMode
  }>(),
  {
    isDarkTheme: false,
    themeMode: 'system'
  }
)

const emit = defineEmits<{
  'open-help': []
  'open-search': []
  'open-category-dialog': []
  'open-category-rename': [category: unknown]
  'delete-category': [name: string]
  'open-app-picker': []
  'open-app-rename': [app: unknown]
  'delete-app': [name: string]
  'cycle-theme': []
}>()

const rulesStore = useGestureEditorContext()
const {
  isCollapsed,
  isInLayout,
  isCollapsing,
  isOverlayMounted,
  isOverlayVisible,
  isSidebarVisible,
  isSidebarHidden,
  showOverlay,
  hideOverlay,
  toggleSidebar,
  completeTransition
} = useSidebarOverlay(rulesStore)
</script>

<template>
  <aside
    class="app-sidebar"
    :class="{
      'is-collapsed': isCollapsed,
      'is-collapsing': isCollapsing,
      'is-detached': !isInLayout,
      'is-overlay-mounted': isOverlayMounted,
      'is-overlay-visible': isOverlayVisible
    }"
    :aria-hidden="isSidebarHidden"
    :inert="isSidebarHidden"
    @pointerenter="showOverlay"
    @pointerleave="hideOverlay"
    @transitionend.self="completeTransition"
  >
    <SidebarAppStatus />
    <nav
      class="app-sidebar__nav"
      aria-label="应用页面"
    >
      <SidebarFixedNavigation
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
      />
      <SidebarCategorySection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
        @open-create="emit('open-category-dialog')"
        @open-rename="emit('open-category-rename', $event)"
        @delete="emit('delete-category', $event)"
      />
      <SidebarApplicationSection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
        @open-picker="emit('open-app-picker')"
        @open-rename="emit('open-app-rename', $event)"
        @delete="emit('delete-app', $event)"
      />
      <SidebarEdgeSection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
      />
      <SidebarSettingsSection
        :is-sidebar-hidden="isSidebarHidden"
        :is-sidebar-visible="isSidebarVisible"
      />
      <SidebarBackupLink :is-sidebar-hidden="isSidebarHidden" />
      <SidebarAboutLink :is-sidebar-hidden="isSidebarHidden" />
    </nav>
    <SidebarFooter
      :is-collapsed="isCollapsed"
      :is-dark-theme="props.isDarkTheme"
      :theme-mode="props.themeMode"
      @open-help="emit('open-help')"
      @open-search="emit('open-search')"
      @cycle-theme="emit('cycle-theme')"
      @toggle-sidebar="toggleSidebar"
    />
  </aside>
</template>

<style lang="scss">
.app-sidebar {
  display: flex;
  flex: 0 0 var(--md-sys-size-sidebar-width);
  flex-direction: column;
  min-width: var(--md-sys-size-sidebar-width);
  height: 100%;
  padding: var(--md-sys-spacing-md);
  border-right: var(--wg-sidebar-border-width) solid var(--wg-sidebar-border-color);
  background: var(--wg-sidebar-surface);
  transition:
    opacity var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard),
    transform var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard);

  &.is-collapsing {
    opacity: 0;
    pointer-events: none;
    transform: translateX(var(--wg-sidebar-collapse-shift));
  }

  &.is-detached {
    position: fixed;
    z-index: 30;
    inset: 0 auto 0 0;
    width: var(--md-sys-size-sidebar-width);
    min-width: var(--md-sys-size-sidebar-width);
    visibility: hidden;
    opacity: 0;
    pointer-events: none;
    transform: translateX(var(--wg-sidebar-collapse-shift));
    will-change: transform, opacity;
    transition:
      opacity var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-emphasized-decelerate),
      transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-emphasized-decelerate);
  }

  &.is-overlay-mounted {
    visibility: visible;
  }

  &.is-overlay-visible {
    opacity: 1;
    pointer-events: auto;
    transform: translateX(0);
  }
}

.app-sidebar__nav {
  display: flex;
  min-height: 0;
  flex: 1 1 auto;
  flex-direction: column;
  gap: var(--md-sys-spacing-xs);
  padding: 0 var(--md-sys-spacing-xs);
  overflow-y: auto;
  scrollbar-width: thin;

  /* Only the navigation itself scrolls: every section keeps its natural height instead of being
     squeezed by the flex container, so an expanded program list never gets its own scrollbar. */
  > * {
    flex: 0 0 auto;
  }

  > .hover-bubble-trigger {
    display: flex;
    width: 100%;
  }
}

/* NavigationDrawer 一级项：48 高、full 圆角、激活 secondaryContainer 胶囊。 */
.app-sidebar__item,
.sidebar-group__head {
  position: relative;
  display: flex;
  align-items: center;
  gap: var(--wg-sidebar-item-gap);
  width: 100%;
  min-height: var(--wg-sidebar-item-height);
  padding: 0 var(--wg-sidebar-item-padding-inline);
  border: 0;
  border-radius: var(--wg-sidebar-item-radius);
  color: var(--md-sys-color-on-surface-variant);
  font-family: inherit;
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
  text-decoration: none;
  background: transparent;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    color: var(--md-sys-color-on-surface);
    background: var(--wg-sidebar-item-hover-surface);
  }

  &:focus-visible {
    outline-offset: -2px;
  }

  &.is-active {
    color: var(--wg-sidebar-item-active-color);
    background: var(--wg-sidebar-item-active-surface);
  }
}

.app-sidebar__item-icon {
  width: var(--wg-sidebar-item-icon-size);
  height: var(--wg-sidebar-item-icon-size);
  flex: 0 0 auto;
  fill: none;
}

.sidebar-group {
  display: grid;
  gap: var(--wg-sidebar-group-gap);
}

.sidebar-group__title {
  min-width: 0;
  flex: 1;
  text-align: left;
}

.sidebar-group__chevron {
  width: var(--wg-sidebar-chevron-size);
  height: var(--wg-sidebar-chevron-size);
  margin-right: var(--wg-sidebar-chevron-margin);
  border-right: var(--wg-sidebar-chevron-border-width) solid currentColor;
  border-bottom: var(--wg-sidebar-chevron-border-width) solid currentColor;
  transform: rotate(45deg) translateY(-2px);
  transition: transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.sidebar-group.is-expanded .sidebar-group__chevron {
  transform: rotate(225deg) translate(-1px, -1px);
}

.sidebar-group.is-active .sidebar-group__head {
  color: var(--md-sys-color-on-surface);
  background: transparent;

  &:hover {
    background: var(--wg-sidebar-item-hover-surface);
  }
}

.sidebar-group__body {
  display: grid;
  gap: var(--wg-sidebar-group-gap);
  padding: var(--wg-sidebar-group-body-padding);
}

.sidebar-group__toolbar {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
  padding: var(--wg-sidebar-toolbar-padding);
}

.sidebar-group__search {
  display: flex;
  min-width: 0;
  flex: 1;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-height: var(--wg-sidebar-search-height);
  padding: 0 var(--md-sys-spacing-md);
  /* 1px 描边用内嵌阴影绘制：与紧凑档 32 高同高时不额外占位，输入框可撑满 32 */
  border-radius: var(--wg-sidebar-search-radius);
  background: var(--wg-sidebar-search-surface);
  box-shadow: inset 0 0 0 var(--wg-sidebar-border-width) var(--wg-sidebar-search-border-color);
  color: var(--md-sys-color-on-surface-variant);
  transition:
    box-shadow var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:focus-within {
    background: var(--wg-sidebar-search-focus-surface);
    box-shadow: inset 0 0 0 var(--wg-sidebar-border-width) var(--wg-sidebar-search-focus-border-color);
  }

  svg {
    width: var(--wg-sidebar-search-icon-size);
    height: var(--wg-sidebar-search-icon-size);
    flex: 0 0 auto;
    fill: none;
    stroke: currentColor;
  }

  input {
    width: 100%;
    min-width: 0;
    min-height: var(--wg-sidebar-search-input-height);
    padding: 0;
    border: 0;
    outline: 0;
    background: transparent;
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
  }
}

.sidebar-group__action {
  min-width: var(--wg-sidebar-toolbar-action-size);
  min-height: var(--wg-sidebar-toolbar-action-size);
}

.sidebar-group__children {
  display: grid;
  gap: var(--wg-sidebar-group-gap);
}

.sidebar-child {
  display: flex;
  align-items: center;
  min-width: 0;
  border-radius: var(--wg-sidebar-child-radius);
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover,
  &:focus-within {
    background: var(--wg-sidebar-child-hover-surface);
  }
}

.sidebar-child__link {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-width: 0;
  flex: 1;
  min-height: var(--wg-sidebar-child-height);
  padding: 0 var(--md-sys-spacing-md);
  border-radius: var(--wg-sidebar-child-radius);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  text-decoration: none;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    color: var(--md-sys-color-on-surface);
  }

  &:focus-visible {
    outline-offset: -2px;
  }

  &.is-active {
    color: var(--wg-sidebar-item-active-color);
    background: var(--wg-sidebar-item-active-surface);
    font-weight: var(--md-sys-typescale-label-large-weight);
  }
}

.sidebar-child__icon {
  display: grid;
  width: var(--wg-sidebar-child-icon-size);
  height: var(--wg-sidebar-child-icon-size);
  flex: 0 0 auto;
  place-items: center;
  border-radius: var(--wg-sidebar-child-icon-radius);
  background: var(--wg-sidebar-child-icon-surface);
  color: var(--wg-sidebar-child-icon-color);
  font-size: var(--wg-sidebar-child-icon-font-size);
  font-weight: var(--wg-sidebar-child-icon-font-weight);
}

.sidebar-child__svg-icon {
  /* 24 容器内收进图标 20 档，与图片类程序图标（.app-icon 24）视觉大小一致 */
  padding: calc((var(--wg-sidebar-child-icon-size) - var(--wg-icon-size-md)) / 2);
  fill: none;
}

.sidebar-child__copy {
  display: grid;
  min-width: 0;
  gap: var(--wg-sidebar-child-copy-gap);
}

.sidebar-child__label,
.sidebar-child__meta {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.sidebar-child__meta {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
}

.sidebar-child__delete {
  margin-right: var(--wg-sidebar-child-action-gap);
  opacity: var(--wg-sidebar-child-action-hidden-opacity);
  transition: opacity var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.sidebar-child:hover .sidebar-child__delete,
.sidebar-child:focus-within .sidebar-child__delete,
.sidebar-child:has(.sidebar-child__link.is-active) .sidebar-child__delete {
  opacity: var(--wg-sidebar-child-action-visible-opacity);
}

.sidebar-group__empty {
  padding: var(--wg-sidebar-empty-padding);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
}

.app-sidebar__footer {
  display: flex;
  justify-content: space-between;
  margin-top: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-xs) 0 0;
}

.app-sidebar__footer-actions,
.app-sidebar__footer-controls {
  display: flex;
  gap: var(--wg-sidebar-footer-gap);
}

.app-sidebar__collapse,
.app-sidebar__theme,
.app-sidebar__search,
.app-sidebar__help {
  display: grid;
  width: var(--wg-sidebar-action-size);
  height: var(--wg-sidebar-action-size);
  place-items: center;
  border: 0;
  border-radius: var(--wg-sidebar-item-radius);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    color: var(--md-sys-color-on-surface);
    background: var(--wg-sidebar-item-hover-surface);
  }

  &:focus-visible {
    outline-offset: -2px;
  }

  svg {
    width: var(--wg-sidebar-action-icon-size);
    height: var(--wg-sidebar-action-icon-size);
    fill: none;
    stroke: currentColor;
  }
}

.app-sidebar__help {
  font-size: var(--wg-sidebar-help-font-size);
  font-weight: var(--wg-sidebar-help-font-weight);
  line-height: var(--wg-sidebar-help-line-height);
}

.app-sidebar.is-collapsed .app-sidebar__collapse svg {
  transform: rotate(180deg);
}
</style>
