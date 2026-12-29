# Called by phone.sh: the endless road through the city by night, from the first page on. A finger on the glass presses every
# pedal and arrow, and phone/touch.txt says what the game made of it (the lines come from Race/PhoneTest.cs).
adb shell am force-stop $A; sleep 2; adb shell am start -n $A/com.unity3d.player.UnityPlayerActivity; sleep 45
tap 497 614; sleep 8; tap 409 390; sleep 2; tap 619 483; sleep 2; shot 10-endless-page
tap 318 642; sleep 25; shot 11-endless-start
# Between where the pad is on a glass with a hole for the camera and where it is on one without.
P=$(( W * 720 / H )); finger() { echo "$1"; adb shell log -t Unity "\"PHONE == $1\""; adb shell input swipe $(( $2 * H / 720 )) $(( $3 * H / 720 )) $(( $2 * H / 720 )) $(( ($3 - 4) * H / 720 )) $4; }
finger gas $(( P - 140 )) 560 26000 & sleep 14; shot 12-endless; wait $!
finger brake $(( P - 304 )) 600 5000; finger gas $(( P - 140 )) 560 9000; finger lever $(( P - 140 )) 390 5000
finger gas $(( P - 140 )) 560 7000 & sleep 5; shot 13-endless; wait $!
finger left 140 596 5000; finger right 314 596 5000; tap $(( P - 438 )) 642; sleep 3; adb shell log -t Unity '"PHONE == drift tapped"'; sleep 3; shot 14-endless
# Pause and back: the pedals have to answer again.
adb shell input keyevent KEYCODE_BACK; sleep 4; shot 15-pause; adb shell input keyevent KEYCODE_BACK; sleep 3; finger "gas after the pause" $(( P - 140 )) 560 8000; adb shell log -t Unity '"PHONE == end"'; sleep 2
adb logcat -d | grep -o "PHONE .*" > phone/endless.txt
awk '/PHONE ==/ { if (n != "") print n ": " (best == "" ? "NOTHING" : best); n = substr($0, 10); best = ""; next }
  { v = ""; if (n ~ /^ ?gas/ && match($0, /gas [0-9.]+/)) v = substr($0, RSTART + 4, RLENGTH - 4); if (n ~ /brake/ && match($0, /brake [0-9.]+/)) v = substr($0, RSTART + 6, RLENGTH - 6); if (n ~ /lever/) v = /LEVER/ ? 1 : 0; if (n ~ /drift/) v = /DRIFT/ ? 1 : 0; if (n ~ /left|right/ && match($0, /wheel -?[0-9.]+/)) v = substr($0, RSTART + 6, RLENGTH - 6); w = v < 0 ? -v : v; b = best < 0 ? -best : best; if (v != "" && w + 0 >= b + 0) best = v }' phone/endless.txt | tee phone/touch.txt
