"""
Builds the self-contained HTML report of one training run from its run directory:
metrics.jsonl, scores.json, eval/{imitation,champion,veteran,expert,league,selection}.json and the
heatmaps and replays in telemetry/.

train.py calls this at the end of a run. To rebuild a report by hand:
    python3 tools/arena_rl/visualize.py [tools/arena_rl/runs/<run_id>]
"""

from __future__ import annotations

import json
import sys
from pathlib import Path
from typing import Any, Dict, List


def _load_json_opt(path: Path) -> Any:
    if not path.exists():
        return None
    return json.loads(path.read_text(encoding="utf-8"))


def _load_jsonl(path: Path) -> List[dict]:
    if not path.exists():
        return []
    out = []
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if line:
            out.append(json.loads(line))
    return out


def build_report(run_dir: Path, out_html: Path) -> Path:
    run_dir = Path(run_dir)
    ev_dir = run_dir / "eval"
    tel_dir = run_dir / "telemetry"
    metrics = _load_jsonl(run_dir / "metrics.jsonl")
    eval_imitation = _load_json_opt(ev_dir / "imitation.json")
    eval_final = _load_json_opt(ev_dir / "champion.json")
    eval_veteran = _load_json_opt(ev_dir / "veteran.json")
    league = _load_json_opt(ev_dir / "league.json")
    selection = _load_json_opt(ev_dir / "selection.json")

    heatmaps = []
    hm_manifest = _load_json_opt(tel_dir / "heatmaps_manifest.json") or []
    for item in hm_manifest:
        data = _load_json_opt(tel_dir / item["file"])
        if data is not None:
            data["key"] = item["key"]
            data["label"] = item["label"]
            heatmaps.append(data)

    replays = []
    rp_manifest = _load_json_opt(tel_dir / "replays_manifest.json") or []
    for item in rp_manifest:
        data = _load_json_opt(tel_dir / item["file"])
        if data is not None:
            replays.append(data)

    bundle: Dict[str, Any] = {
        "bc": [m for m in metrics if m.get("kind") == "bc"],
        "ppo": [m for m in metrics if m.get("kind") == "ppo" and m.get("agent", "main") == "main"],
        "scores": [m for m in metrics if m.get("kind") == "score"],
        "champion": selection["champion"] if selection else None,
        "evalGen0": eval_imitation,
        "evalFinal": eval_final,
        "evalVeteran": eval_veteran,
        "league": league,
        "heatmaps": heatmaps,
        "replays": replays,
    }

    payload_json = json.dumps(bundle, separators=(",", ":")).replace("</", "<\\/")
    html = HTML_TEMPLATE.replace("__DATA_BUNDLE__", payload_json)
    out_html.parent.mkdir(parents=True, exist_ok=True)
    out_html.write_text(html, encoding="utf-8")
    return out_html


def _main() -> int:
    runs = Path(__file__).resolve().parent / "runs"
    if len(sys.argv) > 1:
        run_dir = Path(sys.argv[1])
    else:
        run_dir = runs / (runs / "LATEST").read_text(encoding="utf-8").strip()
    out = build_report(run_dir, run_dir / "report.html")
    print(out)
    return 0


HTML_TEMPLATE = r"""<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1"/>
<title>OpenSandbox2D Arena — Neural AI Training &amp; Intelligence Observatory</title>
<style>
  :root {
    --bg: #0c0f14;
    --panel: #141923;
    --panel2: #1b2230;
    --border: #283246;
    --text: #e6edf7;
    --muted: #8b9bb4;
    --accent: #38bdf8;
    --accent2: #a78bfa;
    --green: #34d399;
    --amber: #fbbf24;
    --red: #f87171;
    --pink: #f472b6;
  }
  * { box-sizing: border-box; }
  body {
    margin: 0;
    background: var(--bg);
    color: var(--text);
    font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Inter, sans-serif;
    line-height: 1.45;
  }
  header {
    padding: 18px 24px;
    border-bottom: 1px solid var(--border);
    background: linear-gradient(180deg, #131926 0%, #0c0f14 100%);
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: 14px;
  }
  header h1 { margin: 0; font-size: 1.25rem; letter-spacing: 0.02em; }
  header .sub { color: var(--muted); font-size: 0.85rem; margin-top: 2px; }
  .kpi-row {
    display: flex;
    flex-wrap: wrap;
    gap: 10px;
  }
  .kpi {
    background: var(--panel);
    border: 1px solid var(--border);
    border-radius: 8px;
    padding: 8px 13px;
    min-width: 112px;
  }
  .kpi .lbl { font-size: 0.70rem; color: var(--muted); text-transform: uppercase; letter-spacing: 0.06em; }
  .kpi .val { font-size: 1.15rem; font-weight: 700; margin-top: 2px; }
  nav.tabs {
    display: flex;
    gap: 6px;
    padding: 10px 24px 0;
    border-bottom: 1px solid var(--border);
    background: #10141d;
    overflow-x: auto;
  }
  nav.tabs button {
    background: transparent;
    border: 1px solid transparent;
    border-bottom: none;
    color: var(--muted);
    padding: 9px 16px;
    border-radius: 8px 8px 0 0;
    cursor: pointer;
    font-weight: 600;
    font-size: 0.88rem;
    white-space: nowrap;
  }
  nav.tabs button.active {
    background: var(--bg);
    border-color: var(--border);
    color: var(--accent);
  }
  main { padding: 20px 24px 40px; max-width: 1440px; margin: 0 auto; }
  .tab-pane { display: none; }
  .tab-pane.active { display: block; }
  .grid-2 { display: grid; grid-template-columns: repeat(auto-fit, minmax(480px, 1fr)); gap: 16px; }
  .card {
    background: var(--panel);
    border: 1px solid var(--border);
    border-radius: 10px;
    padding: 16px;
    margin-bottom: 16px;
  }
  .card h2 { margin: 0 0 4px; font-size: 1.0rem; }
  .card .desc { margin: 0 0 12px; font-size: 0.82rem; color: var(--muted); }
  canvas { display: block; max-width: 100%; }
  .controls {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 10px;
    margin-bottom: 12px;
  }
  select, button.btn {
    background: var(--panel2);
    color: var(--text);
    border: 1px solid var(--border);
    border-radius: 6px;
    padding: 6px 11px;
    font-size: 0.84rem;
    cursor: pointer;
  }
  button.btn:hover, select:hover { border-color: var(--accent); }
  button.btn.primary { background: #0e3a5c; border-color: var(--accent); color: #e0f2fe; }
  label.chk { display: inline-flex; align-items: center; gap: 5px; font-size: 0.84rem; color: var(--muted); cursor: pointer; }
  table.matrix { border-collapse: collapse; font-size: 0.78rem; width: 100%; overflow-x: auto; display: block; }
  table.matrix th, table.matrix td {
    border: 1px solid var(--border);
    padding: 6px 8px;
    text-align: center;
    white-space: nowrap;
  }
  table.matrix th { background: var(--panel2); color: var(--muted); font-weight: 600; }
  .replay-layout {
    display: grid;
    grid-template-columns: minmax(420px, 1.35fr) minmax(340px, 1fr);
    gap: 16px;
    align-items: start;
  }
  @media (max-width: 980px) { .replay-layout { grid-template-columns: 1fr; } }
  .prob-group { margin-bottom: 12px; }
  .prob-group h3 { margin: 0 0 6px; font-size: 0.82rem; color: var(--muted); text-transform: uppercase; letter-spacing: 0.05em; }
  .prob-row { display: grid; grid-template-columns: 92px 1fr 42px; align-items: center; gap: 8px; margin-bottom: 3px; font-size: 0.77rem; }
  .prob-bar-bg { background: #0c0f14; height: 10px; border-radius: 4px; overflow: hidden; border: 1px solid #222b3d; }
  .prob-bar-fill { height: 100%; background: var(--accent); transition: width 40ms linear; }
  .prob-row.chosen { color: #fff; font-weight: 700; }
  .prob-row.chosen .prob-bar-fill { background: var(--green); }
  .legend { display: flex; flex-wrap: wrap; gap: 12px; font-size: 0.78rem; color: var(--muted); margin-top: 8px; }
  .dot { display: inline-block; width: 10px; height: 10px; border-radius: 50%; margin-right: 5px; vertical-align: middle; }
  .badge {
    display: inline-block;
    padding: 2px 7px;
    border-radius: 99px;
    font-size: 0.72rem;
    font-weight: 600;
    background: var(--panel2);
    border: 1px solid var(--border);
    margin-right: 4px;
  }
  .badge.on { background: #133c2e; border-color: var(--green); color: #a7f3d0; }
  .badge.warn { background: #451a1a; border-color: var(--red); color: #fecaca; }
  input[type=range] { flex: 1; min-width: 160px; accent-color: var(--accent); }
</style>
</head>
<body>
<header>
  <div>
    <h1>OpenSandbox2D Arena — Neural AI Training &amp; Intelligence Observatory</h1>
    <div class="sub">Obs(84) → Linear(128)+Tanh → GRUCell(128) → Move(11) + Aim(7) + Combat(5) &nbsp;|&nbsp; BC + DAgger → critic warm-up → curriculum PPO → league self-play</div>
  </div>
  <div class="kpi-row" id="kpiRow"></div>
</header>

<nav class="tabs">
  <button class="active" data-tab="tab-curves">1. Training Curves &amp; Tactics</button>
  <button data-tab="tab-league">2. Self-Play Elo &amp; Payoff Matrix</button>
  <button data-tab="tab-modes">3. Mode &amp; Weapon Mastery</button>
  <button data-tab="tab-heatmaps">4. Spatial Map Heatmaps</button>
  <button data-tab="tab-replay">5. Live Neural Brain Replay</button>
</nav>

<main>
  <!-- TAB 1 -->
  <section class="tab-pane active" id="tab-curves">
    <div class="grid-2">
      <div class="card">
        <h2>Imitation — Behavioural Cloning and DAgger</h2>
        <p class="desc">Training loss and balanced accuracy (mean per-class recall) of each head on held-out lives, one point per epoch across all rounds.</p>
        <canvas id="cBc" width="640" height="260"></canvas>
      </div>
      <div class="card">
        <h2>Reinforcement Learning — Win Rate &amp; K/D</h2>
        <p class="desc">Running win rate and K/D within each phase. Bands: critic warm-up, Recruit → Regular → Hardened → Veteran curriculum, league generations SP1, SP2, …</p>
        <canvas id="cWinKd" width="640" height="260"></canvas>
      </div>
      <div class="card">
        <h2>Episode Return &amp; Policy Entropy / KL Anchor</h2>
        <p class="desc">Mean shaped episode return (left axis) vs. joint action entropy and KL divergence from the imitation policy on the move and aim heads (right axis).</p>
        <canvas id="cRetEnt" width="640" height="260"></canvas>
      </div>
      <div class="card">
        <h2>Emergent Tactics — Action Distribution Drift Over Training</h2>
        <p class="desc">How the policy's movement &amp; combat mix evolves from imitation to self-play (Strafing, A* Pursuit, Directional Cover, Firing, Reloads, Swaps).</p>
        <canvas id="cTactics" width="640" height="260"></canvas>
      </div>
      <div class="card">
        <h2>Checkpoint Scores</h2>
        <p class="desc">Mean chance-normalised win rate against the Veteran bot over six suites (1.0 = an average player in that lobby), one point per checkpoint.</p>
        <canvas id="cScores" width="640" height="260"></canvas>
      </div>
    </div>
  </section>

  <!-- TAB 2 -->
  <section class="tab-pane" id="tab-league">
    <div class="card">
      <h2>League Elo Ladder (Anchored at Recruit = 1000)</h2>
      <p class="desc">Iterative Bradley-Terry Elo computed from headless round-robin tournaments across FFA, Flashlight, TDM, and Gun Game.</p>
      <canvas id="cElo" width="1280" height="300"></canvas>
    </div>
    <div class="card">
      <h2>Head-to-Head Payoff Matrix (Row Win% vs. Column Opponent)</h2>
      <p class="desc">Points per match (win 1, draw ½) and K/D of the row contender against the column contender in symmetric 2v2 free-for-all and 3v3 team matches.</p>
      <div id="leagueMatrixHost"></div>
    </div>
  </section>

  <!-- TAB 3 -->
  <section class="tab-pane" id="tab-modes">
    <div class="card">
      <div class="controls">
        <strong style="margin-right:8px;">Metric:</strong>
        <button class="btn primary" data-evalmetric="winPct">Win Rate (%)</button>
        <button class="btn" data-evalmetric="kd">K/D Ratio</button>
        <button class="btn" data-evalmetric="dmgRatio">Damage Ratio</button>
      </div>
      <h2>Imitation Policy, Veteran Bot and Champion Across All 13 Suites</h2>
      <p class="desc">Head-to-head evaluation spanning Recruit..Veteran, TDM, Gun Game, Flashlight, Manhunt (Hunter &amp; Hunted), and all weapon rules.</p>
      <canvas id="cModes" width="1280" height="470"></canvas>
      <div class="legend">
        <span><i class="dot" style="background:#64748b"></i>Imitation policy (BC + DAgger)</span>
        <span><i class="dot" style="background:#b45309"></i>Veteran (scripted) in the same seat</span>
        <span><i class="dot" style="background:#38bdf8"></i>Champion</span>
      </div>
    </div>
  </section>

  <!-- TAB 4 -->
  <section class="tab-pane" id="tab-heatmaps">
    <div class="card">
      <div class="controls">
        <label>Snapshot: <select id="hmGenSel"></select></label>
        <label>Arena Map: <select id="hmMapSel"></select></label>
        <label class="chk"><input type="checkbox" id="hmShowOcc" checked/> Occupancy Heatmap</label>
        <label class="chk"><input type="checkbox" id="hmShowKills" checked/> Kill Locations (Green)</label>
        <label class="chk"><input type="checkbox" id="hmShowDeaths" checked/> Death Locations (Red)</label>
      </div>
      <h2 id="hmTitle">Spatial Map Heatmap</h2>
      <p class="desc">Tilemap walls overlaid with neural bot occupancy density, kill locations, and death hotspots across generations.</p>
      <canvas id="cHeatmap" width="960" height="600" style="margin:0 auto;border:1px solid var(--border);border-radius:8px;"></canvas>
      <div class="legend" style="justify-content:center;">
        <span><i class="dot" style="background:#334155"></i>Solid Cover / Walls</span>
        <span><i class="dot" style="background:#f59e0b"></i>High Occupancy Density</span>
        <span><i class="dot" style="background:#34d399"></i>Enemy Killed by Neural Bot</span>
        <span><i class="dot" style="background:#f87171"></i>Neural Bot Death</span>
      </div>
    </div>
  </section>

  <!-- TAB 5 -->
  <section class="tab-pane" id="tab-replay">
    <div class="card">
      <div class="controls">
        <label>Replay: <select id="rpSel"></select></label>
        <button class="btn primary" id="rpPlayBtn">Play</button>
        <button class="btn" id="rpStepBack">-1</button>
        <button class="btn" id="rpStepFwd">+1</button>
        <label>Speed:
          <select id="rpSpeed">
            <option value="0.25">0.25x</option>
            <option value="0.5">0.5x</option>
            <option value="1" selected>1x</option>
            <option value="2">2x</option>
            <option value="4">4x</option>
          </select>
        </label>
        <input type="range" id="rpScrub" min="0" max="100" value="0"/>
        <span id="rpTime" style="font-variant-numeric:tabular-nums;font-size:0.84rem;color:var(--muted);">0.00s</span>
      </div>
      <div class="replay-layout">
        <div>
          <canvas id="cReplay" width="760" height="520" style="width:100%;border:1px solid var(--border);border-radius:8px;background:#070a0f;"></canvas>
          <div class="legend">
            <span><i class="dot" style="background:#38bdf8"></i>Neural Bot (Learner)</span>
            <span><i class="dot" style="background:#f87171"></i>Enemy / Hunter Piggy</span>
            <span><i class="dot" style="background:#34d399"></i>Ally</span>
            <span><i class="dot" style="background:#fbbf24"></i>12 Radial Wall Rays &amp; Shots</span>
          </div>
          <div style="margin-top:12px;">
            <div style="font-size:0.78rem;color:var(--muted);margin-bottom:4px;">Critic Value Estimate V(s) Timeline (Expected Future Return)</div>
            <canvas id="cValueSpark" width="760" height="90" style="width:100%;border:1px solid var(--border);border-radius:6px;background:#0a0d13;"></canvas>
          </div>
        </div>
        <div>
          <div style="margin-bottom:10px;" id="rpFlags"></div>
          <div class="prob-group">
            <h3>Move Head (11 actions)</h3>
            <div id="rpMoveProbs"></div>
          </div>
          <div class="prob-group">
            <h3>Aim Head (7 actions)</h3>
            <div id="rpAimProbs"></div>
          </div>
          <div class="prob-group">
            <h3>Combat Head (5 actions)</h3>
            <div id="rpCombatProbs"></div>
          </div>
          <div class="prob-group">
            <h3>GRU Working Memory (128 hidden units: blue = -1, amber = +1)</h3>
            <canvas id="cGruStrip" width="384" height="140" style="width:100%;border:1px solid var(--border);border-radius:6px;"></canvas>
          </div>
        </div>
      </div>
    </div>
  </section>
</main>

<script>
const DATA = __DATA_BUNDLE__;

const MOVE_NAMES = ["Move E","Move SE","Move S","Move SW","Move W","Move NW","Move N","Move NE","Stop","A* Pursuit","Nav Cover","Flank Left","Flank Right","Retreat"];
const AIM_NAMES  = ["Lock Target","Turn L Fast","Turn L Slow","Hold Aim","Turn R Slow","Turn R Fast","Look LKP/Dir"];
const CMB_NAMES  = ["Hold Fire","Fire","Reload","Swap Weapon","Killstreak"];

// ---- KPI Header ----
(function initKpis() {
  const host = document.getElementById("kpiRow");
  const ef = DATA.evalFinal;
  const lg = DATA.league;
  const ppo = DATA.ppo || [];
  const totalSteps = ppo.length ? ppo[ppo.length - 1].step : 0;
  const finalElo = lg && lg.contenders.length ? lg.contenders[lg.contenders.length - 1].elo : null;
  const vetElo = lg ? (lg.contenders.find(c => c.name === "Veteran")?.elo ?? null) : null;

  const items = [
    ["Champion", DATA.champion || "—", "var(--accent)"],
    ["RL Steps", totalSteps ? `${(totalSteps/1000).toFixed(0)}k` : "—", "var(--accent2)"],
    ["Overall Win%", ef ? `${ef.overall.winPct.toFixed(1)}%` : "—", "var(--green)"],
    ["Overall K/D", ef ? ef.overall.kd.toFixed(2) : "—", "var(--amber)"],
    ["Final Elo", finalElo != null ? `${Math.round(finalElo)}${vetElo ? ` (Vet ${Math.round(vetElo)})` : ""}` : "—", "var(--pink)"],
  ];
  host.innerHTML = items.map(([l, v, c]) =>
    `<div class="kpi"><div class="lbl">${l}</div><div class="val" style="color:${c}">${v}</div></div>`
  ).join("");
})();

// ---- Tabs ----
document.querySelectorAll("nav.tabs button").forEach(btn => {
  btn.addEventListener("click", () => {
    document.querySelectorAll("nav.tabs button").forEach(b => b.classList.remove("active"));
    document.querySelectorAll(".tab-pane").forEach(p => p.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById(btn.dataset.tab).classList.add("active");
  });
});

// ---- Helper: Simple Line Chart ----
function drawLineChart(canvasId, series, opts = {}) {
  const c = document.getElementById(canvasId);
  const ctx = c.getContext("2d");
  const W = c.width, H = c.height;
  ctx.clearRect(0, 0, W, H);
  ctx.fillStyle = "#0e121a";
  ctx.fillRect(0, 0, W, H);

  const pad = { l: 48, r: opts.rightAxis ? 48 : 18, t: 22, b: 30 };
  const pw = W - pad.l - pad.r, ph = H - pad.t - pad.b;

  const leftSeries = series.filter(s => !s.right);
  const rightSeries = series.filter(s => s.right);
  const n = Math.max(...series.map(s => s.values.length), 1);

  // Optional phase bands
  if (opts.phases && opts.phases.length === n) {
    const palette = ["rgba(56,189,248,0.06)","rgba(167,139,250,0.06)","rgba(52,211,153,0.06)","rgba(251,191,36,0.07)","rgba(244,114,182,0.07)"];
    let i = 0, ci = 0;
    while (i < n) {
      let j = i;
      while (j < n && opts.phases[j] === opts.phases[i]) j++;
      const x0 = pad.l + (i / Math.max(1, n - 1)) * pw;
      const x1 = pad.l + (Math.min(n - 1, j) / Math.max(1, n - 1)) * pw;
      ctx.fillStyle = palette[ci % palette.length];
      ctx.fillRect(x0, pad.t, Math.max(2, x1 - x0), ph);
      ctx.fillStyle = "#64748b";
      ctx.font = "10px sans-serif";
      ctx.fillText(opts.phases[i].replace("Cur-","").replace("PFSP-",""), x0 + 3, pad.t + 11);
      i = j; ci++;
    }
  }

  function bounds(list, fixedMin, fixedMax) {
    const vals = list.flatMap(s => s.values).filter(Number.isFinite);
    if (!vals.length) return [0, 1];
    let mn = fixedMin != null ? fixedMin : Math.min(...vals);
    let mx = fixedMax != null ? fixedMax : Math.max(...vals);
    if (Math.abs(mx - mn) < 1e-6) { mn -= 1; mx += 1; }
    return [mn, mx];
  }
  const [lMin, lMax] = bounds(leftSeries, opts.yMin, opts.yMax);
  const [rMin, rMax] = bounds(rightSeries, opts.rMin, opts.rMax);

  // Grid
  ctx.strokeStyle = "#1e2738";
  ctx.lineWidth = 1;
  ctx.font = "10px sans-serif";
  for (let g = 0; g <= 4; g++) {
    const y = pad.t + (g / 4) * ph;
    ctx.beginPath(); ctx.moveTo(pad.l, y); ctx.lineTo(pad.l + pw, y); ctx.stroke();
    const lv = lMax - (g / 4) * (lMax - lMin);
    ctx.fillStyle = "#8b9bb4";
    ctx.textAlign = "right";
    ctx.fillText(lv.toFixed(opts.lDec ?? 1), pad.l - 6, y + 3);
    if (opts.rightAxis && rightSeries.length) {
      const rv = rMax - (g / 4) * (rMax - rMin);
      ctx.textAlign = "left";
      ctx.fillText(rv.toFixed(opts.rDec ?? 2), pad.l + pw + 6, y + 3);
    }
  }

  // Lines
  series.forEach(s => {
    const [mn, mx] = s.right ? [rMin, rMax] : [lMin, lMax];
    ctx.strokeStyle = s.color;
    ctx.lineWidth = 2;
    ctx.beginPath();
    s.values.forEach((v, idx) => {
      const x = pad.l + (idx / Math.max(1, n - 1)) * pw;
      const y = pad.t + (1 - (v - mn) / (mx - mn)) * ph;
      if (idx === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
    });
    ctx.stroke();
  });

  // Legend
  let lx = pad.l;
  ctx.textAlign = "left";
  series.forEach(s => {
    ctx.fillStyle = s.color;
    ctx.fillRect(lx, H - 15, 10, 4);
    ctx.fillStyle = "#cbd5e1";
    ctx.fillText(s.label, lx + 14, H - 10);
    lx += ctx.measureText(s.label).width + 28;
  });
}

// ---- Tab 1 Charts ----
(function initCurves() {
  const bc = DATA.bc || [];
  if (bc.length) {
    drawLineChart("cBc", [
      { label: "Move bal. acc %", values: bc.map(d => d.move_acc), color: "#38bdf8" },
      { label: "Aim bal. acc %", values: bc.map(d => d.aim_acc), color: "#34d399" },
      { label: "Combat bal. acc %", values: bc.map(d => d.combat_acc), color: "#fbbf24" },
      { label: "Loss (right)", values: bc.map(d => d.loss), color: "#f87171", right: true },
    ], { rightAxis: true, phases: bc.map(d => `R${d.round}`), yMin: 0, yMax: 100, lDec: 0, rDec: 2 });
  }
  const ppo = DATA.ppo || [];
  if (ppo.length) {
    const phases = ppo.map(d => d.phase);
    drawLineChart("cWinKd", [
      { label: "Win % (stage)", values: ppo.map(d => d.cum_win_rate), color: "#34d399" },
      { label: "K/D (right)", values: ppo.map(d => d.cum_kd), color: "#fbbf24", right: true },
    ], { rightAxis: true, phases, yMin: 0, yMax: 100, lDec: 0, rDec: 2 });

    drawLineChart("cRetEnt", [
      { label: "Mean Return", values: ppo.map(d => d.mean_ret), color: "#38bdf8" },
      { label: "Entropy (right)", values: ppo.map(d => d.entropy), color: "#a78bfa", right: true },
      { label: "KL vs BC (right)", values: ppo.map(d => d.kl), color: "#f472b6", right: true },
    ], { rightAxis: true, phases, lDec: 1, rDec: 2 });

    // Emergent tactics percentages
    const pct = (hist, idxs) => {
      const tot = hist.reduce((a, b) => a + b, 0) || 1;
      return 100 * idxs.reduce((a, i) => a + (hist[i] || 0), 0) / tot;
    };
    drawLineChart("cTactics", [
      { label: "Strafe (8-way) %", values: ppo.map(d => pct(d.move_hist, [0,1,2,3,4,5,6,7])), color: "#38bdf8" },
      { label: "A* Pursuit %", values: ppo.map(d => pct(d.move_hist, [9])), color: "#a78bfa" },
      { label: "Nav Cover %", values: ppo.map(d => pct(d.move_hist, [10])), color: "#34d399" },
      { label: "Fire Action %", values: ppo.map(d => pct(d.combat_hist, [1])), color: "#f87171" },
      { label: "Reload+Swap %", values: ppo.map(d => pct(d.combat_hist, [2,3])), color: "#fbbf24" },
    ], { phases, yMin: 0, yMax: 100, lDec: 0 });
  }
  const sc = DATA.scores || [];
  if (sc.length) {
    drawLineChart("cScores", [
      { label: "Checkpoint score", values: sc.map(d => d.score), color: "#38bdf8" },
      { label: "Parity (1.0)", values: sc.map(() => 1.0), color: "#475569" },
    ], { phases: sc.map(d => d.name.split("_")[0]), yMin: 0, lDec: 2 });
  }
})();

// ---- Tab 2: Elo & Payoff Matrix ----
(function initLeague() {
  const lg = DATA.league;
  if (!lg) return;
  const c = document.getElementById("cElo");
  const ctx = c.getContext("2d");
  const W = c.width, H = c.height;
  ctx.fillStyle = "#0e121a";
  ctx.fillRect(0, 0, W, H);

  const items = lg.contenders;
  const pad = { l: 55, r: 24, t: 24, b: 56 };
  const pw = W - pad.l - pad.r, ph = H - pad.t - pad.b;
  const elos = items.map(x => x.elo);
  const mn = Math.min(900, ...elos) - 40;
  const mx = Math.max(1300, ...elos) + 40;

  ctx.strokeStyle = "#1e2738";
  ctx.font = "11px sans-serif";
  for (let g = 0; g <= 4; g++) {
    const y = pad.t + (g / 4) * ph;
    ctx.beginPath(); ctx.moveTo(pad.l, y); ctx.lineTo(pad.l + pw, y); ctx.stroke();
    ctx.fillStyle = "#8b9bb4"; ctx.textAlign = "right";
    ctx.fillText(Math.round(mx - (g / 4) * (mx - mn)), pad.l - 8, y + 4);
  }

  const slotW = pw / items.length;
  items.forEach((it, idx) => {
    const bw = Math.min(64, slotW * 0.62);
    const x = pad.l + idx * slotW + (slotW - bw) / 2;
    const h = ((it.elo - mn) / (mx - mn)) * ph;
    const y = pad.t + ph - h;
    ctx.fillStyle = it.isNeural ? "#38bdf8" : "#64748b";
    ctx.fillRect(x, y, bw, h);
    ctx.fillStyle = "#e6edf7";
    ctx.textAlign = "center";
    ctx.font = "bold 11px sans-serif";
    ctx.fillText(Math.round(it.elo), x + bw / 2, y - 6);
    ctx.fillStyle = it.isNeural ? "#7dd3fc" : "#94a3b8";
    ctx.font = "11px sans-serif";
    ctx.fillText(it.name, x + bw / 2, pad.t + ph + 18);
    ctx.fillStyle = "#64748b";
    ctx.font = "9px sans-serif";
    ctx.fillText(it.isNeural ? "NEURAL" : "SCRIPTED", x + bw / 2, pad.t + ph + 32);
  });

  // Matrix table
  const host = document.getElementById("leagueMatrixHost");
  let html = `<table class="matrix"><thead><tr><th>Row ↓ vs Col →</th>`;
  items.forEach(c => { html += `<th>${c.name}</th>`; });
  html += `<th>Elo</th></tr></thead><tbody>`;
  items.forEach((row, i) => {
    html += `<tr><th>${row.name}</th>`;
    items.forEach((col, j) => {
      const w = lg.winMatrix[i][j];
      const kd = lg.kdMatrix[i][j];
      let bg = "#141923";
      if (i !== j) {
        const t = (w - 50) / 50; // -1..1
        if (t >= 0) bg = `rgba(52, 211, 153, ${(0.08 + t * 0.42).toFixed(2)})`;
        else bg = `rgba(248, 113, 113, ${(0.08 + (-t) * 0.42).toFixed(2)})`;
      }
      html += `<td style="background:${bg}" title="${row.name} vs ${col.name}: Win ${w}%, K/D ${kd}">${w.toFixed(0)}%<br><span style="color:#94a3b8;font-size:0.70rem">${kd.toFixed(2)} K/D</span></td>`;
    });
    html += `<td><strong>${Math.round(row.elo)}</strong></td></tr>`;
  });
  html += `</tbody></table>`;
  host.innerHTML = html;
})();

// ---- Tab 3: Mode & Weapon Mastery ----
let currentEvalMetric = "winPct";
function drawModeChart() {
  const ef = DATA.evalFinal;
  const e0 = DATA.evalGen0;
  const ev = DATA.evalVeteran;
  if (!ef) return;
  const c = document.getElementById("cModes");
  const ctx = c.getContext("2d");
  const W = c.width, H = c.height;
  ctx.fillStyle = "#0e121a";
  ctx.fillRect(0, 0, W, H);

  const suites = ef.suites;
  const pad = { l: 215, r: 50, t: 18, b: 28 };
  const pw = W - pad.l - pad.r, ph = H - pad.t - pad.b;
  const rowH = ph / suites.length;

  const vals = suites.map(s => s[currentEvalMetric]).concat(e0 ? e0.suites.map(s => s[currentEvalMetric]) : [],
                                                             ev ? ev.suites.map(s => s[currentEvalMetric]) : []);
  const maxV = currentEvalMetric === "winPct" ? 100 : Math.max(1.5, ...vals) * 1.12;

  ctx.strokeStyle = "#1e2738";
  ctx.font = "11px sans-serif";
  for (let g = 0; g <= 4; g++) {
    const x = pad.l + (g / 4) * pw;
    ctx.beginPath(); ctx.moveTo(x, pad.t); ctx.lineTo(x, pad.t + ph); ctx.stroke();
    ctx.fillStyle = "#8b9bb4"; ctx.textAlign = "center";
    const lbl = currentEvalMetric === "winPct" ? `${Math.round((g/4)*100)}%` : ((g/4)*maxV).toFixed(1);
    ctx.fillText(lbl, x, pad.t + ph + 16);
  }

  suites.forEach((s, idx) => {
    const y0 = pad.t + idx * rowH;
    const bh = Math.max(5, rowH * 0.24);
    const bar = (v, slot, fill, text, bold) => {
      const w = (v / maxV) * pw;
      const y = y0 + rowH * 0.1 + slot * (bh + 2);
      ctx.fillStyle = fill;
      ctx.fillRect(pad.l, y, w, bh);
      ctx.fillStyle = text;
      ctx.textAlign = "left";
      ctx.font = (bold ? "bold " : "") + "10px sans-serif";
      ctx.fillText(currentEvalMetric === "winPct" ? `${v.toFixed(0)}%` : v.toFixed(2), pad.l + w + 5, y + bh - 1);
    };
    ctx.fillStyle = "#e2e8f0";
    ctx.textAlign = "right";
    ctx.font = "12px sans-serif";
    ctx.fillText(s.name, pad.l - 10, y0 + rowH * 0.56);

    if (e0 && e0.suites[idx]) bar(e0.suites[idx][currentEvalMetric], 0, "#64748b", "#94a3b8", false);
    if (ev && ev.suites[idx]) bar(ev.suites[idx][currentEvalMetric], 1, "#b45309", "#fcd34d", false);
    bar(s[currentEvalMetric], 2, "#38bdf8", "#e0f2fe", true);
  });
}
document.querySelectorAll("[data-evalmetric]").forEach(btn => {
  btn.addEventListener("click", () => {
    document.querySelectorAll("[data-evalmetric]").forEach(b => b.classList.remove("primary"));
    btn.classList.add("primary");
    currentEvalMetric = btn.dataset.evalmetric;
    drawModeChart();
  });
});
drawModeChart();

// ---- Tab 4: Spatial Heatmaps ----
(function initHeatmaps() {
  const hms = DATA.heatmaps || [];
  if (!hms.length) return;
  const genSel = document.getElementById("hmGenSel");
  const mapSel = document.getElementById("hmMapSel");
  hms.forEach((h, i) => {
    const o = document.createElement("option");
    o.value = i; o.textContent = h.label;
    if (i === hms.length - 1) o.selected = true;
    genSel.appendChild(o);
  });
  hms[0].maps.forEach((m, i) => {
    const o = document.createElement("option");
    o.value = i; o.textContent = `${m.mapName} (${m.mapId})`;
    mapSel.appendChild(o);
  });

  function renderHeatmap() {
    const snap = hms[Number(genSel.value)];
    const m = snap.maps[Number(mapSel.value)];
    document.getElementById("hmTitle").textContent = `${snap.label} — ${m.mapName} (${m.kills.length} kills / ${m.deaths.length} deaths)`;
    const c = document.getElementById("cHeatmap");
    const ctx = c.getContext("2d");
    const W = c.width, H = c.height;
    ctx.fillStyle = "#080b10";
    ctx.fillRect(0, 0, W, H);

    const scale = Math.min((W - 24) / m.width, (H - 24) / m.height);
    const ox = (W - m.width * scale) / 2;
    const oy = (H - m.height * scale) / 2;

    const showOcc = document.getElementById("hmShowOcc").checked;
    const showKills = document.getElementById("hmShowKills").checked;
    const showDeaths = document.getElementById("hmShowDeaths").checked;
    const maxOcc = Math.max(1, ...m.occupancy);

    for (let y = 0; y < m.height; y++) {
      for (let x = 0; x < m.width; x++) {
        const idx = y * m.width + x;
        const wall = m.walls[idx] === "1";
        if (wall) {
          ctx.fillStyle = "#2b364a";
        } else {
          ctx.fillStyle = "#111620";
        }
        ctx.fillRect(ox + x * scale, oy + y * scale, scale + 0.4, scale + 0.4);
        if (!wall && showOcc && m.occupancy[idx] > 0) {
          const t = Math.pow(m.occupancy[idx] / maxOcc, 0.55);
          const r = Math.round(40 + 215 * t);
          const g = Math.round(60 + 140 * Math.sin(t * Math.PI));
          const b = Math.round(180 * (1 - t));
          ctx.fillStyle = `rgba(${r},${g},${b},${(0.22 + 0.72 * t).toFixed(2)})`;
          ctx.fillRect(ox + x * scale, oy + y * scale, scale, scale);
        }
      }
    }

    if (showKills) {
      ctx.fillStyle = "#34d399";
      ctx.strokeStyle = "#064e3b";
      ctx.lineWidth = 1.5;
      m.kills.forEach(([kx, ky]) => {
        ctx.beginPath();
        ctx.arc(ox + kx * scale, oy + ky * scale, Math.max(4, scale * 0.28), 0, Math.PI * 2);
        ctx.fill(); ctx.stroke();
      });
    }
    if (showDeaths) {
      ctx.strokeStyle = "#f87171";
      ctx.lineWidth = 2.2;
      m.deaths.forEach(([dx, dy]) => {
        const px = ox + dx * scale, py = oy + dy * scale, r = Math.max(4, scale * 0.28);
        ctx.beginPath();
        ctx.moveTo(px - r, py - r); ctx.lineTo(px + r, py + r);
        ctx.moveTo(px + r, py - r); ctx.lineTo(px - r, py + r);
        ctx.stroke();
      });
    }
  }

  ["hmGenSel","hmMapSel","hmShowOcc","hmShowKills","hmShowDeaths"].forEach(id => {
    document.getElementById(id).addEventListener("change", renderHeatmap);
  });
  renderHeatmap();
})();

// ---- Tab 5: Live Neural Brain Replay Viewer ----
(function initReplay() {
  const replays = DATA.replays || [];
  if (!replays.length) return;
  const sel = document.getElementById("rpSel");
  replays.forEach((r, i) => {
    const o = document.createElement("option");
    o.value = i; o.textContent = `${r.title} (${r.kills}K / ${r.deaths}D)`;
    if (i === Math.min(1, replays.length - 1)) o.selected = true;
    sel.appendChild(o);
  });

  function buildProbRows(hostId, names) {
    document.getElementById(hostId).innerHTML = names.map((nm, i) =>
      `<div class="prob-row" id="${hostId}_${i}"><span>${nm}</span><div class="prob-bar-bg"><div class="prob-bar-fill" style="width:0%"></div></div><span class="pct">0%</span></div>`
    ).join("");
  }
  buildProbRows("rpMoveProbs", MOVE_NAMES);
  buildProbRows("rpAimProbs", AIM_NAMES);
  buildProbRows("rpCombatProbs", CMB_NAMES);

  let rpIdx = Number(sel.value);
  let frameIdx = 0;
  let playing = false;
  let accMs = 0;
  let lastTs = 0;

  const scrub = document.getElementById("rpScrub");
  const playBtn = document.getElementById("rpPlayBtn");

  function loadReplay(idx) {
    rpIdx = idx;
    frameIdx = 0;
    const rp = replays[rpIdx];
    scrub.max = Math.max(0, rp.frames.length - 1);
    scrub.value = 0;
    renderFrame();
  }

  function updateProbGroup(hostId, probs, chosen) {
    for (let i = 0; i < probs.length; i++) {
      const row = document.getElementById(`${hostId}_${i}`);
      row.classList.toggle("chosen", i === chosen);
      row.querySelector(".prob-bar-fill").style.width = `${(probs[i] * 100).toFixed(1)}%`;
      row.querySelector(".pct").textContent = `${Math.round(probs[i] * 100)}%`;
    }
  }

  function drawValueSpark(rp, curIdx) {
    const c = document.getElementById("cValueSpark");
    const ctx = c.getContext("2d");
    const W = c.width, H = c.height;
    ctx.fillStyle = "#0a0d13";
    ctx.fillRect(0, 0, W, H);
    const vals = rp.frames.map(f => f.v ?? 0);
    if (!vals.length) return;
    const mn = Math.min(-0.5, ...vals);
    const mx = Math.max(0.5, ...vals);
    const yZero = H - 10 - ((0 - mn) / (mx - mn)) * (H - 20);
    ctx.strokeStyle = "#1e293b";
    ctx.beginPath(); ctx.moveTo(0, yZero); ctx.lineTo(W, yZero); ctx.stroke();

    ctx.strokeStyle = "#a78bfa";
    ctx.lineWidth = 1.8;
    ctx.beginPath();
    vals.forEach((v, i) => {
      const x = (i / Math.max(1, vals.length - 1)) * W;
      const y = H - 10 - ((v - mn) / (mx - mn)) * (H - 20);
      if (i === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
    });
    ctx.stroke();

    const cx = (curIdx / Math.max(1, vals.length - 1)) * W;
    ctx.strokeStyle = "#38bdf8";
    ctx.lineWidth = 1.5;
    ctx.beginPath(); ctx.moveTo(cx, 0); ctx.lineTo(cx, H); ctx.stroke();
    ctx.fillStyle = "#e2e8f0";
    ctx.font = "11px sans-serif";
    ctx.fillText(`V(s) = ${(vals[curIdx] ?? 0).toFixed(2)}`, 8, 15);
  }

  function drawGruStrip(hVec) {
    const c = document.getElementById("cGruStrip");
    const ctx = c.getContext("2d");
    const W = c.width, H = c.height;
    ctx.clearRect(0, 0, W, H);
    const cols = 16, rows = 8;
    const cw = W / cols, ch = H / rows;
    for (let i = 0; i < 128; i++) {
      const v = (hVec[i] || 0) / 100; // -1..1
      const col = i % cols, row = Math.floor(i / cols);
      if (v >= 0) ctx.fillStyle = `rgb(${Math.round(30 + 220*v)}, ${Math.round(35 + 150*v)}, 35)`;
      else {
        const av = -v;
        ctx.fillStyle = `rgb(25, ${Math.round(40 + 130*av)}, ${Math.round(55 + 195*av)})`;
      }
      ctx.fillRect(col * cw + 1, row * ch + 1, cw - 2, ch - 2);
    }
  }

  function renderFrame() {
    const rp = replays[rpIdx];
    if (!rp || !rp.frames.length) return;
    const fr = rp.frames[frameIdx];
    document.getElementById("rpTime").textContent = `${fr.t.toFixed(2)}s  (${fr.score[0]}K / ${fr.score[1]}D)`;
    scrub.value = frameIdx;

    // Flags
    const [cone, vis, cov, dmg, rel, mag] = fr.flags;
    document.getElementById("rpFlags").innerHTML =
      `<span class="badge ${vis ? "on" : ""}">LOS Enemy: ${vis ? "YES" : "NO"}</span>` +
      `<span class="badge ${cov ? "on" : ""}">In Cover: ${cov ? "YES" : "NO"}</span>` +
      `<span class="badge ${cone ? "on" : ""}">Flashlight Cone: ${cone ? "ON" : "OFF"}</span>` +
      `<span class="badge ${dmg ? "warn" : ""}">Under Fire</span>` +
      `<span class="badge">Mag: ${mag}%${rel ? " (RELOADING)" : ""}</span>`;

    updateProbGroup("rpMoveProbs", fr.moveP, fr.act[0]);
    updateProbGroup("rpAimProbs", fr.aimP, fr.act[1]);
    updateProbGroup("rpCombatProbs", fr.combatP, fr.act[2]);
    drawGruStrip(fr.h);
    drawValueSpark(rp, frameIdx);

    // Draw 2D Arena canvas
    const c = document.getElementById("cReplay");
    const ctx = c.getContext("2d");
    const W = c.width, H = c.height;
    ctx.fillStyle = (rp.isFlashlight || rp.isManhunt) ? "#05070b" : "#0b0f17";
    ctx.fillRect(0, 0, W, H);

    const mapW = rp.width * rp.tileSize;
    const mapH = rp.height * rp.tileSize;
    const scale = Math.min((W - 20) / mapW, (H - 20) / mapH);
    const ox = (W - mapW * scale) / 2;
    const oy = (H - mapH * scale) / 2;

    // Walls
    const ts = rp.tileSize * scale;
    for (let y = 0; y < rp.height; y++) {
      for (let x = 0; x < rp.width; x++) {
        const wall = rp.walls[y * rp.width + x] === "1";
        ctx.fillStyle = wall ? "#2b364a" : ((rp.isFlashlight || rp.isManhunt) ? "#0c111a" : "#141b28");
        ctx.fillRect(ox + x * ts, oy + y * ts, ts + 0.4, ts + 0.4);
      }
    }

    // Learner radial sensor rays + flashlight cone
    const learnerIdx = rp.bots.findIndex(b => b.isLearner);
    const lb = learnerIdx >= 0 ? fr.bots[learnerIdx] : null;
    if (lb && lb[3] === 1) {
      const lx = ox + lb[0] * scale;
      const ly = oy + lb[1] * scale;
      const laim = lb[2];

      if (cone) {
        const coneRange = 220 * scale;
        const halfAng = 0.56;
        const grad = ctx.createRadialGradient(lx, ly, 4, lx, ly, coneRange);
        grad.addColorStop(0, "rgba(253, 224, 71, 0.30)");
        grad.addColorStop(1, "rgba(253, 224, 71, 0.0)");
        ctx.fillStyle = grad;
        ctx.beginPath();
        ctx.moveTo(lx, ly);
        ctx.arc(lx, ly, coneRange, laim - halfAng, laim + halfAng);
        ctx.closePath();
        ctx.fill();
      }

      // 12 radial wall whiskers (world-space compass rays, max 160 px)
      for (let r = 0; r < 12; r++) {
        const ang = (r * Math.PI * 2) / 12;
        const dist = fr.rays[r] * 160 * scale;
        ctx.strokeStyle = fr.rays[r] < 0.25 ? "rgba(248,113,113,0.55)" : "rgba(56,189,248,0.28)";
        ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.moveTo(lx, ly);
        ctx.lineTo(lx + Math.cos(ang) * dist, ly + Math.sin(ang) * dist);
        ctx.stroke();
      }
    }

    // Shots
    fr.shots.forEach(([bIdx, sx, sy, ang]) => {
      const px = ox + sx * scale, py = oy + sy * scale;
      ctx.strokeStyle = bIdx === learnerIdx ? "#38bdf8" : "#fbbf24";
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.moveTo(px, py);
      ctx.lineTo(px + Math.cos(ang) * 95 * scale, py + Math.sin(ang) * 95 * scale);
      ctx.stroke();
    });

    // Kills
    fr.kills.forEach(([, , kx, ky]) => {
      ctx.strokeStyle = "#f87171";
      ctx.lineWidth = 2.5;
      ctx.beginPath();
      ctx.arc(ox + kx * scale, oy + ky * scale, 12, 0, Math.PI * 2);
      ctx.stroke();
    });

    // Bots
    fr.bots.forEach((b, i) => {
      const meta = rp.bots[i];
      if (b[3] !== 1) return;
      const px = ox + b[0] * scale;
      const py = oy + b[1] * scale;
      const aim = b[2];
      const hpFrac = b[4] / Math.max(1, b[5]);
      const isSameTeam = learnerIdx >= 0 && rp.bots[learnerIdx].team !== 0 && rp.bots[learnerIdx].team === meta.team;
      let fill = "#f87171";
      if (meta.isLearner) fill = "#38bdf8";
      else if (meta.isHunter) fill = "#ef4444";
      else if (isSameTeam) fill = "#34d399";

      const rad = meta.isHunter ? 8.5 : 6.5;
      ctx.fillStyle = fill;
      ctx.beginPath(); ctx.arc(px, py, rad, 0, Math.PI * 2); ctx.fill();
      ctx.strokeStyle = "#fff"; ctx.lineWidth = meta.isLearner ? 2 : 1; ctx.stroke();

      // Aim tick
      ctx.strokeStyle = "#fff";
      ctx.lineWidth = 1.6;
      ctx.beginPath();
      ctx.moveTo(px, py);
      ctx.lineTo(px + Math.cos(aim) * (rad + 7), py + Math.sin(aim) * (rad + 7));
      ctx.stroke();

      // HP bar + weapon label
      ctx.fillStyle = "#111";
      ctx.fillRect(px - 12, py - rad - 8, 24, 3);
      ctx.fillStyle = hpFrac > 0.4 ? "#34d399" : "#f87171";
      ctx.fillRect(px - 12, py - rad - 8, 24 * hpFrac, 3);
      ctx.fillStyle = "#cbd5e1";
      ctx.font = "9px sans-serif";
      ctx.textAlign = "center";
      ctx.fillText(meta.isLearner ? `NEURAL (${b[7]})` : (meta.isHunter ? "PIGGY" : meta.name), px, py + rad + 11);
    });
  }

  function loop(ts) {
    if (playing) {
      if (!lastTs) lastTs = ts;
      const dt = ts - lastTs;
      lastTs = ts;
      const spd = Number(document.getElementById("rpSpeed").value);
      accMs += dt * spd;
      const stepMs = 50;
      if (accMs >= stepMs) {
        const adv = Math.floor(accMs / stepMs);
        accMs -= adv * stepMs;
        const rp = replays[rpIdx];
        frameIdx = (frameIdx + adv) % rp.frames.length;
        renderFrame();
      }
    } else {
      lastTs = 0;
    }
    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);

  playBtn.addEventListener("click", () => {
    playing = !playing;
    playBtn.textContent = playing ? "Pause" : "Play";
  });
  document.getElementById("rpStepBack").addEventListener("click", () => {
    playing = false; playBtn.textContent = "Play";
    frameIdx = Math.max(0, frameIdx - 1); renderFrame();
  });
  document.getElementById("rpStepFwd").addEventListener("click", () => {
    playing = false; playBtn.textContent = "Play";
    frameIdx = Math.min(replays[rpIdx].frames.length - 1, frameIdx + 1); renderFrame();
  });
  scrub.addEventListener("input", () => {
    frameIdx = Number(scrub.value); renderFrame();
  });
  sel.addEventListener("change", () => loadReplay(Number(sel.value)));
  loadReplay(rpIdx);
})();
</script>
</body>
</html>
"""


if __name__ == "__main__":
    sys.exit(_main())
