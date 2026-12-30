# StudyBot: Telegram-бот для изучения основ C#

Уроки по 12 темам, практические задачи, тесты, итоговый зачёт, работа над ошибками,
словарь, статистика и рейтинг.

## Запуск в фоне (macOS)
Нужен .NET 10 SDK. Токен бота выдаёт @BotFather.

    bash install.sh              # первый запуск спросит токен
    bash install.sh --new-token  # заменить токен
    bash uninstall.sh            # остановить

Бот стартует при входе в систему и перезапускается после сбоев.
Пока Mac спит (например, закрыта крышка), бот не отвечает.
Журнал: ~/.studybot/bot.log

## Ручной запуск
    export BOT_TOKEN="токен"
    dotnet run

## Файлы
- Program.cs — запуск и подключение к Telegram
- BotHandler.cs — логика бота
- Database.cs — SQLite (~/.studybot/studybot.db)
- Content.cs — модели данных
- content.json — темы, задачи, вопросы и словарь
