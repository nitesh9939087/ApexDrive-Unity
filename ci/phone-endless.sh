# Called by phone.sh: the endless road through the city by night, from the first page on; holds gas and takes pictures.
adb shell am force-stop $A; sleep 2; adb shell am start -n $A/com.unity3d.player.UnityPlayerActivity; sleep 45
tap 497 614; sleep 8; tap 409 390; sleep 2; tap 619 483; sleep 2; shot 10-endless-page
tap 318 642; sleep 25; shot 11-endless-start
P=$(( W * 720 / H )); adb shell input swipe $(( (P - 98) * H / 720 )) $(( 560 * H / 720 )) $(( (P - 98) * H / 720 )) $(( 555 * H / 720 )) 45000 & sleep 14; shot 12-endless; sleep 12; shot 13-endless; sleep 12; shot 14-endless; sleep 10
