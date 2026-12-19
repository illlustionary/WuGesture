#!/usr/bin/env python3
"""Parse T0.2-1 run logs -> results/summary.csv + results/summary.md (per-backend medians)."""
import glob, json, os, re, statistics, sys

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES = os.path.join(BASE, "results")

KV_RE = re.compile(r"(\w+)=([^\s]+)")

def parse_kv_after(line, prefix):
    return {k: v for k, v in KV_RE.findall(line[len(prefix):].strip())}

def fnum(v):
    try:
        return float(v)
    except Exception:
        return None

def collect(backend, dirname):
    runs = []
    for log in sorted(glob.glob(os.path.join(RES, dirname, "run*.log"))):
        if log.endswith(".stderr.log"):
            continue
        text = open(log, "r", encoding="utf-8", errors="replace").read()
        lines = text.splitlines()
        row = {"backend": backend, "log": os.path.relpath(log, BASE)}
        row["log_has_exit"] = any(l.startswith("SCROLL_MODE event_loop_exit ") for l in lines)
        for ln in lines:
            if ln.startswith("SCROLL_TEST result "):
                row["result"] = parse_kv_after(ln, "SCROLL_TEST result ")
            elif ln.startswith("SCROLL_TEST active_start "):
                row["active_start"] = parse_kv_after(ln, "SCROLL_TEST active_start ")
            elif ln.startswith("SCROLL_TEST active_end "):
                row["active_end"] = parse_kv_after(ln, "SCROLL_TEST active_end ")
            elif ln.startswith("SCROLL_TEST exit "):
                row["exit"] = parse_kv_after(ln, "SCROLL_TEST exit ")
            elif ln.startswith("SCROLL_WIN tag=ready "):
                row["win_ready"] = parse_kv_after(ln, "SCROLL_WIN tag=ready ")
            elif ln.startswith("SCROLL_MODE mode="):
                m = re.search(r"notifier=(.*?) cbt_hook=(\S+)", ln)
                row["mode"] = {"notifier": m.group(1) if m else "?", "cbt_hook": m.group(2) if m else "?"}
            elif ln.startswith("WATCHDOG_TIMEOUT"):
                row["watchdog"] = ln
        ext = log.replace("run", "external-metrics-run").replace(".log", ".txt")
        if os.path.exists(ext):
            try:
                row["ext"] = json.load(open(ext, "r", encoding="utf-8-sig"))
            except Exception as e:
                row["ext_error"] = str(e)
        # exit_code from ext; fall back to clean log exit marker
        if "ext" in row and row["ext"].get("exit_code") not in (None, ""):
            row["exit_code"] = row["ext"]["exit_code"]
        elif row.get("log_has_exit"):
            row["exit_code"] = "clean"
        runs.append(row)
    return runs

FIELDS = [
    "rows", "step_ms", "steps_target", "steps_posted", "post_fail", "scroll_ms", "phase_span_ms",
    "step_timer_hz", "step_timer_lag_ms_mean", "step_timer_lag_ms_p50", "step_timer_lag_ms_p95",
    "step_timer_lag_ms_p99", "step_timer_lag_ms_max",
    "step_interval_ms_mean", "step_interval_ms_p50", "step_interval_ms_p95", "step_interval_ms_p99", "step_interval_ms_max",
    "pulse_count", "pulse_timer_hz", "pulse_lag_ms_mean", "pulse_lag_ms_p50", "pulse_lag_ms_p95", "pulse_lag_ms_max",
    "pulse_interval_ms_mean", "pulse_interval_ms_p50", "pulse_interval_ms_p95", "pulse_interval_ms_max",
    "content_y_start", "content_y_end", "content_y_min", "content_y_max",
    "content_changes", "content_hz",
    "content_interval_ms_mean", "content_interval_ms_p50", "content_interval_ms_p95", "content_interval_ms_p99", "content_interval_ms_max",
    "content_bursts", "content_burst_hz", "content_burst_interval_ms_mean", "content_burst_interval_ms_p50",
    "content_burst_interval_ms_p95", "content_burst_interval_ms_p99", "content_burst_interval_ms_max",
    "response_n", "response_unresolved", "response_ms_mean", "response_ms_p50", "response_ms_p95",
    "response_ms_p99", "response_ms_max",
    "frames_after", "render_count", "render_ms_mean", "render_ms_p50", "render_ms_p95", "render_ms_p99", "render_ms_max",
    "cpu_ms", "cpu_ms_per_step", "cpu_ms_per_content_change", "cpu_ms_per_frame", "cpu_pct_one_core",
]

def flatten(r):
    res = r.get("result", {})
    out = {"backend": r["backend"], "run": os.path.basename(r["log"]).replace(".log", "")}
    for k in FIELDS:
        out[k] = fnum(res.get(k))
    out["notifier"] = r.get("mode", {}).get("notifier", "")
    out["cbt_hook"] = r.get("mode", {}).get("cbt_hook", "")
    out["foreground_is_ours"] = r.get("win_ready", {}).get("foreground_is_ours", "")
    out["noactivate"] = r.get("win_ready", {}).get("noactivate", "")
    out["topmost"] = r.get("win_ready", {}).get("topmost", "")
    out["window_px"] = r.get("win_ready", {}).get("window_px", "")
    out["visible_ms"] = fnum(r.get("exit", {}).get("visible_ms"))
    out["content_y_final"] = fnum(r.get("exit", {}).get("content_y_final"))
    out["ws_start_mib"] = fnum(r.get("active_start", {}).get("ws_mib"))
    out["ws_end_mib"] = fnum(r.get("active_end", {}).get("ws_mib"))
    out["commit_start_mib"] = fnum(r.get("active_start", {}).get("commit_mib"))
    out["commit_end_mib"] = fnum(r.get("active_end", {}).get("commit_mib"))
    out["private_start_mib"] = fnum(r.get("active_start", {}).get("private_mib"))
    out["private_end_mib"] = fnum(r.get("active_end", {}).get("private_mib"))
    ext = r.get("ext", {})
    for tag in ("ready", "active_start", "active_end"):
        m = ext.get("mark_" + tag) or {}
        out["ext_%s_ws_mib" % tag] = m.get("ws_mib")
        out["ext_%s_private_mib" % tag] = m.get("private_mib")
        out["ext_%s_cpu_ms" % tag] = m.get("cpu_ms")
        out["ext_pws_%s_mib" % tag] = ext.get("pws_mib_" + tag)
    out["ext_pws_ready_mib"] = ext.get("pws_mib_ready")
    out["ext_pws_active_start_mib"] = ext.get("pws_mib_active_start")
    out["ext_pws_active_end_mib"] = ext.get("pws_mib_active_end")
    pws_mid_vals = []
    try:
        pws_mid_vals = [json.loads(s)["pws_mib"] for s in (ext.get("pws_mid_samples") or [])]
    except Exception:
        pass
    out["ext_pws_mid_mib"] = pws_mid_vals[0] if pws_mid_vals else None
    out["ext_mid_samples_n"] = len(ext.get("mid_samples") or [])
    out["ext_wall_ms"] = ext.get("wall_ms")
    out["exit_code"] = r.get("exit_code")
    out["watchdog"] = r.get("watchdog", "")
    out["delta_y_px"] = (out["content_y_final"] - out["content_y_start"]) if (out["content_y_final"] is not None and out["content_y_start"] is not None) else None
    return out

def med(vals):
    vals = [v for v in vals if v is not None]
    return statistics.median(vals) if vals else None

def fmt(v, nd=3):
    if v is None:
        return "-"
    if isinstance(v, int):
        return str(v)
    if abs(v - round(v)) < 1e-9 and abs(v) > 1e5:
        return f"{v:.0f}"
    return f"{v:.{nd}f}"

def main():
    all_rows = []
    for backend, dirname in [("software", "scroll-software"), ("femtovg", "scroll-femtovg")]:
        runs = collect(backend, dirname)
        if not runs:
            print("WARNING: no runs for", backend)
        all_rows.extend(flatten(r) for r in runs)

    cols = ["backend", "run", "steps_posted", "phase_span_ms", "step_timer_hz", "step_interval_ms_p50",
            "step_interval_ms_p95", "step_interval_ms_max", "pulse_timer_hz", "pulse_interval_ms_p50",
            "pulse_interval_ms_p95", "pulse_interval_ms_max", "content_burst_hz",
            "content_burst_interval_ms_p50", "content_burst_interval_ms_p95", "content_burst_interval_ms_max",
            "content_hz", "content_changes", "response_ms_p50", "response_ms_p95", "response_ms_max",
            "frames_after", "render_ms_mean", "render_ms_p50", "render_ms_p95", "render_ms_p99", "render_ms_max",
            "cpu_ms", "cpu_ms_per_step", "cpu_ms_per_content_change", "cpu_ms_per_frame", "cpu_pct_one_core",
            "content_y_start", "content_y_end", "content_y_final", "delta_y_px",
            "ws_start_mib", "ws_end_mib", "commit_start_mib", "commit_end_mib",
            "ext_pws_ready_mib", "ext_pws_active_start_mib", "ext_pws_mid_mib", "ext_pws_active_end_mib",
            "visible_ms", "noactivate", "topmost", "foreground_is_ours", "notifier", "cbt_hook", "exit_code", "watchdog"]
    csv_path = os.path.join(RES, "summary.csv")
    import csv
    with open(csv_path, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(cols)
        for r in all_rows:
            w.writerow([r.get(c, "") if not isinstance(r.get(c), float) else f"{r.get(c):.6g}" for c in cols])
    print("wrote", csv_path, "rows", len(all_rows))

    md = []
    md.append("# T0.2-1 实测汇总（每后端 3 轮，中位数）")
    md.append("")
    md.append("协议：`--scroll-test --scroll-ms 6000 --steps 400 --step-ms 16 --settle-ms 400 --warmup-ms 100`，1000 行 ListView，真实 `WM_MOUSEMOVE`+`WM_MOUSEWHEEL(-120)` 经 `PostMessageW` 投递；窗口 `WS_EX_NOACTIVATE`、`SW_SHOWNOACTIVATE`、非置顶、置于 (445,90) 尺寸 1475x950。")
    md.append("")
    md.append("## 汇总指标表")
    md.append("")
    md.append("| 指标 | software（3 轮中位） | femtovg（3 轮中位） |")
    md.append("|---|---:|---:|")
    summary_fields = [
        ("steps_posted（实际投递步数）", "steps_posted", 1),
        ("phase_span_ms", "phase_span_ms", 1),
        ("step_interval_ms_p50", "step_interval_ms_p50", 3),
        ("step_interval_ms_p95", "step_interval_ms_p95", 3),
        ("step_interval_ms_max", "step_interval_ms_max", 3),
        ("pulse_timer_hz（8ms 探针实际频率）", "pulse_timer_hz", 2),
        ("pulse_interval_ms_p50", "pulse_interval_ms_p50", 3),
        ("pulse_interval_ms_p95", "pulse_interval_ms_p95", 3),
        ("pulse_interval_ms_max", "pulse_interval_ms_max", 3),
        ("content_hz（content-y 属性变化/s）", "content_hz", 2),
        ("content_bursts（近似渲染批次）", "content_bursts", 1),
        ("content_burst_hz（近似帧率/s）", "content_burst_hz", 2),
        ("content_burst_interval_ms_p50", "content_burst_interval_ms_p50", 3),
        ("content_burst_interval_ms_p95", "content_burst_interval_ms_p95", 3),
        ("content_burst_interval_ms_max", "content_burst_interval_ms_max", 3),
        ("response_ms_p50（post→content-y 变化）", "response_ms_p50", 3),
        ("response_ms_p95", "response_ms_p95", 3),
        ("response_ms_max", "response_ms_max", 3),
        ("frames_after（RenderingNotifier）", "frames_after", 1),
        ("render_ms_mean", "render_ms_mean", 3),
        ("render_ms_p50", "render_ms_p50", 3),
        ("render_ms_p95", "render_ms_p95", 3),
        ("render_ms_p99", "render_ms_p99", 3),
        ("render_ms_max", "render_ms_max", 3),
        ("cpu_ms（6 s 内进程 CPU）", "cpu_ms", 1),
        ("cpu_ms_per_step", "cpu_ms_per_step", 3),
        ("cpu_ms_per_content_change", "cpu_ms_per_content_change", 3),
        ("cpu_ms_per_frame", "cpu_ms_per_frame", 3),
        ("cpu_pct_one_core（占单核 %）", "cpu_pct_one_core", 2),
        ("content_y_start (px)", "content_y_start", 2),
        ("content_y_end (px)", "content_y_end", 2),
        ("content_y_final (px)", "content_y_final", 2),
        ("delta_y = final - start (px)", "delta_y_px", 2),
        ("ws_start_mib", "ws_start_mib", 2),
        ("ws_end_mib", "ws_end_mib", 2),
        ("commit_start_mib", "commit_start_mib", 2),
        ("commit_end_mib", "commit_end_mib", 2),
        ("ext_pws_ready_mib", "ext_pws_ready_mib", 2),
        ("ext_pws_active_start_mib", "ext_pws_active_start_mib", 2),
        ("ext_pws_mid_mib（滚动中）", "ext_pws_mid_mib", 2),
        ("ext_pws_active_end_mib", "ext_pws_active_end_mib", 2),
        ("visible_ms（窗口可见时长）", "visible_ms", 0),
    ]
    by = {"software": [r for r in all_rows if r["backend"] == "software"],
          "femtovg": [r for r in all_rows if r["backend"] == "femtovg"]}
    for label, key, nd in summary_fields:
        a = med([r.get(key) for r in by["software"]])
        b = med([r.get(key) for r in by["femtovg"]])
        md.append(f"| {label} | {fmt(a, nd)} | {fmt(b, nd)} |")
    md.append("")
    md.append("## 每轮明细")
    md.append("")
    for backend in ("software", "femtovg"):
        md.append(f"### {backend}")
        md.append("")
        md.append("| 轮 | steps | step_p50/p95/max ms | pulse_hz | 近似帧率 burst_hz | burst_p50/p95/max ms | frames_after | render mean/p95/max ms | CPU ms | CPU/步 ms | CPU%单核 | delta_y px | visible_ms |")
        md.append("|---|---:|---|---:|---:|---|---:|---|---:|---:|---:|---:|---:|")
        for r in by[backend]:
            md.append("| {run} | {steps} | {sp50}/{sp95}/{smax} | {phz} | {bhz} | {bp50}/{bp95}/{bmax} | {fr} | {rm}/{rp95}/{rmax} | {cpu} | {cps} | {cpct} | {dy} | {vis} |".format(
                run=r["run"], steps=fmt(r["steps_posted"], 0),
                sp50=fmt(r["step_interval_ms_p50"]), sp95=fmt(r["step_interval_ms_p95"]), smax=fmt(r["step_interval_ms_max"]),
                phz=fmt(r["pulse_timer_hz"], 2), bhz=fmt(r["content_burst_hz"], 2),
                bp50=fmt(r["content_burst_interval_ms_p50"]), bp95=fmt(r["content_burst_interval_ms_p95"]), bmax=fmt(r["content_burst_interval_ms_max"]),
                fr=fmt(r["frames_after"], 0), rm=fmt(r["render_ms_mean"]), rp95=fmt(r["render_ms_p95"]), rmax=fmt(r["render_ms_max"]),
                cpu=fmt(r["cpu_ms"], 1), cps=fmt(r["cpu_ms_per_step"]), cpct=fmt(r["cpu_pct_one_core"], 2),
                dy=fmt(r["delta_y_px"], 1), vis=fmt(r["visible_ms"], 0)))
        md.append("")
    md.append("## 控制面检查（每轮）")
    md.append("")
    md.append("| 后端 | 轮 | noactivate | topmost | foreground_is_ours | notifier | cbt_hook | exit_code | watchdog |")
    md.append("|---|---|---|---|---|---|---|---|---|")
    for r in all_rows:
        md.append(f"| {r['backend']} | {r['run']} | {r['noactivate']} | {r['topmost']} | {r['foreground_is_ours']} | {r['notifier']} | {r['cbt_hook']} | {r['exit_code']} | {r['watchdog'] or '-'} |")
    md.append("")
    md_path = os.path.join(RES, "summary.md")
    open(md_path, "w", encoding="utf-8").write("\n".join(md))
    print("wrote", md_path)

if __name__ == "__main__":
    main()
