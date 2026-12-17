export function updateExclusionDisableGestures(exclusionsStore, application) {
  exclusionsStore.updateExcludedApplication(application, {
    disableGestures: Boolean(application.disableGestures)
  })
}

export function updateExclusionDisableEdgeActions(exclusionsStore, application) {
  exclusionsStore.updateExcludedApplication(application, {
    disableEdgeActions: Boolean(application.disableEdgeActions)
  })
}
