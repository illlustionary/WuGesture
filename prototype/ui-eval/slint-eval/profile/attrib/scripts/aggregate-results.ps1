#requires -Version 5.1
<#
T0.1 aggregation: reads raw probe/capture artifacts under ..\data and writes consolidated
tables under ..\results (JSON + CSV). Units are MiB (1 MiB = 1,048,576 bytes) unless noted.
Run:
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\aggregate-results.ps1
#>
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$data = Join-Path $root "data"
$res = Join-Path $root "results"
New-Item -ItemType Directory -Force -Path $res | Out-Null

function Get-Median([double[]]$values) {
    if ($null -eq $values -or $values.Count -eq 0) { return [double]::NaN }
    $sorted = @($values | Sort-Object)
    $n = $sorted.Count
    if ($n % 2 -eq 1) { return [double]$sorted[[int](($n - 1) / 2)] }
    return ([double]$sorted[$n / 2 - 1] + [double]$sorted[$n / 2]) / 2.0
}
function R2([double]$v) { return [math]::Round($v, 2) }
function R3([double]$v) { return [math]::Round($v, 3) }
function MiB([double]$bytes) { return [math]::Round($bytes / 1MB, 3) }

# ---------------------------------------------------------------------------
# W1 baseline (two 3-round batches on the unmodified slint-eval.exe)
# ---------------------------------------------------------------------------
$w1Batches = @(
    @{ batch = "batch1"; file = (Join-Path $data "w1-baseline\baseline.summary.json") },
    @{ batch = "batch2_rerun"; file = (Join-Path $data "w1-baseline-rerun\baseline.summary.json") }
)
$w1Rows = New-Object System.Collections.Generic.List[object]
$w1RoundsAll = @()
foreach ($b in $w1Batches) {
    $j = Get-Content -LiteralPath $b.file -Raw | ConvertFrom-Json
    foreach ($r in $j.runs) {
        $w1RoundsAll += [pscustomobject]@{ batch = $b.batch; j = $j; r = $r }
        foreach ($st in @("B", "A")) {
            $s = $r.states.$st
            $w1Rows.Add([pscustomobject]@{
                batch = $b.batch; run = $r.run; state = $st
                ws_mib = MiB $s.ws_bytes_median; pws_mib = MiB $s.pws_bytes_median; commit_mib = MiB $s.commit_bytes_median
                ws_min_mib = MiB $s.ws_bytes_min; ws_max_mib = MiB $s.ws_bytes_max
                threads = $s.threads_median; handles = $s.handles_median
                static_cpu_ms_per_5s = $s.static_cpu_ms_per_5s
                frames_b = $r.markers.A_frames_b; frames_a = $r.markers.A_frames_a
                samples_stable = $s.samples_stable
            })
        }
    }
}
# aggregate per batch and over all 6 rounds
$w1Agg = [ordered]@{}
foreach ($scope in @("batch1", "batch2_rerun", "all6")) {
    $sel = if ($scope -eq "all6") { $w1RoundsAll } else { @($w1RoundsAll | Where-Object { $_.batch -eq $scope }) }
    $agg = [ordered]@{ runs = $sel.Count }
    foreach ($st in @("B", "A")) {
        $stItems = @($sel | ForEach-Object { $_.r.states.$st })
        $wsVals = [double[]]@($stItems | ForEach-Object { $_.ws_bytes_median / 1MB })
        $pwsVals = [double[]]@($stItems | ForEach-Object { $_.pws_bytes_median / 1MB })
        $cmVals = [double[]]@($stItems | ForEach-Object { $_.commit_bytes_median / 1MB })
        $agg[$st] = [ordered]@{
            ws_mib_median = R3 (Get-Median $wsVals)
            ws_mib_min = R3 ($wsVals | Measure-Object -Minimum).Minimum
            ws_mib_max = R3 ($wsVals | Measure-Object -Maximum).Maximum
            ws_mib_per_round = @($wsVals | ForEach-Object { R3 $_ })
            pws_mib_median = R3 (Get-Median $pwsVals)
            pws_mib_min = R3 ($pwsVals | Measure-Object -Minimum).Minimum
            pws_mib_max = R3 ($pwsVals | Measure-Object -Maximum).Maximum
            pws_mib_per_round = @($pwsVals | ForEach-Object { R3 $_ })
            commit_mib_median = R3 (Get-Median $cmVals)
            commit_mib_min = R3 ($cmVals | Measure-Object -Minimum).Minimum
            commit_mib_max = R3 ($cmVals | Measure-Object -Maximum).Maximum
            commit_mib_per_round = @($cmVals | ForEach-Object { R3 $_ })
            static_cpu_ms_per_5s_per_round = @($stItems | ForEach-Object { $_.static_cpu_ms_per_5s })
            frames_b_per_round = @($sel | ForEach-Object { $_.r.markers.A_frames_b })
            threads_median = Get-Median ([double[]]@($stItems | ForEach-Object { $_.threads_median }))
            handles_median = Get-Median ([double[]]@($stItems | ForEach-Object { $_.handles_median }))
        }
    }
    $w1Agg[$scope] = $agg
}
# add aggregate rows to CSV
foreach ($scope in @("batch1", "batch2_rerun", "all6")) {
    foreach ($st in @("B", "A")) {
        $a = $w1Agg[$scope][$st]
        $w1Rows.Add([pscustomobject]@{
            batch = $scope; run = "aggregate"; state = $st
            ws_mib = $a.ws_mib_median; pws_mib = $a.pws_mib_median; commit_mib = $a.commit_mib_median
            ws_min_mib = $a.ws_mib_min; ws_max_mib = $a.ws_mib_max
            threads = $a.threads_median; handles = $a.handles_median
            static_cpu_ms_per_5s = (Get-Median ([double[]]@($a.static_cpu_ms_per_5s_per_round | Where-Object { $null -ne $_ })))
            frames_b = $null; frames_a = $null; samples_stable = $null
        })
    }
}
$baselineJson = [ordered]@{
    note = "slint-eval.exe (SHA-256 B24DAEB6D08AD30F1B4C8A5AA28C308CB1689865E47DF189FD859C71D5D7FE2F) --self-test, SLINT_BACKEND=winit-femtovg, stale window +1.0..6.5 s after STATE marker; MiB = 1,048,576 bytes. 'cold'/'hot' startup comparison is in cold-warm.json."
    environment = (Get-Content -LiteralPath $w1Batches[0].file -Raw | ConvertFrom-Json).environment
    original_report_reference = [ordered]@{
        source = "prototype/ui-eval/slint-eval/REPORT.md §4.1 / scripts/measurements/probe-summary.json"
        B = [ordered]@{ ws_mib = 85.77; pws_mib = 58.05; commit_mib = 146.69 }
        A = [ordered]@{ ws_mib = 85.25; pws_mib = 57.46; commit_mib = 126.88 }
    }
    aggregate = $w1Agg
    rounds = @($w1RoundsAll | ForEach-Object {
        [ordered]@{
            batch = $_.batch; run = $_.r.run
            B = [ordered]@{ ws_mib = MiB $_.r.states.B.ws_bytes_median; pws_mib = MiB $_.r.states.B.pws_bytes_median; commit_mib = MiB $_.r.states.B.commit_bytes_median; frames_b = $_.r.markers.A_frames_b }
            A = [ordered]@{ ws_mib = MiB $_.r.states.A.ws_bytes_median; pws_mib = MiB $_.r.states.A.pws_bytes_median; commit_mib = MiB $_.r.states.A.commit_bytes_median; frames_b = $_.r.markers.A_frames_b; frames_a = $_.r.markers.A_frames_a }
            static_cpu_ms_per_5s = [ordered]@{ B = $_.r.states.B.static_cpu_ms_per_5s; A = $_.r.states.A.static_cpu_ms_per_5s }
            markers = $_.r.markers
        }
    })
}
$baselineJson | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $res "baseline.json") -Encoding UTF8
$w1Rows | Export-Csv -LiteralPath (Join-Path $res "baseline.csv") -NoTypeInformation -Encoding UTF8

# ---------------------------------------------------------------------------
# W1 cold / warm startup comparison
# ---------------------------------------------------------------------------
$cwRuns = New-Object System.Collections.Generic.List[object]
foreach ($i in 1..3) {
    $j = Get-Content -LiteralPath (Join-Path $data "w1-cold\cold$i.summary.json") -Raw | ConvertFrom-Json
    $cwRuns.Add([pscustomobject]@{ mode = "cold"; round = $i; j = $j; r = $j.runs[0] })
}
$warmJ = Get-Content -LiteralPath (Join-Path $data "w1-warm\warm.summary.json") -Raw | ConvertFrom-Json
foreach ($r in $warmJ.runs) { $cwRuns.Add([pscustomobject]@{ mode = "warm"; round = [int]$r.run; j = $warmJ; r = $r }) }

$cwRows = New-Object System.Collections.Generic.List[object]
$cwAgg = [ordered]@{}
foreach ($mode in @("cold", "warm")) {
    $items = @($cwRuns | Where-Object { $_.mode -eq $mode })
    $cwAgg[$mode] = [ordered]@{ rounds = $items.Count }
    foreach ($st in @("B", "A")) {
        $stItems = @($items | ForEach-Object { $_.r.states.$st })
        $cwAgg[$mode][$st] = [ordered]@{
            ws_mib_per_round = @($stItems | ForEach-Object { MiB $_.ws_bytes_median })
            ws_mib_median = R3 (Get-Median ([double[]]@($stItems | ForEach-Object { $_.ws_bytes_median / 1MB })))
            ws_mib_min = R3 ((@($stItems | ForEach-Object { $_.ws_bytes_median / 1MB }) | Measure-Object -Minimum).Minimum)
            ws_mib_max = R3 ((@($stItems | ForEach-Object { $_.ws_bytes_median / 1MB }) | Measure-Object -Maximum).Maximum)
            pws_mib_median = R3 (Get-Median ([double[]]@($stItems | ForEach-Object { $_.pws_bytes_median / 1MB })))
            commit_mib_median = R3 (Get-Median ([double[]]@($stItems | ForEach-Object { $_.commit_bytes_median / 1MB })))
            static_cpu_ms_per_5s_per_round = @($stItems | ForEach-Object { $_.static_cpu_ms_per_5s })
        }
    }
    $cwAgg[$mode]["startup"] = [ordered]@{
        first_sample_elapsed_ms = @($items | ForEach-Object { $_.r.startup.first_sample_elapsed_ms })
        first_ws_mib = @($items | ForEach-Object { MiB $_.r.startup.first_ws_bytes })
        first_pws_mib = @($items | ForEach-Object { MiB $_.r.startup.first_pws_bytes })
        peak_ws_mib = @($items | ForEach-Object { MiB $_.r.startup.ws_bytes_peak })
        last_startup_ws_mib = @($items | ForEach-Object { MiB $_.r.startup.ws_bytes_at_last_startup_sample })
        last_startup_elapsed_ms = @($items | ForEach-Object { $_.r.startup.last_startup_elapsed_ms })
        B_t_ms = @($items | ForEach-Object { $_.r.markers.B_t_ms })
        B_detected_ms = @($items | ForEach-Object { $_.r.markers.B_detected_ms })
        frames_b = @($items | ForEach-Object { $_.r.markers.A_frames_b })
        samples = @($items | ForEach-Object { $_.r.startup.startup_samples })
    }
}
foreach ($c in $cwRuns) {
    foreach ($st in @("B", "A")) {
        $s = $c.r.states.$st
        $cwRows.Add([pscustomobject]@{
            mode = $c.mode; round = $c.round; state = $st; exe = $c.j.environment.exe
            ws_mib = MiB $s.ws_bytes_median; ws_min_mib = MiB $s.ws_bytes_min; ws_max_mib = MiB $s.ws_bytes_max
            pws_mib = MiB $s.pws_bytes_median; commit_mib = MiB $s.commit_bytes_median
            threads = $s.threads_median; handles = $s.handles_median; static_cpu_ms_per_5s = $s.static_cpu_ms_per_5s
            startup_samples = $c.r.startup.startup_samples
            startup_first_elapsed_ms = $c.r.startup.first_sample_elapsed_ms
            startup_first_ws_mib = MiB $c.r.startup.first_ws_bytes
            startup_peak_ws_mib = MiB $c.r.startup.ws_bytes_peak
            startup_last_ws_mib = MiB $c.r.startup.ws_bytes_at_last_startup_sample
            B_t_ms = $c.r.markers.B_t_ms; B_seen_at_ms = $c.r.markers.B_detected_ms
            frames_b = $c.r.markers.A_frames_b; frames_a = $c.r.markers.A_frames_a
        })
    }
}
$cwJson = [ordered]@{
    definition = "cold = first launch of a fresh copy of slint-eval.exe at a path that has never been executed in this attribution session (data\w1-cold\exe-cold{1..3}\slint-eval.exe, same SHA-256); warm = consecutive launches of the original target\release\slint-eval.exe after the cold batch. OS was NOT rebooted (LastBootUpTime 2026-12-16); Windows file cache / standby list, system DLL and GPU driver state remain warm from a multi-day uptime, so 'cold' only removes prior execution of that exact image path, not OS-wide cold boot."
    aggregate = $cwAgg
    rounds = @($cwRuns | ForEach-Object {
        [ordered]@{
            mode = $_.mode; round = $_.round
            B = [ordered]@{ ws_mib = MiB $_.r.states.B.ws_bytes_median; pws_mib = MiB $_.r.states.B.pws_bytes_median; commit_mib = MiB $_.r.states.B.commit_bytes_median }
            A = [ordered]@{ ws_mib = MiB $_.r.states.A.ws_bytes_median; pws_mib = MiB $_.r.states.A.pws_bytes_median; commit_mib = MiB $_.r.states.A.commit_bytes_median }
            startup = $_.r.startup
            markers = $_.r.markers
        }
    })
}
$cwJson | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $res "cold-warm.json") -Encoding UTF8
$cwRows | Export-Csv -LiteralPath (Join-Path $res "cold-warm.csv") -NoTypeInformation -Encoding UTF8

# ---------------------------------------------------------------------------
# W2 page classification (baseline slint-eval.exe, 3 capture runs x 2 snapshots per state)
# ---------------------------------------------------------------------------
$CATS = @('image_exe', 'image_other_dll', 'image_graphics_driver', 'font_mapped', 'mapped_other_file', 'mapped_unnamed', 'private', 'image_unknown')
$snapFiles = @()
foreach ($t in @("cap1", "cap2", "cap3")) { foreach ($n in @("B1", "B2", "A1", "A2")) { $snapFiles += (Join-Path $data "w2-pages\${t}_$n.json") } }
$snaps = @($snapFiles | ForEach-Object { $o = Get-Content -LiteralPath $_ -Raw | ConvertFrom-Json; $o | Add-Member -NotePropertyName _file -NotePropertyValue ([System.IO.Path]::GetFileName($_)) -PassThru })
$w2Rows = New-Object System.Collections.Generic.List[object]
$w2Agg = [ordered]@{}
foreach ($st in @("B", "A")) {
    $ss = @($snaps | Where-Object { $_.label -match "_${st}[0-9]+$" })
    $totalWs = @($ss | ForEach-Object { $_.working_set_mib })
    $entry = [ordered]@{
        snapshots = $ss.Count
        working_set_mib_per_snapshot = @($totalWs | ForEach-Object { R2 $_ })
        working_set_mib_median = R3 (Get-Median ([double[]]$totalWs))
        working_set_mib_min = R3 ($totalWs | Measure-Object -Minimum).Minimum
        working_set_mib_max = R3 ($totalWs | Measure-Object -Maximum).Maximum
        categories = [ordered]@{}
    }
    foreach ($c in $CATS) {
        $vals = [double[]]@($ss | ForEach-Object { [double]$_.categories.$c.ws_mib })
        $pcts = [double[]]@($ss | ForEach-Object { [double]$_.categories.$c.pct_of_ws })
        $entry.categories[$c] = [ordered]@{
            ws_mib_median = R3 (Get-Median $vals)
            ws_mib_min = R3 ($vals | Measure-Object -Minimum).Minimum
            ws_mib_max = R3 ($vals | Measure-Object -Maximum).Maximum
            ws_mib_per_snapshot = @($vals | ForEach-Object { R3 $_ })
            pct_of_ws_median = R2 (Get-Median $pcts)
        }
        $w2Rows.Add([pscustomobject]@{
            state = $st; category = $c
            ws_mib_median = R3 (Get-Median $vals); ws_mib_min = R3 ($vals | Measure-Object -Minimum).Minimum; ws_mib_max = R3 ($vals | Measure-Object -Maximum).Maximum
            pct_of_ws_median = R2 (Get-Median $pcts)
        })
    }
    $w2Agg[$st] = $entry
}
# A-state clean subset excluding the two snapshots that caught IME module load (WS > 90 MiB)
$aClean = @($snaps | Where-Object { $_.label -match "_A[0-9]+$" -and $_.working_set_mib -lt 90 })
$w2Agg["A_clean_excluding_IME_outlier"] = [ordered]@{
    snapshots = $aClean.Count
    excluded = @($snaps | Where-Object { $_.label -match "_A[0-9]+$" -and $_.working_set_mib -ge 90 } | ForEach-Object { $_.label })
    working_set_mib_median = R3 (Get-Median ([double[]]@($aClean | ForEach-Object { $_.working_set_mib })))
    categories = [ordered]@{}
}
foreach ($c in $CATS) {
    $w2Agg["A_clean_excluding_IME_outlier"].categories[$c] = [ordered]@{
        ws_mib_median = R3 (Get-Median ([double[]]@($aClean | ForEach-Object { [double]$_.categories.$c.ws_mib })))
    }
}
# representative snapshot detail (cap1_B2 = clean B snapshot) for fonts / gfx / modules / Get-Process -Module top10
$repB = $snaps | Where-Object { $_._file -eq "cap1_B2.json" } | Select-Object -First 1
$w2Json = [ordered]@{
    method = "VirtualQueryEx over full user address space (0..0x7FFFFFFF0000); every MEM_COMMIT region queried with QueryWorkingSetEx; resident pages counted per region (page = 4096 B) and classified by VirtualQuery Type/Protect + GetMappedFileNameW (normalized \Device\HarddiskVolumeN -> drive letter). Categories: image_exe / image_other_dll / image_graphics_driver (pattern list in scripts\ws-pages-lib.ps1) / font_mapped (mapped file path ending .ttf/.ttc/.otf/.fon or under \fonts\) / mapped_other_file / mapped_unnamed / private (MEM_PRIVATE anonymous committed+resident). Reconciliation: page_total = sum(resident pages)*4096 vs GetProcessMemoryInfo WorkingSetSize; diff = 20-28 KiB (5-7 pages) in every snapshot, i.e. <=0.04 MiB. Page sampling takes ~0.1-0.4 s per snapshot; per-process values are not affected by other processes, but other GUI activity on the shared desktop can load modules into the measured process (see cap3_A1/A2 outlier)."
    captures = @($snaps | ForEach-Object { [ordered]@{ file = $_._file; label = $_.label; working_set_mib = $_.working_set_mib; page_total_mib = $_.page_total_from_pages_mib; reconciliation_diff_bytes = $_.reconciliation_diff_bytes; state_elapsed_ms_after = $_.state_elapsed_ms_after } })
    aggregate = $w2Agg
    representative_clean_B_snapshot = [ordered]@{
        file = $repB._file
        working_set_mib = $repB.working_set_mib
        page_total_from_pages_mib = $repB.page_total_from_pages_mib
        reconciliation_diff_bytes = $repB.reconciliation_diff_bytes
        fonts = $repB.fonts
        gfx_modules = $repB.gfx_modules
        mapped_other_top = $repB.mapped_other_top25
        modules_by_measured_ws_top25 = $repB.modules_by_measured_ws_top25
        get_process_modules_top10_by_image_size = $repB.get_process_modules_top10_by_image_size
    }
}
$w2Json | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $res "w2-page-categories.json") -Encoding UTF8
$w2Rows | Export-Csv -LiteralPath (Join-Path $res "w2-page-categories.csv") -NoTypeInformation -Encoding UTF8
$repB.get_process_modules_top10_by_image_size | Export-Csv -LiteralPath (Join-Path $res "w2-modules-top10-get-process.csv") -NoTypeInformation -Encoding UTF8
$repB.modules_by_measured_ws_top25 | Export-Csv -LiteralPath (Join-Path $res "w2-modules-top25-by-measured-ws.csv") -NoTypeInformation -Encoding UTF8

# ---------------------------------------------------------------------------
# W3 cumulative content variants (attrib-variants.exe, 3 rounds each, system fonts)
# ---------------------------------------------------------------------------
$variants = @("empty", "ascii", "chinese", "form", "list")
$w3 = [ordered]@{}
foreach ($v in $variants) {
    $j = Get-Content -LiteralPath (Join-Path $data "w3-variants\v-$v.summary.json") -Raw | ConvertFrom-Json
    $w3[$v] = [ordered]@{
        exe_sha256 = $j.environment.exe_sha256
        args = $j.environment.extra_args
        B = [ordered]@{
            ws_mib = MiB $j.aggregate_across_runs.B.ws_bytes_median
            ws_mib_per_round = @($j.aggregate_across_runs.B.ws_bytes_per_run | ForEach-Object { MiB $_ })
            pws_mib = MiB $j.aggregate_across_runs.B.pws_bytes_median
            commit_mib = MiB $j.aggregate_across_runs.B.commit_bytes_median
            threads = $j.aggregate_across_runs.B.threads_median
            handles = $j.aggregate_across_runs.B.handles_median
            static_cpu_ms_per_5s = $j.aggregate_across_runs.B.static_cpu_ms_per_5s_median
        }
        A = [ordered]@{
            ws_mib = MiB $j.aggregate_across_runs.A.ws_bytes_median
            ws_mib_per_round = @($j.aggregate_across_runs.A.ws_bytes_per_run | ForEach-Object { MiB $_ })
            pws_mib = MiB $j.aggregate_across_runs.A.pws_bytes_median
            commit_mib = MiB $j.aggregate_across_runs.A.commit_bytes_median
            threads = $j.aggregate_across_runs.A.threads_median
            handles = $j.aggregate_across_runs.A.handles_median
            static_cpu_ms_per_5s = $j.aggregate_across_runs.A.static_cpu_ms_per_5s_median
        }
    }
}
$w3Rows = New-Object System.Collections.Generic.List[object]
$prev = $null
foreach ($v in $variants) {
    foreach ($st in @("B", "A")) {
        $cur = $w3[$v][$st]
        $row = [ordered]@{
            variant = $v; state = $st
            ws_mib = R3 $cur.ws_mib; pws_mib = R3 $cur.pws_mib; commit_mib = R3 $cur.commit_mib
            ws_round1_mib = R3 $cur.ws_mib_per_round[0]; ws_round2_mib = R3 $cur.ws_mib_per_round[1]; ws_round3_mib = R3 $cur.ws_mib_per_round[2]
            delta_ws_vs_prev_mib = if ($prev) { R2 ($cur.ws_mib - $prev[$st].ws_mib) } else { 0 }
            delta_ws_vs_empty_mib = R2 ($cur.ws_mib - $w3["empty"][$st].ws_mib)
            delta_pws_vs_prev_mib = if ($prev) { R2 ($cur.pws_mib - $prev[$st].pws_mib) } else { 0 }
            delta_commit_vs_prev_mib = if ($prev) { R2 ($cur.commit_mib - $prev[$st].commit_mib) } else { 0 }
        }
        $w3Rows.Add([pscustomobject]$row)
    }
    $prev = $w3[$v]
}
$w3Json = [ordered]@{
    note = "attrib-variants.exe --self-test --variant=<name> (single binary, cumulative runtime branches; default-font-family 'Microsoft YaHei UI'; no-frame 1180x760; rows model only populated for list variant). 3 rounds per variant, per-round medians over stable window +1.0..6.5 s, then median across 3 rounds. Outlier observations: run1 of empty/ascii/form/list showed +7..25 MiB (typically one extra set of DLL/IME/driver pages); medians above use the per-variant 3-round median as specified."
    variants = $w3
}
$w3Json | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $res "w3-increments.json") -Encoding UTF8
$w3Rows | Export-Csv -LiteralPath (Join-Path $res "w3-increments.csv") -NoTypeInformation -Encoding UTF8

# ---------------------------------------------------------------------------
# W2/W3 page classification per content variant (single clean capture each)
# ---------------------------------------------------------------------------
$w3PageRows = New-Object System.Collections.Generic.List[object]
$w3Page = [ordered]@{}
foreach ($v in $variants) {
    $s = Get-Content -LiteralPath (Join-Path $data "w3-pages\cap-${v}_B1.json") -Raw | ConvertFrom-Json
    $e = [ordered]@{ working_set_mib = $s.working_set_mib; commit_mib = [math]::Round($s.process_gauges.commit_bytes / 1MB, 2); categories = [ordered]@{} }
    foreach ($c in $CATS) {
        $e.categories[$c] = [ordered]@{ ws_mib = $s.categories.$c.ws_mib; pct = $s.categories.$c.pct_of_ws }
        $w3PageRows.Add([pscustomobject]@{ variant = $v; category = $c; ws_mib = $s.categories.$c.ws_mib; pct_of_ws = $s.categories.$c.pct_of_ws })
    }
    $e["fonts"] = @($s.fonts | ForEach-Object { [ordered]@{ path = $_.path; ws_mib = $_.ws_mib } })
    $w3Page[$v] = $e
}
[ordered]@{ note = "cap-<variant>_B1.json, single clean capture per variant (attrib-variants.exe --self-test --variant=X, stable window +2 s after STATE_B)"; variants = $w3Page } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $res "w3-page-categories.json") -Encoding UTF8
$w3PageRows | Export-Csv -LiteralPath (Join-Path $res "w3-page-categories.csv") -NoTypeInformation -Encoding UTF8

# ---------------------------------------------------------------------------
# W4 font experiments
# ---------------------------------------------------------------------------
$w4Map = [ordered]@{
    empty_system = (Join-Path $data "w3-variants\v-empty.summary.json")
    empty_minimal = (Join-Path $data "w4-font\w4-empty-minimal.summary.json")
    chinese_system = (Join-Path $data "w3-variants\v-chinese.summary.json")
    chinese_minimal = (Join-Path $data "w4-font\w4-chinese-minimal.summary.json")
    chinese_system_env_defaultfont = (Join-Path $data "w4-font\w4-env-defaultfont-chinese.summary.json")
    list_system = (Join-Path $data "w3-variants\v-list.summary.json")
    list_minimal = (Join-Path $data "w4-font\w4-list-minimal.summary.json")
}
$w4 = [ordered]@{}
$w4Rows = New-Object System.Collections.Generic.List[object]
foreach ($k in $w4Map.Keys) {
    $j = Get-Content -LiteralPath $w4Map[$k] -Raw | ConvertFrom-Json
    $w4[$k] = [ordered]@{
        summary_file = $w4Map[$k].Substring($root.Length + 1)
        B = [ordered]@{ ws_mib = MiB $j.aggregate_across_runs.B.ws_bytes_median; pws_mib = MiB $j.aggregate_across_runs.B.pws_bytes_median; commit_mib = MiB $j.aggregate_across_runs.B.commit_bytes_median; ws_per_round_mib = @($j.aggregate_across_runs.B.ws_bytes_per_run | ForEach-Object { MiB $_ }) }
        A = [ordered]@{ ws_mib = MiB $j.aggregate_across_runs.A.ws_bytes_median; pws_mib = MiB $j.aggregate_across_runs.A.pws_bytes_median; commit_mib = MiB $j.aggregate_across_runs.A.commit_bytes_median }
    }
    foreach ($st in @("B", "A")) {
        $w4Rows.Add([pscustomobject]@{
            config = $k; state = $st
            ws_mib = $w4[$k][$st].ws_mib; pws_mib = $w4[$k][$st].pws_mib; commit_mib = $w4[$k][$st].commit_mib
        })
    }
}
$w4["delta_minimal_minus_system"] = [ordered]@{
    empty = [ordered]@{ B_ws_mib = R2 ($w4.empty_minimal.B.ws_mib - $w4.empty_system.B.ws_mib); B_pws_mib = R2 ($w4.empty_minimal.B.pws_mib - $w4.empty_system.B.pws_mib); B_commit_mib = R2 ($w4.empty_minimal.B.commit_mib - $w4.empty_system.B.commit_mib) }
    chinese = [ordered]@{ B_ws_mib = R2 ($w4.chinese_minimal.B.ws_mib - $w4.chinese_system.B.ws_mib); B_pws_mib = R2 ($w4.chinese_minimal.B.pws_mib - $w4.chinese_system.B.pws_mib); B_commit_mib = R2 ($w4.chinese_minimal.B.commit_mib - $w4.chinese_system.B.commit_mib) }
    list = [ordered]@{ B_ws_mib = R2 ($w4.list_minimal.B.ws_mib - $w4.list_system.B.ws_mib); B_pws_mib = R2 ($w4.list_minimal.B.pws_mib - $w4.list_system.B.pws_mib); B_commit_mib = R2 ($w4.list_minimal.B.commit_mib - $w4.list_system.B.commit_mib) }
    env_defaultfont_minus_system_chinese = [ordered]@{ B_ws_mib = R2 ($w4.chinese_system_env_defaultfont.B.ws_mib - $w4.chinese_system.B.ws_mib); B_pws_mib = R2 ($w4.chinese_system_env_defaultfont.B.pws_mib - $w4.chinese_system.B.pws_mib); B_commit_mib = R2 ($w4.chinese_system_env_defaultfont.B.commit_mib - $w4.chinese_system.B.commit_mib) }
}
[ordered]@{
    note = "minimal = --font-mode=minimal --font-file=C:\Windows\Fonts\msyh.ttc: before Slint platform init, set_shared_collection(Collection::new(CollectionOptions{shared:true, system_fonts:false})) with only msyh.ttc registered (memory-mapped); requires slint feature unstable-fontique-012. env_defaultfont = SLINT_DEFAULT_FONT=C:\Windows\Fonts\msyh.ttc with --font-mode=system."
    configs = $w4
} | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $res "w4-font-summary.json") -Encoding UTF8
$w4Rows | Export-Csv -LiteralPath (Join-Path $res "w4-font-summary.csv") -NoTypeInformation -Encoding UTF8

Write-Host ("Wrote results to {0}" -f $res)
Get-ChildItem $res | Select-Object Name, Length | Format-Table -AutoSize | Out-String
