#!/bin/sh
# Run one of the project's editor entry points without opening the editor:
#
#   tools/unity.sh RenderSampleFrames   # bundled house -> Output/sample_*.png
#   tools/unity.sh RenderCameraMoves    # short camera moves -> Output/move_*.png
#   tools/unity.sh RenderReprojectedMoves  # the moves through the network,
#                                       # with and without temporal reprojection
#   tools/unity.sh BuildDemo            # realtime demo player -> Builds/
#   tools/unity.sh BuildExporter        # SUNCG data exporter player -> Builds/
#
# Extra arguments are passed on to Unity (for example -outputPath <dir>).
# Set UNITY to the editor binary if it is not in the default Unity Hub
# location for macOS.
set -e
method="$1"; shift
root="$(cd "$(dirname "$0")/.." && pwd)"
version="$(sed -n 's/^m_EditorVersion: //p' "$root/ProjectSettings/ProjectVersion.txt")"
unity="${UNITY:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
log="$root/Logs/$method.log"
mkdir -p "$root/Logs"
status=0
"$unity" -batchmode -quit -projectPath "$root" -executeMethod "NeuralRenderingTools.$method" -logFile "$log" "$@" || status=$?
grep -E "error CS|^Neural Rendering:|Exception:|Shader error" "$log" | sort -u | head -40
echo "Full log: Logs/$method.log"
exit $status
