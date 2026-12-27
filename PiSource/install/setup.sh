#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd "$script_dir/../.." && pwd)"
app_dir="/opt/terrarium"
camera_script="$app_dir/camera.sh"

if [[ -d "$script_dir/app" ]]; then
	app_source_dir="$script_dir/app"
elif [[ -d "$repo_root/publish" ]]; then
	app_source_dir="$repo_root/publish"
else
	echo "No application payload found. Use the generated dist/terrarium-pi package or publish the app into the repository root." >&2
	exit 1
fi

for required_file in camera.sh camera-server.py terrarium.service terrarium-camera.service; do
	if [[ ! -f "$script_dir/$required_file" ]]; then
		echo "Required installer file not found: $script_dir/$required_file" >&2
		exit 1
	fi
done

if [[ ! -f "$app_source_dir/TerrariumController" ]]; then
	echo "Self-contained Linux ARM64 application executable not found in $app_source_dir." >&2
	exit 1
fi

if [[ "$EUID" -ne 0 ]]; then
	echo "Run this installer as root: sudo bash \"$0\"" >&2
	exit 1
fi

apt-get update
apt-get install -y ffmpeg python3 rpicam-apps

if id terrarium >/dev/null 2>&1; then
	usermod -aG video,dialout terrarium
else
	useradd --system --user-group --home-dir "$app_dir" --no-create-home --shell /usr/sbin/nologin --groups video,dialout terrarium
fi

if systemctl is-active --quiet terrarium.service; then
	systemctl stop terrarium.service
fi
if systemctl is-active --quiet terrarium-camera.service; then
	systemctl stop terrarium-camera.service
fi

install -d -o terrarium -g terrarium "$app_dir"
cp -R "$app_source_dir/." "$app_dir/"
install -m 0755 "$script_dir/camera.sh" "$camera_script"
install -m 0644 "$script_dir/camera-server.py" "$app_dir/camera-server.py"
chmod 0755 "$app_dir/TerrariumController"
chown -R terrarium:terrarium "$app_dir"

install -m 0644 "$script_dir/terrarium.service" /etc/systemd/system/terrarium.service
install -m 0644 "$script_dir/terrarium-camera.service" /etc/systemd/system/terrarium-camera.service

systemctl daemon-reload
systemctl enable --now terrarium-camera.service
systemctl enable --now terrarium.service

echo "Terrarium Controller installed."
echo "Open http://<pi-ip>:5000 on your LAN."