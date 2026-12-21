#!/usr/bin/env bash
# Synthetic runner-only media. Both sources use the actual emulator camera.
# Ref: https://developer.android.com/studio/run/emulator-commandline
set -euo pipefail
case "${1:-}" in
  imagefile|videofile) ;;
  *) echo "Unsupported camera fixture mode" >&2; exit 1 ;;
esac
png="${RUNNER_TEMP:?}/paker-ci-camera.png"
project=tests/LanQrCameraFixture/LanQrCameraFixture.csproj
dotnet run --no-build -c Release --project "$project" -- "$png"
if [[ $1 == videofile ]]; then
  command -v ffmpeg >/dev/null
  video="${RUNNER_TEMP}/paker-ci-camera.mp4"
  raw="${RUNNER_TEMP}/paker-ci-camera-video.raw"
  frame="${RUNNER_TEMP}/paker-ci-camera-video-frame.bin"
  trap 'rm -f -- "$raw" "$frame"' EXIT
  # The same portrait PNG is repeated at a conservative frame rate long
  # enough for cold boot and the actual scanning UI. No external content.
  ffmpeg -hide_banner -loglevel error -y -loop 1 -framerate 5 -i "$png" \
      -t 420 -c:v libx264 -preset ultrafast -crf 12 -pix_fmt yuv420p -g 25 \
      -movflags +faststart "$video"
  ffmpeg -hide_banner -loglevel error -y -i "$video" -frames:v 1 -pix_fmt nv21 \
      -f rawvideo "$raw"
  python3 - "$png.luma.bin" "$raw" "$frame" <<'PY'
import pathlib, struct, sys
reference, raw, frame = map(pathlib.Path, sys.argv[1:])
header = reference.read_bytes()[:8]
w, h = struct.unpack("<ii", header)
data = raw.read_bytes()
assert len(data) == w * h * 3 // 2, "Fixture video pixel dimensions differ"
frame.write_bytes(header + data)
PY
  # Ensure the video codec has not changed the QR before the emulator starts.
  # This is not a replacement for the real camera/UI assertions.
  dotnet run --no-build -c Release --project "$project" -- \
      --verify-video-frame "$frame" "$png.luma.bin"
fi
