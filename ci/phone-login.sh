# Called by phone.sh: the login with Telegram, from the button in the game to the yes in the bot (played by fake-telegram.py) and
# back. The game sleeps meanwhile, longer than the line to the server lasts. Then the game is deleted and installed again. phone/login.txt says how it went.
SERVER="$RUNNER_TEMP/server/apex-server"; [ -x "$SERVER" ] && alive || return 0
CODE="$RUNNER_TEMP/code.txt"; rm -f "$CODE"; python3 "$(dirname "$0")/fake-telegram.py" 8099 "$CODE" > phone/login-bot.log 2>&1 & BOT=$!
APEX_TELEGRAM_TOKEN=1:only-for-this-test APEX_TELEGRAM_API=http://127.0.0.1:8099 "$SERVER" --data "$RUNNER_TEMP/login" > phone/login-server.log 2>&1 &
sleep 2; adb logcat -c; last() { adb logcat -d -v raw | grep "PHONE " | tail -1; }; start() { adb shell am start -n $A/com.unity3d.player.UnityPlayerActivity "$@"; }
adb shell am force-stop $A; sleep 2; start; sleep 40; tap 497 414; sleep 12; shot 40-online; echo "before: $(last)" | tee phone/login.txt
tap 470 529; sleep 1; shot 41-login; sleep 5; adb shell dumpsys activity activities | grep -m1 -i 'topResumedActivity\|mResumedActivity' | tee -a phone/login.txt; shot 42-bot-opens
L=$(adb logcat -d -v raw | grep -o 'https://t.me/[^ ]*' | tail -1); echo "link: ${L%%=*}=..." | tee -a phone/login.txt
adb shell input keyevent KEYCODE_HOME; sleep 6; echo "${L##*=}" > "$CODE"; sleep 12; start; sleep 9; shot 43-back; echo "back: $(last)" | tee -a phone/login.txt
adb shell am force-stop $A; sleep 2; start; sleep 40; tap 497 414; sleep 12; shot 44-again; echo "new start: $(last)" | tee -a phone/login.txt; tap 470 529; sleep 2; shot 45-account
# The game is deleted and installed again; the same person logs in and has to get everything back that was reached before.
adb shell am force-stop $A; sleep 2; start --ez earn true; sleep 40; tap 497 414; sleep 14; echo "reached: $(last)" | tee -a phone/login.txt; adb uninstall $A; adb install -r -g ApexDrive.apk | tail -1; adb logcat -c
start; sleep 45; shot 47-new-home; tap 497 414; sleep 12; echo "installed again: $(last)" | tee -a phone/login.txt; tap 470 529; sleep 6; L=$(adb logcat -d -v raw | grep -o 'https://t.me/[^ ]*' | tail -1); adb shell input keyevent KEYCODE_HOME; sleep 2; echo "${L##*=}" > "$CODE"; sleep 8; start; sleep 14; shot 48-all-back; echo "logged in again: $(last)" | tee -a phone/login.txt
tap 328 488; sleep 3; shot 46-out; echo "logged out: $(last)" | tee -a phone/login.txt
kill $BOT; pkill apex-server; true
