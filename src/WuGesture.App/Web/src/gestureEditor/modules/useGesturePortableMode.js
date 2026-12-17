import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'

export function useGesturePortableMode({ webView }) {
  function openDataFolder() {
    if (!webView.isAvailable()) {
      return
    }

    webView.postSilent({ type: WEBVIEW_MESSAGE_TYPES.openDataFolder })
  }

  function setPortableMode(enabled) {
    if (!webView.isAvailable()) {
      return
    }

    webView.post({
      type: WEBVIEW_MESSAGE_TYPES.setPortableMode,
      enabled: Boolean(enabled)
    })
  }

  return {
    openDataFolder,
    setPortableMode
  }
}
