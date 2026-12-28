#!/usr/bin/env bash
# End-to-end macOS developer helper for NH44 using Blood + official Unity CLI (1.0+ / Pipeline 1.2.0).
#
# Usage:
#   ./scripts/dev-mac.sh all       # build Blood .dylib, verify Unity project, open Unity via CLI
#   ./scripts/dev-mac.sh blood     # blood check, test, build libnh44_sim.dylib -> Unity Plugins/macOS
#   ./scripts/dev-mac.sh preview   # start live NH-44 corridor monitor at http://localhost:4444/
#   ./scripts/dev-mac.sh verify    # unity doctor + unity projects verify
#   ./scripts/dev-mac.sh open      # unity open NH44 --until-ready
#   ./scripts/dev-mac.sh status    # inspect running Unity Editor status via Pipeline CLI

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SIM_DIR="$REPO_ROOT/nh44-sim"
UNITY_DIR="$REPO_ROOT/NH44"
MAC_PLUGIN_DIR="$UNITY_DIR/Assets/Plugins/macOS"
DYLIB_OUT="$SIM_DIR/dist/libnh44_sim.dylib"
PORT="${PORT:-4444}"
NPC_COUNT="${NPC_COUNT:-1200}"

need_cmd() {
  if ! command -v "$1" >/dev/null 2>&1; then
    echo "Missing required command: $1" >&2
    exit 1
  fi
}

build_blood() {
  export PATH="$HOME/.blood/bin:$PATH"
  need_cmd blood
  echo "[NH44] Building Blood simulation core for $(uname -s)/$(uname -m)..."
  mkdir -p "$SIM_DIR/dist" "$MAC_PLUGIN_DIR"
  (
    cd "$SIM_DIR"
    blood check
    blood test
    blood build nh44_sim --emit cdylib --emit-header dist/nh44_sim.h -o dist/libnh44_sim.dylib
  )
  cp -f "$DYLIB_OUT" "$MAC_PLUGIN_DIR/libnh44_sim.dylib"
  echo "[NH44] Installed $MAC_PLUGIN_DIR/libnh44_sim.dylib"
}

verify_unity() {
  need_cmd unity
  echo "[NH44] Running Unity CLI preflight..."
  unity --version
  unity doctor || true
  unity projects verify "$UNITY_DIR" || echo "[NH44] Note: open Unity once to regenerate any missing .meta files, then commit them."
}

open_unity() {
  need_cmd unity
  if unity editors 2>/dev/null | grep -qi "No editors installed"; then
    echo "[NH44] Unity Editor 6000.7.1f1 is not installed yet."
    echo "[NH44] Run: unity install 6000.7.1f1"
    exit 4
  fi
  echo "[NH44] Opening NH44 in Unity Editor via Unity CLI (waiting until Pipeline is ready)..."
  unity open "$UNITY_DIR" --until-ready
  unity command --project-path "$UNITY_DIR" editor status --result-only || true
}

status_unity() {
  need_cmd unity
  unity command --project-path "$UNITY_DIR" editor status --result-only
}

run_preview() {
  need_cmd python3
  if [[ ! -f "$DYLIB_OUT" && ! -f "$MAC_PLUGIN_DIR/libnh44_sim.dylib" ]]; then
    build_blood
  fi
  echo "[NH44] Starting live corridor monitor on http://localhost:${PORT}/ ..."
  exec python3 "$REPO_ROOT/live-preview/server.py" --port "$PORT" --npc-count "$NPC_COUNT"
}

CMD="${1:-all}"
case "$CMD" in
  blood)   build_blood ;;
  verify)  verify_unity ;;
  open)    open_unity ;;
  status)  status_unity ;;
  preview) run_preview ;;
  all)
    build_blood
    verify_unity
    open_unity
    ;;
  *)
    echo "Usage: $0 {all|blood|verify|open|status|preview}" >&2
    exit 2
    ;;
esac
