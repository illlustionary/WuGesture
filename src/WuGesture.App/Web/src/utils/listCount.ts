export interface ListCountOptions {
  /** 列表总数（不受搜索过滤影响） */
  total: number
  /** 当前显示数（过滤后的数量）；省略时等于总数 */
  shown?: number
  /** 计量单位，如「条手势」「个动作」「项」「个」；单位与数字之间会补一个空格 */
  unit: string
  /** 紧跟在卡片标题后的行内摘要（如「程序 · 3 个」）：无过滤时只显示「3 个」，过滤时显示「显示 2 / 5 个」 */
  inline?: boolean
}

/**
 * 卡片头计数摘要的统一口径：无过滤时显示总数（「共 N 条」），有过滤时显示「显示 M / N 条」。
 * 传入的非法数值按 0 处理并把 shown 夹在 [0, total] 内，避免负数或超出总数。
 */
export function formatListCount({ total, shown = total, unit, inline = false }: ListCountOptions): string {
  const all = Number.isFinite(total) ? Math.max(0, Math.trunc(total)) : 0
  const safeShown = Number.isFinite(shown) ? Math.min(all, Math.max(0, Math.trunc(shown))) : all

  if (safeShown !== all) {
    return `显示 ${safeShown} / ${all} ${unit}`
  }

  return inline ? `${all} ${unit}` : `共 ${all} ${unit}`
}
