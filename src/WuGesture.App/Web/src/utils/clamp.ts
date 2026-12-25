/**
 * 数值夹取到 [min, max] 区间；非数值或 NaN 按 0 处理，与旧预览工具的默认行为一致。
 */
export function clampNumber(min: number, max: number, value: unknown): number {
  return Math.max(min, Math.min(max, Number(value) || 0))
}
