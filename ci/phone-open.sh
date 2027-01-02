# Called by phone.sh: the open world from the first page on: drives, changes the car on the same spot, goes to the airport over the
# large map, RESET; then the same world with twelve make-believe people from a server on this computer. phone/open.txt says how it went.
alive || return 0; P=$(( W * 720 / H )); say() { adb shell log -t Unity "\"PHONE == $1\""; }; hold() { adb shell input swipe $(( (P - 140) * H / 720 )) $(( 560 * H / 720 )) $(( (P - 140) * H / 720 )) $(( 555 * H / 720 )) $1; }
start() { adb shell am force-stop $A; sleep 2; adb shell am start -n $A/com.unity3d.player.UnityPlayerActivity; sleep 42; }
adb logcat -c; start; shot 50-home; say "alone"; tap 556 200; sleep 45; shot 51-open; say "gas"; hold 9000 & sleep 6; shot 52-gas; wait $!
say "cars"; tap 145 132; sleep 3; shot 53-cars; tap $(( P - 485 )) 165; sleep 4; say "another car"; shot 54-swapped; tap $(( P - 131 )) 46; sleep 2
say "show"; tap 145 218; sleep 3; shot 55-show; tap $(( P - 131 )) 46; sleep 2; say "map"; tap $(( P - 199 )) 170; sleep 3; shot 56-map; tap $(( 724 + (P - 752) * 3 / 4 )) 202; sleep 2; shot 57-picked; tap $(( (724 + P - 28) / 2 )) 654; sleep 14; say "travelled"; shot 58-there
tap $(( P - 267 )) 44; sleep 3; say "reset"; hold 4000; adb shell input keyevent KEYCODE_BACK; sleep 3; shot 59-pause; adb shell input keyevent KEYCODE_BACK; sleep 2
say "on foot"; tap $(( P - 350 )) 228; sleep 3; shot 66-foot; adb shell input swipe $(( 260 * H / 720 )) $(( 550 * H / 720 )) $(( 260 * H / 720 )) $(( 450 * H / 720 )) 3000; shot 67-walked; tap 145 304; sleep 3; shot 68-life; tap $(( P - 131 )) 46; sleep 2
SERVER="$RUNNER_TEMP/server/apex-server"; if [ -x "$SERVER" ]; then
  "$SERVER" > phone/open-server.log 2>&1 & sleep 2; "$SERVER" rovers 12 127.0.0.1 "$(dirname "$0")/../Assets/ApexDrive/World/open.bytes" > phone/rovers.log 2>&1 & sleep 3
  start; say "with others"; tap 715 200; sleep 48; shot 60-with-others; hold 8000; tap 145 390; sleep 3; shot 61-chat; tap $(( P - 131 )) 46; sleep 2; tap $(( P - 199 )) 170; sleep 4; shot 62-map-people; tap $(( P - 159 )) 138; sleep 2; shot 63-players; tap $(( P - 159 )) 74; sleep 1
  say "no network"; adb shell svc wifi disable; adb shell svc data disable; sleep 12; shot 64-no-network; adb shell svc wifi enable; adb shell svc data enable; sleep 16; say "network again"; sleep 5; shot 65-back; pkill apex-server
fi
say "end"; sleep 2; adb logcat -d | grep -o "PHONE .*" > phone/open-all.txt; adb logcat -d | grep -i "exception\|NullRef" | head -5 >> phone/open.txt
awk '/PHONE ==/ { if (n != "") print n ": " c " lines, last: " l; n = $0; sub(/.*PHONE == /, "", n); c = 0; l = "nothing"; next } { c++; l = $0; sub(/.*PHONE /, "", l) }' phone/open-all.txt | tee -a phone/open.txt; true
