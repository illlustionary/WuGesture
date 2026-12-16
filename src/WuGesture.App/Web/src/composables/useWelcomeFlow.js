import { ref, watch } from 'vue'

export function useWelcomeFlow({ editor }) {
  const helpOpen = ref(false)
  const welcomeOpen = ref(false)
  const welcomePrompted = ref(false)

  // 首次引导要等主机配置真正到达后再判断：state 里先是默认值，提前判断会先闪一个弹窗。
  // 每个会话最多自动弹一次，重新观看由帮助弹窗触发。
  watch(
    () => [editor.state.hostConfigLoaded, editor.state.uiSettings?.onboarding?.welcomeCompleted],
    ([configLoaded, welcomeCompleted]) => {
      if (!configLoaded || welcomeCompleted || welcomePrompted.value) {
        return
      }

      welcomePrompted.value = true
      welcomeOpen.value = true
    },
    { immediate: true }
  )

  function openHelp() {
    helpOpen.value = true
  }

  function closeHelp() {
    helpOpen.value = false
  }

  function completeWelcome() {
    welcomeOpen.value = false

    const settings = editor.getUiSettingsSnapshot()
    if (settings.onboarding.welcomeCompleted) {
      return
    }

    settings.onboarding.welcomeCompleted = true
    editor.saveUiSettings(settings)
  }

  function replayWelcome() {
    helpOpen.value = false
    welcomeOpen.value = true
  }

  // 帮助弹窗随路由切换关闭；欢迎引导与更新弹窗属于全局流程，不受路由切换影响。
  function closeForRouteChange() {
    helpOpen.value = false
  }

  return {
    helpOpen,
    welcomeOpen,
    openHelp,
    closeHelp,
    completeWelcome,
    replayWelcome,
    closeForRouteChange
  }
}
