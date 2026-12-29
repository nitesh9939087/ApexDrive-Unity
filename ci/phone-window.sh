# Called by phone.sh: the game is seen, but something else is touched, as with two games in two windows of one phone. The list
# of messages is pulled over the picture for that: its window takes the focus and the game stays behind it. Online the game has
# to go on then, or the others wait for it; alone it has to stand still. phone/window.txt says what it did in each part.
SERVER="$RUNNER_TEMP/server/apex-server"; [ -x "$SERVER" ] && alive || return 0
adb logcat -G 16M; "$SERVER" --data "$RUNNER_TEMP/window" > phone/window-server.log 2>&1 & sleep 2
part() { adb shell log -t Unity "\"PHONE == $1\""; }; start() { adb shell am force-stop $A; sleep 2; adb shell am start -n $A/com.unity3d.player.UnityPlayerActivity; sleep 40; }
veil() { adb shell cmd statusbar expand-notifications; sleep 3; adb shell dumpsys window | grep -m1 mCurrentFocus; part "$1"; }; lift() { adb shell cmd statusbar collapse; sleep 2; part "$1"; }
start; tap 497 414; sleep 12; tap 186 426; sleep 6; CODE=$(grep -o 'enters [0-9]*' phone/window-server.log | tail -1 | cut -d' ' -f2); echo "room $CODE"
part "room"; sleep 6; veil "room, not touched"; "$SERVER" robots 3 127.0.0.1 $CODE > phone/window-robots.log 2>&1 & sleep 14; shot 30-room-behind; lift "room, touched again"; sleep 5
tap 340 644; sleep 1; veil "race, not touched"; sleep 28; shot 31-race-behind; lift "race, touched again"; sleep 6
pkill -f "robots 3"; start; tap 210 414; sleep 10; tap 318 640; sleep 22
part "alone"; sleep 6; veil "alone, not touched"; sleep 10; lift "alone, touched again"; sleep 5
start; tap 497 414; sleep 12; tap 328 300; sleep 5; tap 223 456; sleep 25
part "alone, waiting for others"; sleep 6; veil "alone, waiting for others, not touched"; sleep 10; shot 32-alone-behind; lift "alone, waiting for others, touched again"; sleep 5; part "end"; sleep 1
adb logcat -d -v time | grep "PHONE " > phone/window-all.txt
awk '/PHONE ==/ { if (n != "") print n ": " c " lines, last: " l; n = $0; sub(/.*PHONE == /, "", n); c = 0; l = "nothing"; next } { c++; l = $0; sub(/.*PHONE /, "", l) }' phone/window-all.txt | tail -13 | tee phone/window.txt
pkill apex-server; true
