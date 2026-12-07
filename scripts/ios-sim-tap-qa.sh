#!/usr/bin/env bash
# Option D: Native Headless Silent XCUITest Real Coordinate Tap Runner (0 brew, 0 idb, 0 Desktop 1/3 popup).
# Automatically terminates aiBABasketball & shuts down the booted Simulator on EXIT so GPU/CPU never leaks.
#
# Step DSL (comma-separated):
#   waitready:<maxSec>     Poll screen until Metal frame >150KB (default 20s)
#   wait:<sec>             Sleep <sec> seconds
#   tap:<nx>:<ny>          Real UIKit tap at normalized coordinates [0..1, 0..1]
#   press:<nx>:<ny>:<sec>  Real UIKit press-and-hold (e.g. charge shot!)
#   shot:<name>            Save real PNG screenshot to <out_dir>/<name>.png
#
# Usage:
#   bash scripts/ios-sim-tap-qa.sh "<steps>" [output_dir]
set -euo pipefail

export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer
SIM_UDID="CD2E21A1-B265-479D-A04C-36B027FC7513" # iPhone 17 Pro Max (iOS 26.5)
BUNDLE_ID="com.aiba.basketball.dev"
APP_PATH="UnityProject/Builds/NightSprint-iOS-Sim-Derived/Build/Products/Debug-iphonesimulator/aiBABasketball.app"
RUNNER_PROJ="tools/ios-sim-tap-runner/AiBASimTapRunner.xcodeproj"
RUNNER_DERIVED="/tmp/aiba-sim-tap-derived"

STEPS="${1:-waitready:20,shot:01_menu}"
OUT_DIR="${2:-artifacts/ios-sim-tap-qa}"
mkdir -p "$OUT_DIR"
ABS_OUT_DIR="$(cd "$OUT_DIR" && pwd)"

if [[ ! -d "$APP_PATH" ]]; then
  echo "[ios-sim-tap-qa] ERROR: simulator app missing at $APP_PATH. Run scripts/ios-sim-qa.sh first." >&2
  exit 1
fi

cleanup_sim() {
  xcrun simctl terminate "$SIM_UDID" "$BUNDLE_ID" >/dev/null 2>&1 || true
  xcrun simctl shutdown "$SIM_UDID" >/dev/null 2>&1 || true
}
trap cleanup_sim EXIT INT TERM

echo "[ios-sim-tap-qa] Booting headless silent iPhone 17 Pro Max Simulator..."
xcrun simctl boot "$SIM_UDID" >/dev/null 2>&1 || true
xcrun simctl bootstatus "$SIM_UDID" -b
xcrun simctl install "$SIM_UDID" "$APP_PATH"

echo "[ios-sim-tap-qa] Executing XCUITest steps: $STEPS"
TEST_RUNNER_AIBA_BUNDLE_ID="$BUNDLE_ID" \
TEST_RUNNER_AIBA_TAP_STEPS="$STEPS" \
TEST_RUNNER_AIBA_TAP_OUT_DIR="$ABS_OUT_DIR" \
xcodebuild \
  -project "$RUNNER_PROJ" \
  -scheme AiBASimTapTests \
  -configuration Debug \
  -destination "platform=iOS Simulator,id=$SIM_UDID" \
  -derivedDataPath "$RUNNER_DERIVED" \
  CODE_SIGNING_ALLOWED=NO \
  test > "$ABS_OUT_DIR/xcuitest-tap.log" 2>&1 \
|| {
  echo "[ios-sim-tap-qa] XCUITest FAILED. Tail of $ABS_OUT_DIR/xcuitest-tap.log:" >&2
  tail -n 35 "$ABS_OUT_DIR/xcuitest-tap.log" >&2
  exit 1
}

echo "[ios-sim-tap-qa] SUCCESS! Screenshots in $ABS_OUT_DIR:"
ls -lh "$ABS_OUT_DIR"/*.png
