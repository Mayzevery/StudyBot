#!/bin/bash
# Устанавливает бота как фоновую службу macOS: запускается сам и перезапускается после сбоев.
set -e
cd "$(dirname "$0")"
DIR="$HOME/.studybot"
PLIST="$HOME/Library/LaunchAgents/kg.studybot.plist"
mkdir -p "$DIR" "$HOME/Library/LaunchAgents"
chmod 700 "$DIR"

if [ ! -s "$DIR/token" ] || [ "$1" = "--new-token" ]; then
  read -r -s -p "Вставьте токен от BotFather и нажмите Enter: " TOKEN
  echo
  printf '%s' "$TOKEN" > "$DIR/token"
  chmod 600 "$DIR/token"
fi

launchctl bootout "gui/$(id -u)/kg.studybot" 2>/dev/null || true
dotnet publish StudyBot.csproj -c Release -o "$DIR/app"

cat > "$PLIST" <<PLIST_END
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key><string>kg.studybot</string>
  <key>ProgramArguments</key>
  <array>
    <string>/usr/bin/caffeinate</string>
    <string>-i</string>
    <string>$(command -v dotnet)</string>
    <string>$DIR/app/StudyBot.dll</string>
  </array>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><true/>
  <key>StandardOutPath</key><string>$DIR/bot.log</string>
  <key>StandardErrorPath</key><string>$DIR/bot.log</string>
</dict>
</plist>
PLIST_END

sleep 1
launchctl bootstrap "gui/$(id -u)" "$PLIST"
echo "Готово: бот работает в фоне. Журнал: $DIR/bot.log"
