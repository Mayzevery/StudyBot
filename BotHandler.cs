using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

// Логика бота: меню, уроки, тесты, словарь, ошибки, статистика и рейтинг.
public class BotHandler(TelegramBotClient bot, Content content, Database db)
{
    private const string ExamId = "exam";
    private const string MistakesId = "errorswork";
    private const int ExamSize = 15;

    // Незаконченные тесты: ключ - id чата. При перезапуске бота очищаются.
    private readonly Dictionary<long, Session> _sessions = new();

    private class Session
    {
        public required string Id;
        public required Question[] Questions;
        public int Index;
        public int Score;
    }

    public async Task OnMessage(Message message)
    {
        if (message.Text is null || message.From is null) return;

        var chatId = message.Chat.Id;
        var userId = message.From.Id;
        db.SaveUser(userId, message.From.FirstName);
        var text = message.Text.Trim();

        switch (text.Split(' ', '@')[0])
        {
            case "/start":
                await Send(chatId, "Привет! Я помогу изучить C# и подготовиться к зачёту.\n\n" +
                    $"Тем: {content.Topics.Length}, вопросов: {AllQuestions().Count()}, " +
                    $"терминов в словаре: {content.Glossary.Length}.", MainMenu());
                break;
            case "/help": await Send(chatId, HelpText, MainMenu()); break;
            case "/topics": await Send(chatId, "Выберите тему:", TopicList()); break;
            case "/exam": await StartExam(chatId); break;
            case "/stats": await Send(chatId, StatsText(userId), MainMenu()); break;
            case "/glossary": await SendGlossary(chatId); break;
            default:
                if (text.StartsWith('/'))
                    await Send(chatId, "Такой команды нет. Список команд: /help", MainMenu());
                else
                    await Search(chatId, text);
                break;
        }
    }

    public async Task OnButton(CallbackQuery query)
    {
        await bot.AnswerCallbackQuery(query.Id);
        if (query.Message is null || query.Data is null) return;

        var chatId = query.Message.Chat.Id;
        var userId = query.From.Id;
        db.SaveUser(userId, query.From.FirstName);
        var parts = query.Data.Split(':');

        switch (parts[0])
        {
            case "menu": await Send(chatId, "Главное меню", MainMenu()); break;
            case "topics": await Send(chatId, "Выберите тему:", TopicList()); break;
            case "lesson" when FindTopic(parts[1]) is { } topic:
                await Send(chatId, $"📖 {topic.Title}\n\n{topic.Lesson}\n\nПодробнее: {topic.Link}",
                    Keyboard(
                        Button("📝 Пройти тест", $"test:{topic.Id}"),
                        Button("💻 Практическая задача", $"task:{topic.Id}"),
                        Button("⬅️ К темам", "topics")));
                break;
            case "task" when FindTopic(parts[1]) is { } topic:
                await Send(chatId, $"💻 Задача\n\n{topic.Task}\n\nСначала решите сами.",
                    Keyboard(
                        Button("Показать решение", $"solution:{topic.Id}"),
                        Button("⬅️ К уроку", $"lesson:{topic.Id}")));
                break;
            case "solution" when FindTopic(parts[1]) is { } topic:
                await Send(chatId, $"Решение:\n\n{topic.Solution}",
                    Keyboard(Button("📝 Пройти тест", $"test:{topic.Id}"), Button("⬅️ К темам", "topics")));
                break;
            case "test" when FindTopic(parts[1]) is { } topic:
                await StartTest(chatId, topic.Id, Mix(topic.Questions));
                break;
            case "exam": await StartExam(chatId); break;
            case "mistakes": await StartMistakes(chatId, userId); break;
            case "answer":
                await CheckAnswer(chatId, userId, parts[1], int.Parse(parts[2]), int.Parse(parts[3]));
                break;
            case "stats": await Send(chatId, StatsText(userId), MainMenu()); break;
            case "top": await Send(chatId, TopText(), MainMenu()); break;
            case "glossary": await SendGlossary(chatId); break;
            case "materials": await Send(chatId, content.Materials, MainMenu()); break;
            case "help": await Send(chatId, HelpText, MainMenu()); break;
        }
    }

    // Перемешивает вопросы и варианты ответов.
    private static Question[] Mix(IEnumerable<Question> source)
    {
        var questions = source.ToArray();
        Random.Shared.Shuffle(questions);
        return questions.Select(q =>
        {
            var options = q.Options.ToArray();
            Random.Shared.Shuffle(options);
            return q with { Options = options, Correct = Array.IndexOf(options, q.Options[q.Correct]) };
        }).ToArray();
    }

    private IEnumerable<Question> AllQuestions() => content.Topics.SelectMany(t => t.Questions);

    private Task StartExam(long chatId) =>
        StartTest(chatId, ExamId, Mix(AllQuestions()).Take(ExamSize).ToArray());

    private async Task StartMistakes(long chatId, long userId)
    {
        var wrong = db.Mistakes(userId);
        var questions = AllQuestions().Where(q => wrong.Contains(q.Text)).ToArray();
        if (questions.Length == 0)
            await Send(chatId, "Ошибок для повторения нет. Отлично!", MainMenu());
        else
            await StartTest(chatId, MistakesId, Mix(questions).Take(10).ToArray());
    }

    private async Task StartTest(long chatId, string id, Question[] questions)
    {
        _sessions[chatId] = new Session { Id = id, Questions = questions };
        await SendQuestion(chatId);
    }

    private async Task SendQuestion(long chatId)
    {
        var session = _sessions[chatId];
        var question = session.Questions[session.Index];
        var buttons = question.Options
            .Select((option, i) => Button(option, $"answer:{session.Id}:{session.Index}:{i}"))
            .ToArray();

        await Send(chatId,
            $"Вопрос {session.Index + 1} из {session.Questions.Length}\n\n{question.Text}",
            Keyboard(buttons));
    }

    private async Task CheckAnswer(long chatId, long userId, string id, int index, int choice)
    {
        // Старые кнопки и повторные нажатия не засчитываются.
        if (!_sessions.TryGetValue(chatId, out var session) ||
            session.Id != id || session.Index != index)
        {
            await Send(chatId, "Этот вопрос уже неактуален.", MainMenu());
            return;
        }

        var question = session.Questions[index];
        var isCorrect = choice == question.Correct;
        if (isCorrect)
        {
            session.Score++;
            db.RemoveMistake(userId, question.Text);
        }
        else db.AddMistake(userId, question.Text);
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

        // Повторение ошибок в рейтинг не идёт.
        if (session.Id != MistakesId) db.SaveResult(userId, session.Id, session.Score);
        _sessions.Remove(chatId);

        var total = session.Questions.Length;
        await Send(chatId,
            $"Тест завершён: {session.Score} из {total}.\n{Grade(session.Score * 100 / total)}",
            MainMenu());
    }

    private static string Grade(int percent) => percent switch
    {
        >= 85 => "Оценка: отлично 🏆",
        >= 70 => "Оценка: хорошо 👍",
        >= 50 => "Оценка: удовлетворительно",
        _ => "Стоит повторить тему и пройти ещё раз."
    };

    private string StatsText(long userId)
    {
        var scores = db.BestScores(userId);
        var lines = content.Topics.Select(t => scores.TryGetValue(t.Id, out var score)
            ? $"✅ {t.Title}: {score} из {t.Questions.Length}"
            : $"⬜ {t.Title}: не пройдено");
        var done = content.Topics.Count(t => scores.ContainsKey(t.Id));
        var exam = scores.TryGetValue(ExamId, out var e) ? $"{e} из {ExamSize}" : "не сдавался";

        return $"📊 Пройдено тем: {done} из {content.Topics.Length}\n" +
               $"Всего попыток: {db.Attempts(userId)}\n" +
               $"Ошибок на повторение: {db.Mistakes(userId).Count}\n\n" +
               string.Join("\n", lines) + $"\n\n🎓 Итоговый зачёт: {exam}";
    }

    private string TopText()
    {
        var top = db.Top(10);
        return top.Count == 0
            ? "Рейтинг пока пуст. Пройдите первый тест!"
            : "🏆 Рейтинг (сумма лучших баллов)\n\n" +
              string.Join("\n", top.Select((u, i) => $"{i + 1}. {u.Name}: {u.Points}"));
    }

    private Task SendGlossary(long chatId) => Send(chatId,
        "📚 Словарь терминов\n\n" +
        string.Join("\n", content.Glossary.Select(g => $"• {g.Term}: {g.Definition}")),
        MainMenu());

    // Поиск по словарю и урокам.
    private async Task Search(long chatId, string query)
    {
        bool Has(string s) => s.Contains(query, StringComparison.OrdinalIgnoreCase);

        var terms = query.Length < 2 ? [] : content.Glossary.Where(g => Has(g.Term)).ToArray();
        var topics = query.Length < 2 ? [] : content.Topics
            .Where(t => Has(t.Title) || Has(t.Lesson))
            .Select(t => Button(t.Title, $"lesson:{t.Id}")).ToArray();

        if (terms.Length == 0 && topics.Length == 0)
        {
            await Send(chatId, "Ничего не нашёл. Попробуйте другое слово.", MainMenu());
            return;
        }

        var answer = string.Join("\n", terms.Select(g => $"• {g.Term}: {g.Definition}"));
        if (topics.Length > 0) answer += "\n\nПодходящие уроки:";
        await Send(chatId, answer.Trim(),
            Keyboard(topics.Append(Button("Главное меню", "menu")).ToArray()));
    }

    private const string HelpText =
        "Что я умею:\n\n" +
        "📖 Темы: конспект, практическая задача и тест\n" +
        "🎓 Итоговый зачёт: 15 случайных вопросов\n" +
        "🔁 Работа над ошибками: повтор неверных ответов\n" +
        "📚 Словарь терминов\n" +
        "📊 Статистика и 🏆 рейтинг\n" +
        "🔍 Поиск: напишите слово, например цикл\n\n" +
        "Команды: /start /topics /exam /stats /glossary /help";

    private Topic? FindTopic(string id) => content.Topics.FirstOrDefault(t => t.Id == id);

    private Task Send(long chatId, string text, InlineKeyboardMarkup keyboard) =>
        bot.SendMessage(chatId, text, replyMarkup: keyboard);

    private static InlineKeyboardButton Button(string text, string data) =>
        InlineKeyboardButton.WithCallbackData(text, data);

    // Каждая кнопка на своей строке.
    private static InlineKeyboardMarkup Keyboard(params InlineKeyboardButton[] buttons) =>
        new(buttons.Select(b => new[] { b }));

    private static InlineKeyboardMarkup MainMenu() => Keyboard(
        Button("📖 Темы, задачи и тесты", "topics"),
        Button("🎓 Итоговый зачёт", "exam"),
        Button("🔁 Работа над ошибками", "mistakes"),
        Button("📚 Словарь", "glossary"),
        Button("📊 Моя статистика", "stats"),
        Button("🏆 Рейтинг", "top"),
        Button("🔗 Полезные материалы", "materials"),
        Button("❓ Помощь", "help"));

    private InlineKeyboardMarkup TopicList() => Keyboard(content.Topics
        .Select(t => Button(t.Title, $"lesson:{t.Id}"))
        .Append(Button("Главное меню", "menu"))
        .ToArray());
}
