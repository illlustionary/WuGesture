<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter, RouterView } from 'vue-router'
import AppSidebar from '@/components/sidebar/AppSidebar.vue'
import AppGlobalDialogs from '@/components/app/AppGlobalDialogs.vue'
import OverlayAppearanceEditor from '@/components/overlay/OverlayAppearanceEditor.vue'
import { useAppearanceTheme } from '@/composables/useAppearanceTheme'
import { useExistingProgramPicker } from '@/composables/useExistingProgramPicker'
import { useGestureEditorEventListeners } from '@/composables/useGestureEditorEventListeners'
import { useQuickSearch } from '@/composables/useQuickSearch'
import { useSidebarScopeActions } from '@/composables/useSidebarScopeActions'
import { useUiReadyNotification } from '@/composables/useUiReadyNotification'
import { useWelcomeFlow } from '@/composables/useWelcomeFlow'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorNavigation } from '@/gestureEditor/modules/useGestureEditorNavigation'
import { useGestureEditorOverlayStore } from '@/gestureEditor/stores/useGestureEditorOverlayStore'

const overlay = useGestureEditorOverlayStore()
const route = useRoute()
const router = useRouter()
useGestureEditorEventListeners(router)
const editor = useGestureEditorContext()
const navigation = useGestureEditorNavigation()
const { isDarkTheme, themeMode, cycleTheme } = useAppearanceTheme(editor)
const quickSearch = useQuickSearch()
const routeOrder = ['global', 'category', 'app', 'edge', 'exclusions', 'settings', 'about']
const transitionDirection = ref('right')
const routeTransitionName = computed(() =>
  transitionDirection.value === 'right' ? 'route-slide-right' : 'route-slide-left'
)

const { helpOpen, welcomeOpen, openHelp, completeWelcome, replayWelcome, closeForRouteChange } = useWelcomeFlow({
  editor
})

const {
  open: existingProgramPickerOpen,
  programs: existingPrograms,
  disabledNames: existingProgramDisabledNames,
  disabledLabel: existingProgramDisabledLabel,
  showOption: showExistingProgramOption,
  openPicker: openExistingProgramPicker,
  close: closeExistingProgramPicker,
  select: selectExistingProgram
} = useExistingProgramPicker({ editor, overlay })

const {
  categoryDraft,
  categoryDialogOpen,
  categoryRenameDraft,
  categoryRenameDialogOpen,
  appRenameDialogOpen,
  appRenameDraft,
  closeAppRenameDialog,
  closeCategoryDialog,
  closeCategoryRenameDialog,
  confirmSidebarAppRename,
  confirmSidebarCategory,
  confirmSidebarCategoryRename,
  openAppRenameDialog,
  openCategoryDialog,
  openCategoryRenameDialog,
  openSidebarAppPicker,
  removeSidebarApp,
  removeSidebarCategory
} = useSidebarScopeActions({ editor, route })

editor.initialize()
useUiReadyNotification({ editor, router })

function closeApplicationPicker() {
  closeExistingProgramPicker()
  overlay.closeApplicationPicker()
}

// 全局弹窗挂在 App 上，路由切换时不会随页面卸载；侧栏层级高于弹窗遮罩，用户可以在弹窗打开时
// 切换页面，因此这里在路径变化时统一关闭这些弹窗。更新弹窗属于全局更新流程，不在此处关闭。
function closeRouteDialogs() {
  closeExistingProgramPicker()
  overlay.dismissPendingActionRemoval()

  if (overlay.applicationPickerOpen) {
    overlay.closeApplicationPicker()
  }

  if (overlay.gestureEditorOpen) {
    overlay.closeGestureEditor()
  }

  if (editor.state.overlayAppearanceEditorOpen) {
    editor.closeOverlayAppearanceEditor()
  }

  if (quickSearch.isOpen) {
    quickSearch.close()
  }

  closeForRouteChange()

  if (categoryDialogOpen.value) {
    closeCategoryDialog()
  }

  // 重命名弹窗与路由无关：双击侧栏项打开它时，双击本身可能顺带触发一次导航，
  // 这里若关闭会把刚出现的弹窗立刻收掉（表现为一闪而过）。
}

watch(
  () => route.path,
  (nextPath, previousPath) => {
    closeRouteDialogs()

    const nextIndex = routeOrder.indexOf(navigation.getRouteGroup(nextPath))
    const previousIndex = routeOrder.indexOf(navigation.getRouteGroup(previousPath))

    if (nextIndex === -1 || previousIndex === -1 || nextIndex === previousIndex) {
      transitionDirection.value = 'right'
      return
    }

    transitionDirection.value = nextIndex > previousIndex ? 'right' : 'left'
  }
)
</script>

<template>
  <div class="app-shell">
    <div class="app-shell__body">
      <AppSidebar
        :is-dark-theme="isDarkTheme"
        :theme-mode="themeMode"
        @open-search="quickSearch.open"
        @open-help="openHelp"
        @open-category-dialog="openCategoryDialog"
        @open-category-rename="openCategoryRenameDialog"
        @delete-category="removeSidebarCategory"
        @open-app-picker="openSidebarAppPicker"
        @open-app-rename="openAppRenameDialog"
        @delete-app="removeSidebarApp"
        @cycle-theme="cycleTheme"
      />

      <main class="app-shell__content">
        <RouterView v-slot="{ Component, route: viewRoute }">
          <div class="route-transition-frame">
            <Transition :name="routeTransitionName">
              <div
                :key="String(viewRoute.name ?? viewRoute.path)"
                class="app-route-view"
              >
                <component :is="Component" />
              </div>
            </Transition>
          </div>
        </RouterView>
      </main>
    </div>

    <AppGlobalDialogs
      :quick-search="quickSearch"
      :help-open="helpOpen"
      :welcome-open="welcomeOpen"
      :show-existing-program-option="showExistingProgramOption"
      :existing-program-picker-open="existingProgramPickerOpen"
      :existing-programs="existingPrograms"
      :existing-program-disabled-names="existingProgramDisabledNames"
      :existing-program-disabled-label="existingProgramDisabledLabel"
      :category-draft="categoryDraft"
      :category-dialog-open="categoryDialogOpen"
      :category-rename-draft="categoryRenameDraft"
      :category-rename-dialog-open="categoryRenameDialogOpen"
      :app-rename-draft="appRenameDraft"
      :app-rename-dialog-open="appRenameDialogOpen"
      @close-application-picker="closeApplicationPicker"
      @open-existing-program-picker="openExistingProgramPicker"
      @close-existing-program-picker="closeExistingProgramPicker"
      @select-existing-program="selectExistingProgram"
      @complete-welcome="completeWelcome"
      @close-help="closeForRouteChange"
      @replay-welcome="replayWelcome"
      @close-category-dialog="closeCategoryDialog"
      @confirm-category="confirmSidebarCategory"
      @close-category-rename-dialog="closeCategoryRenameDialog"
      @confirm-category-rename="confirmSidebarCategoryRename"
      @close-app-rename-dialog="closeAppRenameDialog"
      @confirm-app-rename="confirmSidebarAppRename"
      @update:category-draft="categoryDraft = $event"
      @update:category-rename-draft="categoryRenameDraft = $event"
      @update:app-rename-draft="appRenameDraft = $event"
    />

    <OverlayAppearanceEditor
      :open="editor.state.overlayAppearanceEditorOpen"
      :initial-target="editor.state.overlayAppearanceEditorTarget"
      @close="editor.closeOverlayAppearanceEditor()"
    />
  </div>
</template>

<style scoped lang="scss">
.app-shell {
  position: relative;
  display: flex;
  flex-direction: column;
  height: 100vh;
  overflow: hidden;
}

.app-shell__body {
  display: flex;
  min-height: 0;
  flex: 1 1 auto;
}

.app-shell__content {
  display: flex;
  flex-direction: column;
  min-width: 0;
  flex: 1 1 auto;
  min-height: 0;
  /* 页面切换过渡的 translateX 会短暂让内容比视口宽 16px，禁用横向滚动避免滚动条闪现。 */
  overflow-x: hidden;
  overflow-y: auto;
  /* 预留滚动条槽位，滚动条出现/消失时内容不横向跳动。 */
  scrollbar-gutter: stable;
}

.route-transition-frame {
  position: relative;
  display: flex;
  flex: 1 1 auto;
  min-height: 100%;
}

.app-route-view {
  display: flex;
  flex: 1 1 auto;
  /* 不拉伸页面高度：内容超出视口时让 .page-shell 按内容增高，
     页面自己的底部内边距才会出现在滚动到底的位置，否则边缘操作等长页面会紧贴窗口底部。 */
  align-items: flex-start;
  width: 100%;
  min-height: 100%;
}

.route-slide-right-enter-active,
.route-slide-left-enter-active {
  position: relative;
  z-index: 1;
  transition:
    opacity var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized-decelerate),
    transform var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-emphasized-decelerate);
}

.route-slide-right-leave-active,
.route-slide-left-leave-active {
  position: absolute;
  inset: 0;
  z-index: 0;
  width: 100%;
  pointer-events: none;
  transition:
    opacity var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.route-slide-right-enter-from {
  opacity: 0;
  transform: translateX(16px);
}

.route-slide-right-leave-to {
  opacity: 0;
  transform: translateX(-8px);
}

.route-slide-left-enter-from {
  opacity: 0;
  transform: translateX(-16px);
}

.route-slide-left-leave-to {
  opacity: 0;
  transform: translateX(8px);
}

:deep(.application-picker-backdrop) {
  z-index: 30;
}

@media (max-width: 720px) {
  .app-shell {
    min-width: 720px;
  }
}
</style>
