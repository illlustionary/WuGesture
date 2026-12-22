import {
  ACTION_TYPES,
  BRIGHTNESS_OPERATIONS,
  DIRECTION_SYMBOLS,
  EDGE_LOCATIONS,
  EDGE_TRIGGER_TYPES,
  MOUSE_BUTTON_SYMBOLS,
  MOUSE_BUTTONS,
  OPERATIONS,
  VOLUME_OPERATIONS,
  WHEEL_DIRECTIONS,
  WINDOW_OPERATIONS
} from '@/constants/gestureEditorOptions'
import {
  normalizeActionType,
  normalizeAmount,
  normalizeBrightnessOperation,
  normalizeEdgeTriggerType,
  normalizeEdgeMouseButton,
  normalizeModifierButtons,
  normalizeMouseButton,
  normalizeVolumeOperation,
  normalizeWheelModifier,
  normalizeWindowOperation,
  parsePattern
} from './gestureEditorNormalizers'
import { formatHotkeyKeysText } from './hotkeyFormatter'
import { formatExtensionActionLabel } from './extensions'

export function getGestureMnemonic(source) {
  const mouseButton = normalizeMouseButton(source?.mouseButton)
  const button = MOUSE_BUTTON_SYMBOLS[mouseButton] ?? MOUSE_BUTTON_SYMBOLS.right
  const modifiers = normalizeModifierButtons(source?.modifierButtons, mouseButton)
    .map(modifier => MOUSE_BUTTON_SYMBOLS[modifier] ?? '')
    .join('')
  const pattern = Array.isArray(source?.pattern) ? source.pattern : parsePattern(source?.patternText)
  const directions = pattern.map(direction => DIRECTION_SYMBOLS[direction] ?? '').join('')
  const modifier = normalizeWheelModifier(source?.wheelModifier)
  const wheel = modifier === WHEEL_DIRECTIONS.down ? '滚轮↓' : modifier === WHEEL_DIRECTIONS.up ? '滚轮↑' : ''

  if (!directions && !wheel) {
    return ''
  }

  return `${button}${modifiers ? `+${modifiers}` : ''}${directions}${wheel}`
}

export function getActionLabel(rule, keyDisplayNames = {}) {
  const actionType = normalizeActionType(rule?.actionType)
  if (actionType === ACTION_TYPES.window) {
    const operation = WINDOW_OPERATIONS.find(item => item.value === normalizeWindowOperation(rule?.windowOperation))
    return operation ? `窗口控制：${operation.label}` : '窗口控制'
  }

  if (actionType === ACTION_TYPES.volume) {
    const operation = VOLUME_OPERATIONS.find(item => item.value === normalizeVolumeOperation(rule?.volumeOperation))
    return operation?.value === OPERATIONS.mute
      ? '音量控制：静音'
      : `音量控制：${operation?.label ?? '音量 +'} ${normalizeAmount(rule?.amount)}`
  }

  if (actionType === ACTION_TYPES.brightness) {
    const operation = BRIGHTNESS_OPERATIONS.find(
      item => item.value === normalizeBrightnessOperation(rule?.brightnessOperation)
    )
    return `亮度控制：${operation?.label ?? '亮度 +'} ${normalizeAmount(rule?.amount)}`
  }

  if (actionType === ACTION_TYPES.program) {
    return rule?.programName || '打开文件或程序'
  }

  if (actionType === ACTION_TYPES.extension) {
    const name = String(rule?.name ?? '').trim() || String(rule?.actionName ?? '').trim()
    return name || formatExtensionActionLabel(rule?.extensionId, rule?.extensionActionId)
  }

  return formatHotkeyKeysText(rule?.keysText, keyDisplayNames) || '点击设置'
}

export function getEdgeActionLabel(action) {
  const triggerLabel = {
    [EDGE_TRIGGER_TYPES.corner]: '触发角',
    [EDGE_TRIGGER_TYPES.friction]: '摩擦边',
    [EDGE_TRIGGER_TYPES.wheel]: '边缘滚动',
    [EDGE_TRIGGER_TYPES.click]: '边缘点击'
  }[normalizeEdgeTriggerType(action?.triggerType)]
  const allLocations = [...EDGE_LOCATIONS.corner, ...EDGE_LOCATIONS.edge]
  const location = allLocations.find(item => item.value === action?.location)?.label ?? ''
  const wheel = action?.wheelDirection ? (action.wheelDirection === WHEEL_DIRECTIONS.down ? '滚轮下' : '滚轮上') : ''
  const button = action?.triggerType === EDGE_TRIGGER_TYPES.click ? getEdgeMouseButtonLabel(action?.mouseButton) : ''
  return [triggerLabel, location, button, wheel].filter(Boolean).join(' ')
}

export function getEdgeMouseButtonLabel(button) {
  return {
    [MOUSE_BUTTONS.left]: '左键',
    [MOUSE_BUTTONS.middle]: '中键',
    [MOUSE_BUTTONS.right]: '右键'
  }[normalizeEdgeMouseButton(button)]
}
