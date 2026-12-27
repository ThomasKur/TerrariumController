#!/usr/bin/env bash
set -euo pipefail

CAMERA_WIDTH="${CAMERA_WIDTH:-2304}"
CAMERA_HEIGHT="${CAMERA_HEIGHT:-1296}"
CAMERA_FPS="${CAMERA_FPS:-20}"
CAMERA_PORT="${CAMERA_PORT:-8080}"
script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

rpicam-vid \
  --nopreview \
  --inline \
  --codec mjpeg \
  --width "${CAMERA_WIDTH}" \
  --height "${CAMERA_HEIGHT}" \
  --framerate "${CAMERA_FPS}" \
  --timeout 0 \
  --output - \
| ffmpeg -hide_banner -loglevel error \
  -f mjpeg \
  -i - \
  -c copy \
  -flush_packets 1 \
  -f mpjpeg \
  pipe:1 \
| python3 -u "$script_dir/camera-server.py" "$CAMERA_PORT"
