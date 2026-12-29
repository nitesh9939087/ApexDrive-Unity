#!/bin/bash
# Installs the APK on the emulator, taps through the menu into a race and takes pictures of the screen.
mkdir -p phone; A=com.apexdrive.game
# When the emulator dies, nothing here may wait for it for ever.
ADB=$(command -v adb); adb() { timeout 100 "$ADB" "$@"; }; alive() { adb shell getprop sys.boot_completed 2> /dev/null | grep -q 1; }
adb shell settings put system accelerometer_rotation 0; adb shell settings put system user_rotation 1
adb shell settings put secure immersive_mode_confirmations confirmed; adb shell settings put global hide_error_dialogs 1; adb shell settings put system screen_off_timeout 1800000
sleep 30; adb shell input keyevent KEYCODE_HOME; sleep 5
adb install -r -g ApexDrive.apk > phone/install.txt 2>&1; tail -2 phone/install.txt; adb logcat -c
adb shell am start -n $A/com.unity3d.player.UnityPlayerActivity; sleep 6; adb shell dumpsys window | grep -m3 -i 'mCurrentFocus\|mFocusedApp'
shot() { adb exec-out screencap -p > phone/$1.png; echo "$1 $(stat -c %s phone/$1.png) $(adb shell pidof $A)"; }
sleep 45; shot 1-start; sleep 45; shot 2-menu; alive || { echo "The emulator is gone"; exit 1; }
S=($(adb shell wm size | grep -o '[0-9]*x[0-9]*' | tail -1 | tr x ' ')); W=${S[0]}; H=${S[1]}; [ $W -lt $H ] && { T=$W; W=$H; H=$T; }; echo "screen $W x $H"
# places on a canvas that is 720 high
tap() { adb shell input tap $(( $1 * H / 720 )) $(( $2 * H / 720 )); }
# hold gas, pull the wheel a little
[ -f "$(dirname "$0")/phone-window.sh" ] && . "$(dirname "$0")/phone-window.sh"
adb logcat -d > phone/all.txt; grep -i 'unity\|AndroidRuntime\|DEBUG  \|libc  \|apexdrive' phone/all.txt | head -400 > phone/log.txt; rm phone/all.txt; grep -n "Exception\|Error\|FATAL" phone/log.txt | head -20; adb shell dumpsys meminfo $A | head -40 > phone/memory.txt; adb shell dumpsys gfxinfo $A | head -30 > phone/frames.txt; true
