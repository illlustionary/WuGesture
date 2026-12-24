import { onBeforeUnmount } from 'vue'
import { useAppToast } from '@/composables/useAppToast'
import { GESTURE_EDITOR_EVENTS, onGestureEditorEvent } from '@/gestureEditor/events/gestureEditorEventBus'

export function useGestureEditorEventListeners(router) {
  const { show: showToast } = useAppToast()
  const stopListeningToNotifications = onGestureEditorEvent(
    GESTURE_EDITOR_EVENTS.notify,
    ({ message, stateName = 'idle' } = {}) => showToast(message, stateName)
  )
  const stopListeningToNavigation = onGestureEditorEvent(
    GESTURE_EDITOR_EVENTS.navigate,
    ({ replace = false, route } = {}) => (replace ? router.replace(route) : router.push(route))
  )

  onBeforeUnmount(() => {
    stopListeningToNotifications()
    stopListeningToNavigation()
  })
}
