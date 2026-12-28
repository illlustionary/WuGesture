import { vi } from 'vitest'
import { useGestureExtensions, type ExtensionsModuleState } from './useGestureExtensions'
import { createExtension } from '@/utils/extensions/testFixtures'

export function createState(overrides: Partial<ExtensionsModuleState> = {}): ExtensionsModuleState {
  return {
    extensions: [createExtension()],
    extensionsDirectory: 'C:/extensions',
    extensionsLoaded: true,
    pendingExtensionAction: null,
    pendingExtensionToggle: null,
    extensionActionResult: null,
    extensionCatalog: [],
    extensionCatalogLoaded: false,
    extensionCatalogLoading: false,
    extensionCatalogError: null,
    pendingExtensionOperation: null,
    extensionOperationResult: null,
    pendingExtensionReload: false,
    ...overrides
  }
}

export function createHarness({
  available = true,
  state: stateOverrides = {}
}: { available?: boolean; state?: Partial<ExtensionsModuleState> } = {}) {
  const state = createState(stateOverrides)
  const post = vi.fn()
  const postSilent = vi.fn()
  const setMessage = vi.fn()
  const extensions = useGestureExtensions({
    state,
    webView: {
      isAvailable: () => available,
      post,
      postSilent
    },
    setMessage
  })
  return { state, post, postSilent, setMessage, extensions }
}
