#!/bin/bash
# Останавливает фоновую службу бота. Токен и результаты остаются в ~/.studybot.
launchctl bootout "gui/$(id -u)/kg.studybot" 2>/dev/null || true
rm -f "$HOME/Library/LaunchAgents/kg.studybot.plist"
echo "Бот остановлен."
