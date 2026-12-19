#!/usr/bin/env python3
"""Aggregate T0.2-2 probe-summary.json files into CSV/Markdown tables.

Usage: python scripts/summarize.py [results_dir]
Default results_dir = ../results relative to this script.

Reads <results_dir>/lc-{software,femtovg}/<mode>/probe-summary.json and
run*.stdout.log. Writes summary.csv, summary-transitions.csv and summary.md
into <results_dir>.
"""
import csv
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
RESULTS = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else os.path.abspath(os.path.join(HERE, "..", "results"))
BACKENDS = ["software", "femtovg"]
MODES = ["default-hide", "until-quit-hide", "until-quit-drop", "tray-hide", "tray-drop"]
STATES = ["B", "H", "D", "R"]


def read_text(path):
    with open(path, encoding="utf-8", errors="replace") as f:
        return f.read()


def findall(text, pattern):
    return re.findall(pattern, text, re.M)


def as_int(lst, default=None):
    return int(lst[0]) if lst else default


def median(vals):
    vals = [v for v in vals if v is not None]
    if not vals:
        return None
    vals = sorted(vals)
    n = len(vals)
    return vals[n // 2] if n % 2 else (vals[n // 2 - 1] + vals[n // 2]) / 2.0


def main():
    state_rows = []
    trans_rows = []
    for backend in BACKENDS:
        for mode in MODES:
            sdir = os.path.join(RESULTS, f"lc-{backend}", mode)
            sj = os.path.join(sdir, "probe-summary.json")
            if not os.path.exists(sj):
                continue
            with open(sj, encoding="utf-8-sig") as f:
                summary = json.load(f)
            agg = summary["aggregate_across_runs"]
            for st in STATES:
                if st not in agg:
                    continue
                a = agg[st]
                state_rows.append({
                    "backend": backend, "mode": mode, "state": st, "runs": a["runs"],
                    "ws_mib": round(a["ws_mib_median"], 2),
                    "pws_mib": None if a["pws_mib_median"] is None else round(a["pws_mib_median"], 2),
                    "commit_mib": round(a["commit_mib_median"], 2),
                    "threads": a["threads_median"], "handles": a["handles_median"],
                    "static_cpu_ms_per_5s": a["static_cpu_ms_per_5s_median"],
                    "per_run_ws_mib": "|".join(f"{x:.2f}" for x in a["per_run_ws_mib"]),
                    "per_run_pws_mib": "|".join("n/a" if x is None else f"{x:.2f}" for x in a["per_run_pws_mib"]),
                    "per_run_commit_mib": "|".join(f"{x:.2f}" for x in a["per_run_commit_mib"]),
                    "per_run_cpu_ms_per_5s": "|".join(str(x) for x in a["static_cpu_ms_per_5s_values"]),
                })
            for run in summary["runs"]:
                idx = run["run"]
                log = read_text(os.path.join(sdir, f"run{idx}.stdout.log"))
                m = run["markers"]
                hide_t = as_int(findall(log, r"MARK hide_called t_ms=(\d+)"))
                reshow_t = as_int(findall(log, r"MARK (?:reshow_called t_ms=|tray_show_window_cb t_ms=)(\d+)"))
                recre_t = as_int(findall(log, r"MARK recreated_shown t_ms=(\d+)"))
                end_t = as_int(findall(log, r"^STATE_END t_ms=(\d+)"))
                hide_ret = as_int(findall(log, r"hide_to_return_ms=(\d+)"))
                frames_h = as_int(findall(log, r"frames_in_H=(\d+)"))
                frames_r = as_int(findall(log, r"frames_in_R=(\d+)"))
                # visible durations
                vis_b = hide_t  # from t0 (~show) to hide
                vis_r = None
                start_r = reshow_t if reshow_t is not None else recre_t
                if start_r is not None and end_t is not None:
                    vis_r = end_t - start_r
                src = findall(log, r"reshow_source=(\w+)")
                tray_check = findall(log, r"tray_event_check.*visible_350ms_after_post=(\w+)")
                d_start = findall(log, r"MARK state_D_start .*?main_hwnd_present=(\w+)")
                win_states = findall(log, r"^WIN_STATE .*$")
                noact_false_tags = []
                for line in win_states:
                    if "noactivate=false" in line:
                        mm = re.search(r"tag=(\w+)", line)
                        if mm:
                            noact_false_tags.append(mm.group(1))
                bad = sum(1 for l in win_states if "topmost=true" in l or "foreground_is_ours=true" in l)
                trans_rows.append({
                    "backend": backend, "mode": mode, "run": idx,
                    "exit_code": m["exit_code"], "states_seen": "|".join(m["states_seen"]),
                    "hide_to_return_ms": hide_ret,
                    "hide_t_ms": hide_t, "reshow_t_ms": reshow_t, "recreated_t_ms": recre_t, "state_end_t_ms": end_t,
                    "visible_B_ms_approx": vis_b, "visible_R_ms": vis_r,
                    "frames_in_H": frames_h, "frames_in_R": frames_r,
                    "heartbeats": m["heartbeats"]["count"], "heartbeat_last_t_ms": m["heartbeats"]["last_t_ms"],
                    "reshow_source": "|".join(src), "tray_event_visible_350ms": "|".join(tray_check),
                    "main_hwnd_present_at_D_start": "|".join(d_start),
                    "noactivate_false_logged_at": "|".join(noact_false_tags),
                    "topmost_or_foreground_events": bad,
                    "leftover_pids": "|".join(str(x) for x in m.get("leftover_pids", [])),
                })

    with open(os.path.join(RESULTS, "summary.csv"), "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(state_rows[0].keys()))
        w.writeheader()
        w.writerows(state_rows)
    with open(os.path.join(RESULTS, "summary-transitions.csv"), "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(trans_rows[0].keys()))
        w.writeheader()
        w.writerows(trans_rows)

    # Markdown tables
    md = []
    md.append("# T0.2-2 summary (3 runs, medians; MiB; CPU ms per 5 s static window)\n")
    for backend in BACKENDS:
        md.append(f"\n## {backend}\n")
        md.append("| mode | state | WS | PWS | Commit | threads | handles | static CPU ms/5s | runs |")
        md.append("|---|---|---:|---:|---:|---:|---:|---:|---:|")
        for r in state_rows:
            if r["backend"] != backend:
                continue
            pws = "n/a" if r["pws_mib"] is None else f"{r['pws_mib']:.2f}"
            md.append(f"| {r['mode']} | {r['state']} | {r['ws_mib']:.2f} | {pws} | {r['commit_mib']:.2f} | {r['threads']} | {r['handles']} | {r['static_cpu_ms_per_5s']} | {r['runs']} |")
    md.append("\n## Transitions / control\n")
    md.append("| backend | mode | run | exit | hide→loop return ms | visible B ms | visible R ms | frames H | frames R | heartbeats | reshow source | tray msg visible@350ms | noactivate=false tags | topmost/fg events | leftover |")
    md.append("|---|---|---:|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---:|")
    for r in trans_rows:
        md.append("| {backend} | {mode} | {run} | {exit_code} | {hide_to_return_ms} | {visible_B_ms_approx} | {visible_R_ms} | {frames_in_H} | {frames_in_R} | {heartbeats} | {reshow_source} | {tray_event_visible_350ms} | {noactivate_false_logged_at} | {topmost_or_foreground_events} | {leftover_pids} |".format(
            **{k: ("" if v is None else v) for k, v in r.items()}))
    with open(os.path.join(RESULTS, "summary.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(md) + "\n")
    print(f"wrote {len(state_rows)} state rows, {len(trans_rows)} transition rows to {RESULTS}")


if __name__ == "__main__":
    main()
