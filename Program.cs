using System.Runtime.InteropServices;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

// Токен и база лежат в ~/.studybot, чтобы не попасть на GitHub.
var dataDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".studybot");
Directory.CreateDirectory(dataDir);

var tokenFile = Path.Combine(dataDir, "token");
var token = Environment.GetEnvironmentVariable("BOT_TOKEN")
            ?? (File.Exists(tokenFile) ? File.ReadAllText(tokenFile).Trim() : null);
if (string.IsNullOrWhiteSpace(token))
{
    Console.WriteLine("Нет токена. Запустите install.sh или задайте BOT_TOKEN.");
    return;
}

var content = Content.Load(Path.Combine(AppContext.BaseDirectory, "content.json"));
var database = new Database(Path.Combine(dataDir, "studybot.db"));

// Бот работает, пока его не остановят (Ctrl+C или система).
var stop = new TaskCompletionSource();
void Stop(PosixSignalContext context)
{
    context.Cancel = true;
    stop.TrySetResult();
}
using var onInterrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
using var onTerminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);

using var cts = new CancellationTokenSource();
var bot = new TelegramBotClient(token, cancellationToken: cts.Token);
var handler = new BotHandler(bot, content, database);

bot.OnError += async (exception, source) =>
{
    Console.WriteLine($"{DateTime.Now:G} Ошибка ({source}): {exception.Message}");
    await Task.Delay(TimeSpan.FromSeconds(3)); // пауза, если пропала сеть
};
bot.OnMessage += (message, type) => handler.OnMessage(message);
bot.OnUpdate += update => update.Type == UpdateType.CallbackQuery
    ? handler.OnButton(update.CallbackQuery!)
    : Task.CompletedTask;

var me = await bot.GetMe();
Console.WriteLine($"{DateTime.Now:G} Бот @{me.Username} запущен. Остановка: Ctrl+C.");
await stop.Task;
cts.Cancel();
