#!/usr/bin/env bash
# Run as root on the Linux desktop: sudo scripts/linux/setup-v4l2loopback.sh
set -euo pipefail

if [[ ${EUID:-$(id -u)} -ne 0 ]]; then
    echo "Run this script as root: sudo $0" >&2
    exit 1
fi

VIDEO_NR="${VIDEO_NR:-10}"
CARD_LABEL="${CARD_LABEL:-Vision Virtual Camera}"

if command -v apt-get >/dev/null 2>&1; then
    apt-get update
    apt-get install -y v4l2loopback-dkms v4l2loopback-utils v4l-utils
elif command -v dnf >/dev/null 2>&1; then
    dnf install -y v4l2loopback kmod v4l-utils
elif command -v pacman >/dev/null 2>&1; then
    pacman -S --needed --noconfirm v4l2loopback-dkms v4l2loopback-utils v4l-utils
else
    echo "Unsupported package manager. Install v4l2loopback and v4l-utils manually, then create /etc/modprobe.d/vision-v4l2loopback.conf." >&2
    exit 1
fi

mkdir -p /etc/modprobe.d
cat > /etc/modprobe.d/vision-v4l2loopback.conf <<EOF
options v4l2loopback video_nr=${VIDEO_NR} card_label="${CARD_LABEL}" exclusive_caps=0
EOF

if lsmod | grep -q '^v4l2loopback '; then
    echo "v4l2loopback is already loaded; reloading with the Vision options..."
    modprobe -r v4l2loopback || {
        echo "Could not unload v4l2loopback. Close apps using /dev/video*, then run:" >&2
        echo "  sudo modprobe -r v4l2loopback && sudo modprobe v4l2loopback" >&2
        exit 1
    }
fi

if ! modprobe v4l2loopback; then
    echo "modprobe failed. On Secure Boot systems the DKMS module must be signed and its MOK enrolled." >&2
    echo "See the README 'Linux virtual camera' section (mokutil --import / reboot)." >&2
    exit 1
fi

if command -v v4l2-ctl >/dev/null 2>&1; then
    v4l2-ctl --list-devices || true
fi

echo "Loaded v4l2loopback: /dev/video${VIDEO_NR}, card_label=\"${CARD_LABEL}\"."
echo "Add your user to the video group if /dev/video${VIDEO_NR} is not writable: sudo usermod -aG video \$USER (then log out/in)."
echo "Secure Boot note: DKMS signs the module with the machine MOK when configured (mokutil/update-secureboot-policy)."
