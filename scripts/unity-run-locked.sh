#!/usr/bin/env bash
# Global serialized Unity runner for Apple M4 (10-core / 24GB RAM).
# Enforces:
#   1. Atomic mutex (/tmp/aiba-unity.lock) + active Unity process check -> NEVER stack 2+ Unity instances.
#   2. Hard execution timeout (--timeout SEC, default 300) -> kills hung Unity + child workers & logs it.
#   3. Guaranteed cleanup on EXIT/INT/TERM.
# Usage:
#   bash scripts/unity-run-locked.sh [--timeout 300] [--wait-lock 600] -- /Applications/.../Unity -batchmode -quit ...
set -euo pipefail

LOCK_DIR="/tmp/aiba-unity.lock"
OWNER_FILE="$LOCK_DIR/owner.txt"
TIMEOUT_LOG="/tmp/aiba-unity-timeouts.log"
TIMEOUT_SEC=300
WAIT_LOCK_SEC=600

while [[ $# -gt 0 ]]; do
  case "$1" in
    --timeout) TIMEOUT_SEC="${2:-300}"; shift 2 ;;
    --wait-lock) WAIT_LOCK_SEC="${2:-600}"; shift 2 ;;
    --) shift; break ;;
    *) break ;;
  esac
done

if [[ $# -eq 0 ]]; then
  echo "[unity-run-locked] ERROR: missing Unity command after '--'" >&2
  exit 2
fi

LOCK_HELD=0
CHILD_PID=""

kill_tree() {
  local pid="$1"
  if [[ -z "$pid" ]]; then return 0; fi
  pkill -P "$pid" 2>/dev/null || true
  kill -TERM "$pid" 2>/dev/null || true
  sleep 2
  pkill -9 -P "$pid" 2>/dev/null || true
  kill -9 "$pid" 2>/dev/null || true
}

cleanup() {
  if [[ -n "$CHILD_PID" ]] && kill -0 "$CHILD_PID" 2>/dev/null; then
    kill_tree "$CHILD_PID"
  fi
  if [[ "$LOCK_HELD" -eq 1 ]]; then
    rm -rf "$LOCK_DIR" 2>/dev/null || true
  fi
}
trap cleanup EXIT INT TERM

deadline=$(( $(date +%s) + WAIT_LOCK_SEC ))
while true; do
  # Reap stale lock if owner script PID is dead
  if [[ -d "$LOCK_DIR" && -f "$OWNER_FILE" ]]; then
    old_pid=$(awk -F= '/^pid=/{print $2}' "$OWNER_FILE" 2>/dev/null || true)
    if [[ -n "$old_pid" ]] && ! kill -0 "$old_pid" 2>/dev/null; then
      echo "[unity-run-locked] Reaping stale lock from dead PID $old_pid"
      rm -rf "$LOCK_DIR" 2>/dev/null || true
    fi
  fi

  # Also wait if an unlocked Unity.app process (e.g. another agent without wrapper) is still active
  active_unity=$(pgrep -f "Unity.app/Contents/MacOS/Unity" || true)
  if [[ -z "$active_unity" ]] && mkdir "$LOCK_DIR" 2>/dev/null; then
    LOCK_HELD=1
    {
      echo "pid=$$"
      echo "started=$(date -Iseconds)"
      echo "cmd=$*"
    } > "$OWNER_FILE"
    break
  fi

  now=$(date +%s)
  if [[ "$now" -ge "$deadline" ]]; then
    echo "[unity-run-locked] ERROR: timed out waiting ${WAIT_LOCK_SEC}s for Unity lock (active=${active_unity:-lock})" >&2
    exit 124
  fi
  echo "[unity-run-locked] Waiting for active Unity to finish (pids: ${active_unity:-locked})..."
  sleep 3
done

echo "[unity-run-locked] Acquired Unity lock (timeout=${TIMEOUT_SEC}s): $*"
"$@" &
CHILD_PID=$!

# Watchdog for hung Unity tasks
(
  sleep "$TIMEOUT_SEC"
  if kill -0 "$CHILD_PID" 2>/dev/null; then
    echo "[$(date -Iseconds)] TIMEOUT (${TIMEOUT_SEC}s) killing Unity PID=$CHILD_PID cmd=$*" | tee -a "$TIMEOUT_LOG" >&2
    kill_tree "$CHILD_PID"
  fi
) &
WATCHDOG_PID=$!

set +e
wait "$CHILD_PID"
rc=$?
set -e
CHILD_PID=""

kill "$WATCHDOG_PID" 2>/dev/null || true
wait "$WATCHDOG_PID" 2>/dev/null || true

exit "$rc"
