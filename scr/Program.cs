using System.Text;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace TelegramBotApp
{
    class Program
    {
        private static ITelegramBotClient _botClient = null!;
        private static Dictionary<long, UserData> _users = new();
        private static CancellationTokenSource _cancellationTokenSource = new();

        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            _botClient = new TelegramBotClient("8343448912:AAH3FDHZcfYxk2wvQnIPUMzYusvJKFiHnCA");

            var me = await _botClient.GetMeAsync();
            Console.WriteLine($"Бот {me.Username} запущен!");

            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = Array.Empty<UpdateType>()
            };

            _botClient.StartReceiving(
                updateHandler: HandleUpdateAsync,
                errorHandler: HandlePollingErrorAsync,
                receiverOptions: receiverOptions,
                cancellationToken: _cancellationTokenSource.Token
            );

            Console.WriteLine("Бот запущен. Нажмите Enter для остановки...");
            Console.ReadLine();

            _cancellationTokenSource.Cancel();
        }

        private static async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            if (update.CallbackQuery != null)
            {
                await HandleCallbackQuery(botClient, update.CallbackQuery, cancellationToken);
                return;
            }

            if (update.Message != null)
            {
                var message = update.Message;
                var chatId = message.Chat.Id;

                if (!_users.ContainsKey(chatId))
                {
                    _users[chatId] = new UserData { Name = "", State = UserState.WaitingForName };
                    await SendNameRequest(chatId, cancellationToken);
                    return;
                }

                var userData = _users[chatId];

                if (userData.State == UserState.WaitingForName)
                {
                    await ProcessNameInput(chatId, message.Text ?? "", cancellationToken);
                    return;
                }

                if (message.Text != null)
                {
                    await HandleTextMessage(chatId, message.Text, userData.Name, cancellationToken);
                }
            }
        }

        private static async Task HandleCallbackQuery(ITelegramBotClient botClient, CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var chatId = callbackQuery.Message!.Chat.Id;
            var callbackData = callbackQuery.Data;
            var userName = _users.ContainsKey(chatId) ? _users[chatId].Name : "друг";

            try
            {
                await botClient.AnswerCallbackQueryAsync(
                    callbackQuery.Id,
                    cancellationToken: cancellationToken);

                string responseText = "";

                switch (callbackData)
                {
                    case "like":
                        responseText = $"Спасибо за лайк, {userName}! Я смотрю тебе зашло)!";
                        break;

                    case "dislike":
                        responseText = $"Очень жаль, {userName}. Твое мнение действительно таааак важно";
                        break;

                    case "refresh":
                        responseText = $"Обновлено, {userName}! Вот актуальная информация!";
                        break;

                    case "back":
                        await ShowMainMenu(chatId, userName, cancellationToken);
                        return;
                }

                if (!string.IsNullOrEmpty(responseText))
                {
                    await botClient.SendTextMessageAsync(
                        chatId,
                        responseText,
                        replyMarkup: GetMainKeyboard(),
                        cancellationToken: cancellationToken);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка обработки callback: {ex.Message}");
            }
        }

        private static async Task SendNameRequest(long chatId, CancellationToken cancellationToken)
        {
            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "Давай дальше" }
            })
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = true
            };

            await _botClient.SendTextMessageAsync(
                chatId,
                "Добро пожаловать! Как тебя звать??",
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }

        private static async Task ProcessNameInput(long chatId, string input, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                await _botClient.SendTextMessageAsync(
                    chatId,
                    "У тебя нет имени? Ну обзови себя:",
                    cancellationToken: cancellationToken);
                return;
            }

            if (input.Length > 50)
            {
                await _botClient.SendTextMessageAsync(
                    chatId,
                    "Имя слишком длинное,устал читать. Введите имя еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }

            if (input.Any(char.IsDigit))
            {
                await _botClient.SendTextMessageAsync(
                    chatId,
                    "Давай без цифр. Введите ваше имя еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }

            _users[chatId].Name = input.Trim();
            _users[chatId].State = UserState.Ready;

            await _botClient.SendTextMessageAsync(
                chatId,
                $"Отлично, {input.Trim()}! Теперь ты можешь насладиться невероятным мастером вафлером!",
                replyMarkup: GetMainKeyboard(),
                cancellationToken: cancellationToken);

            await ShowMainMenu(chatId, input.Trim(), cancellationToken);
        }

        private static async Task HandleTextMessage(long chatId, string text, string userName, CancellationToken cancellationToken)
        {
            switch (text.ToLower())
            {
                case "привет":
                case "hello":
                case "hi":
                    await SendTextResponse(chatId, userName, cancellationToken);
                    break;

                case "картинка":
                case "picture":
                case "image":
                    await SendImageResponse(chatId, userName, cancellationToken);
                    break;

                case "видео":
                case "video":
                    await SendVideoResponse(chatId, userName, cancellationToken);
                    break;

                case "стикер":
                case "sticker":
                    await SendStickerResponse(chatId, userName, cancellationToken);
                    break;

                case "кнопки":
                case "buttons":
                    await SendButtonsResponse(chatId, userName, cancellationToken);
                    break;

                case "продолжить":
                    if (_users.ContainsKey(chatId) && _users[chatId].State == UserState.WaitingForName)
                    {
                        await _botClient.SendTextMessageAsync(
                            chatId,
                            "Пожалуйста, введите ваше имя:",
                            cancellationToken: cancellationToken);
                    }
                    break;

                default:
                    if (_users.ContainsKey(chatId) && _users[chatId].State == UserState.WaitingForName)
                    {
                        await ProcessNameInput(chatId, text, cancellationToken);
                    }
                    else
                    {
                        await _botClient.SendTextMessageAsync(
                            chatId,
                            $"Я не понимаю эту команду, {userName}. Используйте кнопки ниже:",
                            replyMarkup: GetMainKeyboard(),
                            cancellationToken: cancellationToken);
                    }
                    break;
            }
        }

        // 1. Текстовый ответ
        private static async Task SendTextResponse(long chatId, string userName, CancellationToken cancellationToken)
        {
            await _botClient.SendTextMessageAsync(
                chatId,
                $"Здравствуй, {userName}! Уже соскучился?!",
                cancellationToken: cancellationToken);
        }

        // 2. Ответ в виде картинки 
        private static async Task SendImageResponse(long chatId, string userName, CancellationToken cancellationToken)
        {
            try
            {
                
                string imageUrl = "https://drive.google.com/uc?export=download&id=1SE_IsAxjOornh-BqPe2V8MSGjI7n02aw";

                await _botClient.SendPhotoAsync(
                    chatId,
                    photo: InputFile.FromUri(imageUrl),
                    caption: $"Просто сделай это, не думай, {userName}!",
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                await _botClient.SendTextMessageAsync(
                    chatId,
                    $"Не удалось загрузить картинку, {userName}. Попробуйте позже.",
                    cancellationToken: cancellationToken);
                Console.WriteLine($"Ошибка отправки картинки: {ex.Message}");
            }
        }

        // 3. Ответ в виде видео
        private static async Task SendVideoResponse(long chatId, string userName, CancellationToken cancellationToken)
        {
            try
            {
               
                string videoUrl = "https://drive.google.com/uc?export=download&id=1t6nN6QHCJHrqt6bbBXJXViF8xzWTq59k";

                await _botClient.SendVideoAsync(
                    chatId,
                    video: InputFile.FromUri(videoUrl),
                    caption: $"Похоже на тебя, {userName}!",
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                await _botClient.SendTextMessageAsync(
                    chatId,
                    $"Не удалось загрузить видео, {userName}. Попробуйте позже.",
                    cancellationToken: cancellationToken);
                Console.WriteLine($"Ошибка отправки видео: {ex.Message}");
            }
        }

        // 4. Ответ в виде стикера 
        private static async Task SendStickerResponse(long chatId, string userName, CancellationToken cancellationToken)
        {
            try
            {
                // ЗАМЕНИТЕ ЭТОТ ID на ID вашего стикера
                string stickerId = "CAACAgQAAxkBAAEB7DtpTdkAAaOcLfuMl8dDgB1deQZ_LwADLQ4AAp-N2VHWEmV390FP4TYE";

                await _botClient.SendStickerAsync(
                    chatId,
                    sticker: InputFile.FromString(stickerId),
                    cancellationToken: cancellationToken);

                await Task.Delay(500, cancellationToken);
                await _botClient.SendTextMessageAsync(
                    chatId,
                    $"Мдааа,я смотрю тебе нравятся фурри, зашквар, {userName}!",
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                await _botClient.SendTextMessageAsync(
                    chatId,
                    $"Не удалось отправить стикер, {userName}. Попробуйте позже.",
                    cancellationToken: cancellationToken);
                Console.WriteLine($"Ошибка отправки стикера: {ex.Message}");
            }
        }

        // 5. Ответ с кнопками
        private static async Task SendButtonsResponse(long chatId, string userName, CancellationToken cancellationToken)
        {
            var inlineKeyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("Нравится", "like"),
                    InlineKeyboardButton.WithCallbackData("Не нравится", "dislike")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("Обновить", "refresh"),
                    InlineKeyboardButton.WithUrl("Дебил", "https://github.com/MERZKO1337")
                }
            });

            await _botClient.SendTextMessageAsync(
                chatId,
                $"Интерактивные кнопки\n\n" +
                $"Привет, {userName}! Тыкни уже куда нить:\n" +
                $"• Нравится - ОООО РЕСПЕКТ\n" +
                $"• Не нравится - самое худшее, что ты мог видеть\n" +
                $"• Обновить - обновить Бота\n" +
                $"• Дебил - перейти на GitHub\n\n" +
                $"Попробуйте нажать любую кнопку!",
                replyMarkup: inlineKeyboard,
                cancellationToken: cancellationToken);
        }

        private static async Task ShowMainMenu(long chatId, string userName, CancellationToken cancellationToken)
        {
            await _botClient.SendTextMessageAsync(
                chatId,
                $"Главное меню\n\n" +
                $"Привет, {userName}! Выбери действие:\n\n" +
                $"Привет - Так уж и быть, поздороваюсь\n" +
                $"Картинка - вау\n" +
                $"Видео - вот это да\n" +
                $"Стикер - капееец\n" +
                $"Кнопки - Интерактивные кнопки",
                replyMarkup: GetMainKeyboard(),
                cancellationToken: cancellationToken);
        }

        private static ReplyKeyboardMarkup GetMainKeyboard()
        {
            return new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "Привет", "Картинка" },
                new KeyboardButton[] { "Видео", "Стикер" },
                new KeyboardButton[] { "Кнопки" }
            })
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = false
            };
        }

        private static Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
        {
            var errorMessage = exception switch
            {
                ApiRequestException apiRequestException
                    => $"Telegram API Error:\n[{apiRequestException.ErrorCode}]\n{apiRequestException.Message}",
                _ => exception.ToString()
            };

            Console.WriteLine($"Ошибка: {errorMessage}");
            return Task.CompletedTask;
        }
    }

    public class UserData
    {
        public string Name { get; set; } = "";
        public UserState State { get; set; }
    }

    public enum UserState
    {
        WaitingForName,
        Ready
    }
}