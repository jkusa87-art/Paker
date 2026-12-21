#!/usr/bin/env bash
# Synthetic runner-only media. Both sources use the actual emulator camera.
# Ref: https://developer.android.com/studio/run/emulator-commandline
set -euo pipefail
mode="${1:-}"
png="${RUNNER_TEMP:?}/paker-ci-camera.png"
project=tests/LanQrCameraFixture/LanQrCameraFixture.csproj
if [[ $mode == virtualscene || $mode == restore-virtualscene ]]; then
  # Only operate on the ephemeral GitHub-hosted CI SDK, never a developer's
  # installed SDK or a self-hosted runner. Restore it even on test failure.
  [[ "${GITHUB_ACTIONS:-}" == true && "${RUNNER_ENVIRONMENT:-}" == github-hosted ]]
  resources="${ANDROID_HOME:?}/emulator/resources"
  scene="$resources/Toren1BD.posters"
  backup="$RUNNER_TEMP/paker-ci-Toren1BD.posters.original"
  texture="$resources/paker-ci-camera-qr.png"
  if [[ $mode == restore-virtualscene ]]; then
    if [[ -f $backup ]]; then
      cp -p -- "$backup" "$scene"
      rm -f -- "$texture" "$backup"
    fi
    exit 0
  fi
  test -f "$scene" && test -w "$scene" && test -w "$resources"
  [[ ! -e $backup && ! -e $texture ]]
  # The virtual-scene camera supports poster textures, and its room's
  # .posters configuration specifies sizes, world position and rotation.
  # Use an extra square poster facing the default camera pose rather than
  # requiring (unavailable headlessly) GUI movement toward the wall/table.
  # https://developer.android.com/studio/run/emulator-console
  # https://stackoverflow.com/a/64922184/3377438
  dotnet run --no-build -c Release --project "$project" -- "$png" --poster
  cp -p -- "$scene" "$backup"
  cp -- "$png" "$texture"
  cat >> "$scene" <<'POSTER'

poster paker_ci_qr
size 1.2 1.2
position 0 -0.1 -1.8
rotation 0 0 0
default paker-ci-camera-qr.png
POSTER
  echo "Prepared a square synthetic poster for the virtual-scene camera"
  exit 0
fi
case "$mode" in
  imagefile|videofile) ;;
  *) echo "Unsupported camera fixture mode" >&2; exit 1 ;;
esac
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
