#!/bin/bash
# Puts the race server of Apex Drive on a Linux machine (Oracle Cloud, or any other with systemd) and starts it.
# The same command again brings the newest version; the drivers and their best laps stay.
#   curl -fsSL https://github.com/nitesh9939087/ApexDrive-Unity/releases/download/server/install.sh | sudo bash
# Away with it:  sudo bash install.sh remove
set -euo pipefail

FROM="${APEX_FROM:-https://github.com/nitesh9939087/ApexDrive-Unity/releases/download/server}"
PORT="${APEX_PORT:-7777}"
HOME_DIR=/opt/apex-server
UNIT=/etc/systemd/system/apex-server.service

say() { printf '\n\033[1;32m%s\033[0m\n' "$*"; }
bad() { printf '\n\033[1;31m%s\033[0m\n' "$*" >&2; exit 1; }

# Everything is in a function, so that half a download does nothing.
main() {
  [ "$(id -u)" = 0 ] || bad "Please run it with sudo."
  command -v systemctl > /dev/null || bad "This machine has no systemd."
  case "$PORT" in ''|*[!0-9]*) bad "APEX_PORT has to be a number." ;; esac

  if [ "${1:-}" = remove ]; then
    systemctl disable --now apex-server 2> /dev/null || true
    rm -rf "$UNIT" "$HOME_DIR"; systemctl daemon-reload
    say "The server is gone. The drivers are still in /var/lib/apex-server; delete that folder too if nobody needs them."
    return
  fi

  case "$(uname -m)" in
    aarch64|arm64) KIND=linux-arm64 ;;
    x86_64|amd64) KIND=linux-x64 ;;
    *) bad "There is no server for this kind of machine: $(uname -m)" ;;
  esac

  say "Fetching the server ($KIND)"
  WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT
  curl -fL --retry 4 --retry-delay 3 -sS -o "$WORK/apex-server-$KIND.tar.gz" "$FROM/apex-server-$KIND.tar.gz"
  curl -fL --retry 4 --retry-delay 3 -sS -o "$WORK/SHA256SUMS" "$FROM/SHA256SUMS"
  (cd "$WORK" && grep " apex-server-$KIND.tar.gz\$" SHA256SUMS | sha256sum -c --quiet -) || bad "The download is damaged. Please try again."
  tar xzf "$WORK/apex-server-$KIND.tar.gz" -C "$WORK"

  id apex > /dev/null 2>&1 || useradd --system --no-create-home --shell "$(command -v nologin || echo /bin/false)" apex
  mkdir -p "$HOME_DIR"
  install -m 755 "$WORK/apex-server" "$HOME_DIR/apex-server.new"
  mv -f "$HOME_DIR/apex-server.new" "$HOME_DIR/apex-server"
  # Oracle Linux watches where programs come from.
  command -v restorecon > /dev/null && { command -v chcon > /dev/null && chcon -t bin_t "$HOME_DIR/apex-server" 2> /dev/null || true; }

  cat > "$UNIT" << UNIT_END
[Unit]
Description=Apex Drive race server
After=network-online.target
Wants=network-online.target

[Service]
ExecStart=$HOME_DIR/apex-server --port $PORT --data /var/lib/apex-server
User=apex
StateDirectory=apex-server
Restart=always
RestartSec=3
Nice=-5
MemoryMax=1500M
NoNewPrivileges=yes
ProtectSystem=strict
ProtectHome=yes
PrivateTmp=yes
PrivateDevices=yes
ProtectKernelTunables=yes
ProtectKernelModules=yes
ProtectControlGroups=yes
RestrictSUIDSGID=yes
RestrictAddressFamilies=AF_INET AF_INET6 AF_UNIX AF_NETLINK
CapabilityBoundingSet=

[Install]
WantedBy=multi-user.target
UNIT_END

  say "Opening UDP port $PORT on this machine"
  if systemctl is-active --quiet firewalld; then
    firewall-cmd --quiet --permanent --add-port="$PORT/udp"; firewall-cmd --quiet --reload
  elif command -v ufw > /dev/null && ufw status 2> /dev/null | grep -q "^Status: active"; then
    ufw allow "$PORT/udp" > /dev/null
  elif command -v iptables > /dev/null; then
    # The Ubuntu of Oracle refuses everything but SSH. The new rule has to stand before that one.
    iptables -C INPUT -p udp --dport "$PORT" -j ACCEPT 2> /dev/null || iptables -I INPUT 1 -p udp --dport "$PORT" -j ACCEPT
    if command -v netfilter-persistent > /dev/null; then netfilter-persistent save > /dev/null 2>&1 || true
    elif [ -d /etc/iptables ]; then iptables-save > /etc/iptables/rules.v4; fi
  fi

  systemctl daemon-reload
  systemctl enable --quiet apex-server
  systemctl restart apex-server
  sleep 2
  "$HOME_DIR/apex-server" ping "127.0.0.1:$PORT" || { journalctl -u apex-server -n 30 --no-pager; bad "The server does not answer. The lines above say why."; }

  IP=$(curl -4 -fsS --max-time 8 https://api.ipify.org 2> /dev/null || true)
  say "The race server is running and starts by itself with the machine."
  cat << END
Address for the game:  ${IP:-the public IP of this machine}$([ "$PORT" = 7777 ] || echo ":$PORT")

One thing is left, and only in the Oracle console: the network of the cloud has to let UDP port $PORT in.
  Networking > Virtual cloud networks > (your network) > Security lists > Default Security List > Add Ingress Rules
  Source CIDR 0.0.0.0/0, IP Protocol UDP, Destination Port Range $PORT

Login with Telegram:   sudo $HOME_DIR/apex-server telegram$([ -s /var/lib/apex-server/telegram.txt ] && echo "   (this server has a bot already)")
What it is doing:      sudo journalctl -u apex-server -f
Newest version:        the same command as before, once more
END
}

main "$@"
