import { ref, watch } from 'vue'

export function useUiReadyNotification({ editor, router }) {
  // 首屏：启动动画由宿主的透明窗口负责，这里只在配置和初始路由都就绪、并且浏览器真的画出一帧之后
  // 通知宿主动画可以收尾了。提前通知会让窗口先露出一帧还没画好的界面。
  const initialRouteReady = ref(false)
  const uiReadyNotified = ref(false)

  router
    .isReady()
    .catch(() => {})
    .finally(() => {
      initialRouteReady.value = true
    })

  function notifyHostWhenUiReady() {
    if (uiReadyNotified.value || !initialRouteReady.value || !editor.state.hostConfigLoaded) {
      return
    }

    uiReadyNotified.value = true
    let notified = false
    const notify = () => {
      if (notified) {
        return
      }

      notified = true
      editor.notifyUiReady()
    }

    if (typeof requestAnimationFrame !== 'function') {
      notify()
      return
    }

    requestAnimationFrame(() => requestAnimationFrame(notify))
    // 宿主要重建 WebView2 时会把主窗口藏起来、只留启动动画，隐藏的窗口不一定还会跑动画帧。
    // 兜底一小段时间后直接上报，别让宿主一直等到超时。
    setTimeout(notify, 200)
  }

  watch([initialRouteReady, () => editor.state.hostConfigLoaded], notifyHostWhenUiReady, { immediate: true })

  return {
    initialRouteReady,
    uiReadyNotified
  }
}
