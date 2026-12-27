# Called by phone.sh: types the address of a race server that runs on the same computer, makes a room, lets five
# make-believe phones join it, races, and loses the network for some seconds.
SERVER="$RUNNER_TEMP/server/apex-server"; [ -x "$SERVER" ] && alive || return 0
"$SERVER" > phone/server.log 2>&1 & sleep 2; "$SERVER" ping 127.0.0.1
adb shell am force-stop $A; sleep 2; adb shell am start -n $A/com.unity3d.player.UnityPlayerActivity; sleep 45
tap 497 414; sleep 8; shot 20-online
tap 470 506; sleep 5; adb shell input text 10.0.2.2; sleep 2; shot 21-typing; adb shell input keyevent KEYCODE_ENTER; sleep 8; shot 22-connected
tap 186 426; sleep 6; CODE=$(grep -o 'enters [0-9]*' phone/server.log | tail -1 | cut -d' ' -f2); echo "room $CODE"
"$SERVER" robots 5 127.0.0.1 $CODE > phone/robots.log 2>&1 & sleep 9; shot 23-room
tap 340 644; sleep 5; shot 24-opening; sleep 7
P=$(( W * 720 / H )); hold() { adb shell input swipe $(( (P - 98) * H / 720 )) $(( 560 * H / 720 )) $(( (P - 98) * H / 720 )) $(( 555 * H / 720 )) $1; }
hold 20000 & sleep 8; shot 25-race; sleep 13
adb shell svc wifi disable; adb shell svc data disable; sleep 6; shot 26-no-network; adb shell svc wifi enable; adb shell svc data enable; sleep 14; shot 27-back
hold 10000 & sleep 6; shot 28-race; sleep 5
adb logcat -d | grep -o "PHONE .*" > phone/online.txt; sed -n "1~3p" phone/online.txt | tail -90
tail -20 phone/server.log; tail -5 phone/robots.log
pkill apex-server; true
