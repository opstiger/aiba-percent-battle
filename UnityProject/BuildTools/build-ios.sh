#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
UNITY_BIN="${AIBA_UNITY_BIN:-/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity}"
OUT_DIR="${1:-${PROJECT_DIR}/Builds/iOS}"
LOG_FILE="${AIBA_UNITY_BUILD_LOG:-${PROJECT_DIR}/Logs/ios-export.log}"

if [[ ! -x "${UNITY_BIN}" ]]; then
  echo "Unity binary not found at: ${UNITY_BIN}" >&2
  echo "Set AIBA_UNITY_BIN to Unity 6000.3.29f1 executable." >&2
  exit 1
fi

mkdir -p "$(dirname "${LOG_FILE}")" "${OUT_DIR}"

echo "[AiBA][IOS-01] Exporting Xcode project..."
echo "  Unity:   ${UNITY_BIN}"
echo "  Project: ${PROJECT_DIR}"
echo "  Output:  ${OUT_DIR}"
echo "  Log:     ${LOG_FILE}"

"${UNITY_BIN}" \
  -batchmode \
  -nographics \
  -quit \
  -projectPath "${PROJECT_DIR}" \
  -buildTarget iOS \
  -executeMethod AiBA.Platform.Editor.IosBuildPipeline.ExportXcodeProject \
  -aibaOutputDir "${OUT_DIR}" \
  -logFile "${LOG_FILE}"

echo "[AiBA][IOS-01] Export finished. Xcode project:"
ls -la "${OUT_DIR}/Unity-iPhone.xcodeproj"
