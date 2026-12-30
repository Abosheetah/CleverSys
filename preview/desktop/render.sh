#!/usr/bin/env bash
# يرندر صفحات المعاينة (نفس CSS البرنامج) على مقاس كمبيوتر ومقاس نافذة صغيرة.
# الاستخدام: bash preview/desktop/render.sh   (محتاج google-chrome أو chromium)
set -euo pipefail
cd "$(dirname "$0")"
python3 build.py
mkdir -p out
chrome="${CHROME:-google-chrome}"
for page in *.html; do
  name="${page%.html}"
  for size in "1366,900" "1024,768"; do
    w="${size%,*}"; h="${size#*,}"
    "$chrome" --headless=new --disable-gpu --no-sandbox --hide-scrollbars \
      --force-device-scale-factor=2 --window-size="$w,$h" \
      --screenshot="out/${name}-${w}x${h}.png" "file://$PWD/$page" 2>/dev/null
  done
done
ls -1 out
