import { WHEEL_DIRECTIONS } from '@/constants/gestureEditorOptions'

export interface GestureDirectionDetails {
  label: string
  /** arrow.svg 的基准方向是“向上”，这里存顺时针旋转角度（单位 deg）。 */
  rotation: number
}

export interface GestureSegment extends GestureDirectionDetails {
  value: string
  isDirection: boolean
  isWheel?: boolean
}

export const GESTURE_DIRECTION_DETAILS: Record<string, GestureDirectionDetails> = {
  Up: { label: '向上', rotation: 0 },
  Down: { label: '向下', rotation: 180 },
  Left: { label: '向左', rotation: -90 },
  Right: { label: '向右', rotation: 90 },
  UpLeft: { label: '向左上', rotation: -45 },
  UpRight: { label: '向右上', rotation: 45 },
  DownLeft: { label: '向左下', rotation: -135 },
  DownRight: { label: '向右下', rotation: 135 }
}

/**
 * 把手势方向文本和滚轮修饰转换成规则列表里的箭头片段。
 * 列表和快速搜索共用同一份映射，避免两处箭头方向再次不一致。
 */
export function buildGestureSegments(patternText: unknown, wheelModifier: unknown): GestureSegment[] {
  const segments: GestureSegment[] = String(patternText ?? '')
    .split(/[\s,，]+/)
    .map(part => part.trim())
    .filter(Boolean)
    .map(value => {
      const direction = GESTURE_DIRECTION_DETAILS[value]

      return direction
        ? { value, ...direction, isDirection: true }
        : { value, label: value, rotation: 0, isDirection: false }
    })

  const modifier = String(wheelModifier ?? '').toLowerCase()
  if (modifier === WHEEL_DIRECTIONS.up || modifier === WHEEL_DIRECTIONS.down) {
    const isDown = modifier === WHEEL_DIRECTIONS.down
    segments.push({
      value: `wheel-${modifier}`,
      label: isDown ? '滚轮向下' : '滚轮向上',
      rotation: isDown ? 180 : 0,
      isDirection: true,
      isWheel: true
    })
  }

  return segments
}
