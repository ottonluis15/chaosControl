#!/usr/bin/env bash
set -euo pipefail

app=br.com.chaoscontrol.financeiro
adb install -r android/app/build/outputs/apk/debug/app-debug.apk
adb shell svc wifi disable
adb shell svc data disable
adb shell am start -W -n "$app/.MainActivity"

# A navegação só é criada depois de abrir o banco e carregar a interface.
for attempt in {1..30}; do
  adb shell uiautomator dump /sdcard/chaos-ui.xml >/dev/null
  if adb shell cat /sdcard/chaos-ui.xml | grep -F 'Nova movimentação' >/dev/null; then
    echo "O APK instalado abriu a interface financeira offline."
    exit 0
  fi
  sleep 2
done
adb logcat -d -s AndroidRuntime:E Capacitor/Console:E
echo "A interface financeira não apareceu no emulador." >&2
exit 1
