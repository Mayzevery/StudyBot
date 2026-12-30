using Telegram.Bot;
using Telegram.Bot.Types.Enums;

// Токен берётся из переменной окружения, чтобы не попасть на GitHub.
var token = Environment.GetEnvironmentVariable("BOT_TOKEN");
if (string.IsNullOrWhiteSpace(token))
{
    Console.WriteLine("Не задана переменная окружения BOT_TOKEN.");
    return;
}

var content = Content.Load(Path.Combine(AppContext.BaseDirectory, "content.json"));

using var cts = new CancellationTokenSource();
var bot = new TelegramBotClient(token, cancellationToken: cts.Token);
var handler = new BotHandler(bot, content, new Database());

bot.OnError += (exception, source) =>
{
    Console.WriteLine($"Ошибка ({source}): {exception.Message}");
    return Task.CompletedTask;
};
bot.OnMessage += (message, type) => handler.OnMessage(message);
bot.OnUpdate += update => update.Type == UpdateType.CallbackQuery
    ? handler.OnButton(update.CallbackQuery!)
    : Task.CompletedTask;

var me = await bot.GetMe();
Console.WriteLine($"Бот @{me.Username} запущен. Для остановки нажмите Enter.");
Console.ReadLine();
cts.Cancel();
