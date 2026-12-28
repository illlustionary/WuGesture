export function getRangeProgress(value: unknown, min: unknown, max: unknown): string {
  const numericValue = Number(value)
  const numericMin = Number(min)
  const numericMax = Number(max)

  if (
    !Number.isFinite(numericValue) ||
    !Number.isFinite(numericMin) ||
    !Number.isFinite(numericMax) ||
    numericMax <= numericMin
  ) {
    return '0%'
  }

  const progress = ((numericValue - numericMin) / (numericMax - numericMin)) * 100
  // 保留两位小数，避免 110/200 这类比例输出 55.00000000000001% 的浮点噪声。
  const rounded = Math.round(progress * 100) / 100
  return `${Math.max(0, Math.min(100, rounded))}%`
}
