import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { parsePattern } from './normalizers/scopes'

export type TrajectoryPoint = [number, number]
export type Trajectory = number[][]
export type TrajectoryPresentation = 'thumbnail' | 'fullscreen'

export interface TrajectoryLineStyle {
  color: string
  opacity: number
  strokeWidth: number
}

export const TRAJECTORY_VIEWBOX_SIZE = 1000
export const MAX_TRAJECTORY_POINTS = 512

// 轨迹播放规则：按 1200 viewBox 单位/秒匀速绘制，最短 400ms、最长 1600ms；不存时间字段，长度实时计算。
const TRAJECTORY_UNITS_PER_SECOND = 1200
const MIN_TRAJECTORY_DURATION_MS = 400
const MAX_TRAJECTORY_DURATION_MS = 1600

// 全屏预览画布远大于实际鼠标轨迹所在屏幕，粗细按 3 倍放大保证大画布上可见；缩略图保持设置原值。
const FULLSCREEN_THICKNESS_SCALE = 3

// 方向示意折线在 0..1000 画布内四周保留的边距。
const PATTERN_TRAJECTORY_MARGIN = 150

const DIRECTION_VECTORS: Record<string, readonly [number, number]> = {
  right: [1, 0],
  downright: [Math.SQRT1_2, Math.SQRT1_2],
  down: [0, 1],
  downleft: [-Math.SQRT1_2, Math.SQRT1_2],
  left: [-1, 0],
  upleft: [-Math.SQRT1_2, -Math.SQRT1_2],
  up: [0, -1],
  upright: [Math.SQRT1_2, -Math.SQRT1_2]
}

type MouseTrailSource = Record<string, unknown> | null | undefined

function clampCoordinate(value: number): number {
  return Math.min(TRAJECTORY_VIEWBOX_SIZE, Math.max(0, Math.round(value)))
}

function sampleTrajectory(points: TrajectoryPoint[]): Trajectory {
  if (points.length <= MAX_TRAJECTORY_POINTS) {
    return points
  }

  const lastIndex = points.length - 1
  const sampled: Trajectory = []
  for (let index = 0; index < MAX_TRAJECTORY_POINTS; index += 1) {
    const sourceIndex = Math.round((index * lastIndex) / (MAX_TRAJECTORY_POINTS - 1))
    sampled.push(points[sourceIndex])
  }

  return sampled
}

/**
 * 归一化宿主/录制轨迹：仅保留 `[x, y]` 有限数字点，四舍五入并 clamp 到 0..1000，
 * 超过 512 点时等距抽样并保留首尾；有效点不足 2 个返回空数组。始终返回新数组。
 */
export function normalizeTrajectory(value: unknown): Trajectory {
  if (!Array.isArray(value)) {
    return []
  }

  const points: TrajectoryPoint[] = []
  for (const entry of value) {
    if (!Array.isArray(entry) || entry.length !== 2) {
      continue
    }

    const [rawX, rawY] = entry
    if (typeof rawX !== 'number' || typeof rawY !== 'number' || !Number.isFinite(rawX) || !Number.isFinite(rawY)) {
      continue
    }

    points.push([clampCoordinate(rawX), clampCoordinate(rawY)])
  }

  if (points.length < 2) {
    return []
  }

  return sampleTrajectory(points)
}

export function buildTrajectoryPathData(points: unknown): string {
  const normalized = normalizeTrajectory(points)
  if (normalized.length === 0) {
    return ''
  }

  return normalized.map(([x, y], index) => `${index === 0 ? 'M' : 'L'} ${x} ${y}`).join(' ')
}

export function getTrajectoryLength(points: unknown): number {
  const normalized = normalizeTrajectory(points)
  let length = 0

  for (let index = 1; index < normalized.length; index += 1) {
    const [prevX, prevY] = normalized[index - 1]
    const [x, y] = normalized[index]
    length += Math.hypot(x - prevX, y - prevY)
  }

  return length
}

export function resolveTrajectoryDurationMs(points: unknown): number {
  const duration = (getTrajectoryLength(points) / TRAJECTORY_UNITS_PER_SECOND) * 1000
  return Math.round(Math.min(MAX_TRAJECTORY_DURATION_MS, Math.max(MIN_TRAJECTORY_DURATION_MS, duration)))
}

/**
 * 旧规则没有录制轨迹时的示意折线：按方向序列逐段等长前进，整体等比缩放并居中留边。
 */
export function synthesizePatternTrajectory(patternText: unknown): Trajectory {
  const directions = parsePattern(patternText)
    .map(part => DIRECTION_VECTORS[part.toLowerCase()])
    .filter((vector): vector is readonly [number, number] => Boolean(vector))

  if (directions.length === 0) {
    return []
  }

  const rawPoints: TrajectoryPoint[] = [[0, 0]]
  let x = 0
  let y = 0
  for (const [dx, dy] of directions) {
    x += dx
    y += dy
    rawPoints.push([x, y])
  }

  let minX = Infinity
  let maxX = -Infinity
  let minY = Infinity
  let maxY = -Infinity
  for (const [px, py] of rawPoints) {
    minX = Math.min(minX, px)
    maxX = Math.max(maxX, px)
    minY = Math.min(minY, py)
    maxY = Math.max(maxY, py)
  }

  const spanX = maxX - minX
  const spanY = maxY - minY
  const usableSize = TRAJECTORY_VIEWBOX_SIZE - PATTERN_TRAJECTORY_MARGIN * 2
  const maxSpan = Math.max(spanX, spanY)
  const scale = maxSpan > 0 ? usableSize / maxSpan : 0
  const offsetX = (TRAJECTORY_VIEWBOX_SIZE - spanX * scale) / 2
  const offsetY = (TRAJECTORY_VIEWBOX_SIZE - spanY * scale) / 2

  const scaledPoints = rawPoints.map(([px, py]) => [offsetX + (px - minX) * scale, offsetY + (py - minY) * scale])

  return normalizeTrajectory(scaledPoints)
}

function readMouseTrailColor(source: MouseTrailSource, key: 'inactiveColor' | 'activeColor', fallback: string): string {
  const value = source?.[key]
  return typeof value === 'string' && value.trim() ? value.trim() : fallback
}

function readMouseTrailNumber(
  source: MouseTrailSource,
  key: 'inactiveOpacity' | 'activeOpacity' | 'inactiveThickness' | 'activeThickness',
  fallback: number
): number {
  const value = source?.[key]
  if (typeof value === 'number' && Number.isFinite(value)) {
    return value
  }

  if (typeof value === 'string' && value.trim()) {
    const parsed = Number(value)
    if (Number.isFinite(parsed)) {
      return parsed
    }
  }

  return fallback
}

export function buildTrajectoryStyle(
  mouseTrail: MouseTrailSource,
  active = false,
  presentation: TrajectoryPresentation = 'thumbnail'
): TrajectoryLineStyle {
  const defaults = DEFAULT_UI_SETTINGS.mouseTrail
  const color = active
    ? readMouseTrailColor(mouseTrail, 'activeColor', defaults.activeColor)
    : readMouseTrailColor(mouseTrail, 'inactiveColor', defaults.inactiveColor)
  const opacityPercent = active
    ? readMouseTrailNumber(mouseTrail, 'activeOpacity', defaults.activeOpacity)
    : readMouseTrailNumber(mouseTrail, 'inactiveOpacity', defaults.inactiveOpacity)
  const thickness = active
    ? readMouseTrailNumber(mouseTrail, 'activeThickness', defaults.activeThickness)
    : readMouseTrailNumber(mouseTrail, 'inactiveThickness', defaults.inactiveThickness)
  const strokeWidth = Math.max(0, presentation === 'fullscreen' ? thickness * FULLSCREEN_THICKNESS_SCALE : thickness)

  return {
    color,
    opacity: Math.min(100, Math.max(0, opacityPercent)) / 100,
    strokeWidth
  }
}
