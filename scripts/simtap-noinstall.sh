#!/usr/bin/env bash
# 基于 ios-sim-tap-qa.sh 改造：不 install（保持模拟器内最新 1.0.34/44 包不动）、不 shutdown。
# 用法: bash simtap.sh "<steps>" <out_dir>
set -euo pipefail

export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer
SIM_UDID="CD2E21A1-B265-479D-A04C-36B027FC7513"
BUNDLE_ID="com.aiba.basketball.dev"
RUNNER_PROJ="tools/ios-sim-tap-runner/AiBASimTapRunner.xcodeproj"
RUNNER_DERIVED="/tmp/aiba-sim-tap-derived"

STEPS="${1:-waitready:25,shot:01}"
OUT_DIR="${2:-artifacts/ios-multicam-ios-side}"
mkdir -p "$OUT_DIR"
ABS_OUT_DIR="$(cd "$OUT_DIR" && pwd)"

echo "[simtap] installed pkg: $(/usr/libexec/PlistBuddy -c 'Print :CFBundleVersion' "$(xcrun simctl get_app_container "$SIM_UDID" "$BUNDLE_ID")/Info.plist" 2>/dev/null)"
echo "[simtap] steps: $STEPS"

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
  echo "[simtap] FAILED, tail:"; tail -n 30 "$ABS_OUT_DIR/xcuitest-tap.log"; exit 1;
}

echo "[simtap] done:"; ls -1 "$ABS_OUT_DIR"/*.png 2>/dev/null | tail -20
