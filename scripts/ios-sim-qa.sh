#!/usr/bin/env bash
# Headless iPhone 17 Pro Max (iOS 26.5) Simulator QA Capture Pipeline
# Rules enforced:
#   1. NEVER opens Simulator.app GUI window (zero pop-up on user's Desktop 1 / Desktop 3!)
#      If visual inspection is ever needed, Simulator.app belongs ONLY on macOS Desktop 2.
#   2. ALWAYS launches with -aibaSilent 1 (100% muted; no audio tests during 09:00-19:00 CST!).
#   3. ALWAYS shuts down aiBABasketball + booted Simulator upon completion (zero SimMetalHost/CPU drain)
#      unless --keep-running is explicitly passed.
#   4. Unity export runs serialized through scripts/unity-run-locked.sh (no Unity stacking).
# Usage:
#   bash scripts/ios-sim-qa.sh [--skip-unity] [--record-sec 6] [--keep-running] [output_dir]
set -euo pipefail

export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer
SIM_UDID="CD2E21A1-B265-479D-A04C-36B027FC7513" # iPhone 17 Pro Max (iOS 26.5)
BUNDLE_ID="com.aiba.basketball.dev"
UNITY_BIN="/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity"
SIM_XCODE_DIR="UnityProject/Builds/NightSprint-iOS-Sim"
SIM_DERIVED_DIR="UnityProject/Builds/NightSprint-iOS-Sim-Derived"

SKIP_UNITY=0
RECORD_SEC=0
KEEP_RUNNING=0
OUT_DIR="artifacts/ios-sim-qa"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --skip-unity) SKIP_UNITY=1; shift ;;
    --record-sec) RECORD_SEC="${2:-6}"; shift 2 ;;
    --keep-running) KEEP_RUNNING=1; shift ;;
    *) OUT_DIR="$1"; shift ;;
  esac
done

cleanup_sim() {
  if [[ "$KEEP_RUNNING" -eq 0 ]]; then
    xcrun simctl terminate "$SIM_UDID" "$BUNDLE_ID" >/dev/null 2>&1 || true
    xcrun simctl shutdown "$SIM_UDID" >/dev/null 2>&1 || true
  fi
}
trap cleanup_sim EXIT INT TERM

mkdir -p "$OUT_DIR"

if [[ "$SKIP_UNITY" -eq 0 ]]; then
  echo "[ios-sim-qa] Exporting Unity iOS Simulator Xcode project (serialized lock)..."
  bash scripts/unity-run-locked.sh --timeout 600 -- \
    "$UNITY_BIN" -batchmode -quit \
      -projectPath UnityProject \
      -buildTarget iOS \
      -executeMethod AiBA.Platform.Editor.IosBuildPipeline.ExportXcodeSimulatorProject \
      -aibaOutputDir Builds/NightSprint-iOS-Sim \
      -logFile "$OUT_DIR/unity-sim-export.log"
fi

echo "[ios-sim-qa] Building native Apple Silicon arm64 iphonesimulator app..."
xcodebuild \
  -project "$SIM_XCODE_DIR/Unity-iPhone.xcodeproj" \
  -scheme Unity-iPhone \
  -configuration Debug \
  -sdk iphonesimulator \
  -arch arm64 \
  ONLY_ACTIVE_ARCH=NO \
  -derivedDataPath "$SIM_DERIVED_DIR" \
  CODE_SIGNING_ALLOWED=NO \
  build > "$OUT_DIR/xcodebuild-sim.log" 2>&1

APP_PATH=$(ls -d "$SIM_DERIVED_DIR/Build/Products/Debug-iphonesimulator/"*.app | head -n 1)
echo "[ios-sim-qa] Built: $APP_PATH"

# Headless boot (NEVER invokes 'open -a Simulator' -> zero focus steal on Desktop 1/3!)
xcrun simctl boot "$SIM_UDID" 2>/dev/null || true
xcrun simctl bootstatus "$SIM_UDID" -b

# Install & launch silently (-aibaSilent 1)
xcrun simctl terminate "$SIM_UDID" "$BUNDLE_ID" 2>/dev/null || true
xcrun simctl install "$SIM_UDID" "$APP_PATH"
xcrun simctl launch "$SIM_UDID" "$BUNDLE_ID" -aibaSilent 1

echo "[ios-sim-qa] Polling for Unity Metal first frame on iPhone 17 Pro Max Simulator (max 20s)..."
SHOT_PATH="$OUT_DIR/01_sim_boot_or_menu.png"
for _attempt in $(seq 1 13); do
  sleep 1.5
  xcrun simctl io "$SIM_UDID" screenshot "$SHOT_PATH" >/dev/null 2>&1 || true
  sz=$(stat -f%z "$SHOT_PATH" 2>/dev/null || echo 0)
  if [[ "$sz" -gt 150000 ]]; then
    echo "[ios-sim-qa] Rendered frame ready (${sz} bytes, attempt=${_attempt})."
    break
  fi
done
echo "[ios-sim-qa] Captured: $SHOT_PATH"

if [[ "$RECORD_SEC" -gt 0 ]]; then
  echo "[ios-sim-qa] Recording ${RECORD_SEC}s silent MP4 video..."
  xcrun simctl io "$SIM_UDID" recordVideo --codec=h264 --force "$OUT_DIR/sim_demo.mp4" &
  REC_PID=$!
  sleep "$RECORD_SEC"
  kill -INT "$REC_PID" 2>/dev/null || true
  wait "$REC_PID" 2>/dev/null || true
  echo "[ios-sim-qa] Recorded: $OUT_DIR/sim_demo.mp4"
fi

echo "[ios-sim-qa] DONE (headless & silent, zero Desktop 1/3 interruption)."
