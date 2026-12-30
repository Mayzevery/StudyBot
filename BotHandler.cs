using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

// Логика бота: меню, уроки, тесты и результаты.
public class BotHandler(TelegramBotClient bot, Content content, Database db)
{
    // Незаконченные тесты: ключ - id чата. При перезапуске бота очищаются.
    private readonly Dictionary<long, Session> _sessions = new();

    private const string ExamId = "exam";
    private const int ExamSize = 10;

    private class Session
    {
        public required string Id;
        public required Question[] Questions;
        public int Index;
        public int Score;
    }

    // Команды открывают меню и справку, остальной текст - поиск по урокам.
    public async Task OnMessage(Message message)
    {
        if (message.Text is null) return;

        var chatId = message.Chat.Id;
        var text = message.Text.Trim();

        if (text.StartsWith("/start"))
            await bot.SendMessage(chatId,
                "Привет! Я помогу подготовиться к зачёту по основам C#.", replyMarkup: MainMenu());
        else if (text.StartsWith("/help"))
            await bot.SendMessage(chatId, HelpText, replyMarkup: MainMenu());
        else if (text.StartsWith('/'))
            await bot.SendMessage(chatId, "Такой команды нет. Список команд: /help", replyMarkup: MainMenu());
        else
            await Search(chatId, text);
    }

    private const string HelpText =
        "Что я умею:\n\n" +
        "📚 Темы и тесты: конспект и 5 вопросов по каждой теме\n" +
        "🎓 Итоговый зачёт: 10 случайных вопросов из всех тем\n" +
        "📊 Мой результат: лучшие баллы\n" +
        "🔍 Поиск: напишите слово (например, цикл), и я найду урок\n\n" +
        "Команды: /start - меню, /help - справка";

    private async Task Search(long chatId, string query)
    {
        var found = query.Length < 2 ? [] : content.Topics
            .Where(t => t.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                     || t.Lesson.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(t => new[] { Button(t.Title, $"lesson:{t.Id}") })
            .ToArray();

        if (found.Length == 0)
            await bot.SendMessage(chatId, "Ничего не нашёл. Попробуйте другое слово.", replyMarkup: MainMenu());
        else
            await bot.SendMessage(chatId, "Нашёл в этих темах:", replyMarkup: new InlineKeyboardMarkup(found));
    }

    // Нажатие на кнопку под сообщением.
    public async Task OnButton(CallbackQuery query)
    {
        await bot.AnswerCallbackQuery(query.Id);
        if (query.Message is null || query.Data is null) return;

        var chatId = query.Message.Chat.Id;
        var parts = query.Data.Split(':');

        switch (parts[0])
        {
            case "menu":
                await bot.SendMessage(chatId, "Главное меню", replyMarkup: MainMenu());
                break;
            case "topics":
                await bot.SendMessage(chatId, "Выберите тему:", replyMarkup: TopicList());
                break;
            case "lesson" when FindTopic(parts[1]) is { } topic:
                await bot.SendMessage(chatId, $"{topic.Title}\n\n{topic.Lesson}",
                    replyMarkup: new InlineKeyboardMarkup(new[]
                    {
                        new[] { Button("Пройти тест", $"test:{topic.Id}") },
                        new[] { Button("К темам", "topics") }
                    }));
                break;
            case "test" when FindTopic(parts[1]) is { } topic:
                _sessions[chatId] = new Session { Id = topic.Id, Questions = topic.Questions };
                await SendQuestion(chatId);
                break;
            case "exam":
                var questions = content.Topics.SelectMany(t => t.Questions).ToArray();
                Random.Shared.Shuffle(questions);
                _sessions[chatId] = new Session { Id = ExamId, Questions = questions.Take(ExamSize).ToArray() };
                await SendQuestion(chatId);
                break;
            case "answer":
                await CheckAnswer(chatId, query.From.Id, parts[1], int.Parse(parts[2]), int.Parse(parts[3]));
                break;
            case "results":
                await bot.SendMessage(chatId, ResultsText(query.From.Id), replyMarkup: MainMenu());
                break;
            case "materials":
                await bot.SendMessage(chatId, content.Materials, replyMarkup: MainMenu());
                break;
        }
    }

    private async Task SendQuestion(long chatId)
    {
        var session = _sessions[chatId];
        var question = session.Questions[session.Index];
        var buttons = question.Options.Select((option, i) =>
            new[] { Button(option, $"answer:{session.Id}:{session.Index}:{i}") });

        await bot.SendMessage(chatId,
            $"Вопрос {session.Index + 1} из {session.Questions.Length}\n\n{question.Text}",
            replyMarkup: new InlineKeyboardMarkup(buttons));
    }

    private async Task CheckAnswer(long chatId, long userId, string topicId, int index, int choice)
    {
        // Старые кнопки и повторные нажатия не засчитываются.
        if (!_sessions.TryGetValue(chatId, out var session) ||
            session.Id != topicId || session.Index != index)
        {
            await bot.SendMessage(chatId, "Этот вопрос уже неактуален.", replyMarkup: MainMenu());
            return;
        }

        var question = session.Questions[index];
        var isCorrect = choice == question.Correct;
        if (isCorrect) session.Score++;
        session.Index++;

        var verdict = isCorrect
            ? "✅ Верно!"
            : $"❌ Неверно. Правильный ответ: {question.Options[question.Correct]}";
        await bot.SendMessage(chatId, $"{verdict}\n{question.Explanation}");

        if (session.Index < session.Questions.Length)
        {
            await SendQuestion(chatId);
            return;
        }

        db.SaveResult(userId, topicId, session.Score);
        _sessions.Remove(chatId);
        await bot.SendMessage(chatId,
            $"Тест завершён: {session.Score} из {session.Questions.Length}.",
            replyMarkup: MainMenu());
    }

    private string ResultsText(long userId)
    {
        var scores = db.BestScores(userId);
        var lines = content.Topics.Select(t => scores.TryGetValue(t.Id, out var score)
            ? $"{t.Title}: {score} из {t.Questions.Length}"
            : $"{t.Title}: тест не пройден");
        lines = lines.Append(scores.TryGetValue(ExamId, out var exam)
            ? $"Итоговый зачёт: {exam} из {ExamSize}"
            : "Итоговый зачёт: не сдавался");
        return "Ваши лучшие результаты:\n\n" + string.Join("\n", lines);
    }

    private Topic? FindTopic(string id) => content.Topics.FirstOrDefault(t => t.Id == id);

    private static InlineKeyboardButton Button(string text, string data) =>
        InlineKeyboardButton.WithCallbackData(text, data);

    private static InlineKeyboardMarkup MainMenu() => new(new[]
    {
        new[] { Button("📚 Темы и тесты", "topics") },
        new[] { Button("🎓 Итоговый зачёт", "exam") },
        new[] { Button("📊 Мой результат", "results") },
        new[] { Button("🔗 Полезные материалы", "materials") }
    });

    private InlineKeyboardMarkup TopicList() => new(content.Topics
        .Select(t => new[] { Button(t.Title, $"lesson:{t.Id}") })
        .Append(new[] { Button("Главное меню", "menu") }));
}
