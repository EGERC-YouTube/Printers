using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Polling;

namespace PrinterManager
{
    public class TelegramBotService
    {
        private static ITelegramBotClient _botClient;
        private static CancellationTokenSource _cancellationTokenSource;
        private static MainWindow _mainWindow;
        private static bool _isBotRunning = false;
        private static List<long> _authorizedUsers = new List<long>();
        private static Timer _monitoringTimer;
        private static Dictionary<string, Dictionary<string, int>> _lastTonerLevels = new Dictionary<string, Dictionary<string, int>>();

        private const string BotToken = "8711170622:AAEcOnA-EkPFBkRxJL8w9IZeYzLiqB5koec";

        public static event EventHandler<string> BotStatusChanged;

        public static bool IsBotRunning => _isBotRunning;

        public static async Task StartBot(MainWindow mainWindow)
        {
            _mainWindow = mainWindow;

            if (string.IsNullOrEmpty(BotToken))
            {
                MessageBox.Show("Пожалуйста, укажите токен бота в файле TelegramBotService.cs",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _botClient = new TelegramBotClient(BotToken);
                _cancellationTokenSource = new CancellationTokenSource();

                // Проверка токена
                var me = await _botClient.GetMeAsync();

                // Настройка получения обновлений
                var receiverOptions = new ReceiverOptions
                {
                    AllowedUpdates = Array.Empty<UpdateType>() // получать все типы обновлений
                };

                _botClient.StartReceiving(
                    HandleUpdateAsync,
                    HandleErrorAsync,
                    receiverOptions,
                    _cancellationTokenSource.Token
                );

                _isBotRunning = true;
                OnBotStatusChanged($"Бот @{me.Username} запущен");

                // Запускаем мониторинг тонеров
                StartTonerMonitoring();

                // Отправляем сообщение о запуске всем авторизованным пользователям
                await NotifyAllUsers($"✅ Бот мониторинга принтеров запущен!\n" +
                    $"Будет выполняться автоматическая проверка уровня тонера каждые 30 минут.");
            }
            catch (Exception ex)
            {
                _isBotRunning = false;
                OnBotStatusChanged($"Ошибка запуска бота: {ex.Message}");
                MessageBox.Show($"Ошибка запуска Telegram бота: {ex.Message}",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public static void StopBot()
        {
            try
            {
                _cancellationTokenSource?.Cancel();
                _monitoringTimer?.Dispose();
                _isBotRunning = false;
                OnBotStatusChanged("Бот остановлен");
            }
            catch (Exception ex)
            {
                OnBotStatusChanged($"Ошибка остановки бота: {ex.Message}");
            }
        }

        private static void OnBotStatusChanged(string status)
        {
            BotStatusChanged?.Invoke(null, status);
        }

        private static async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            if (update.Type != UpdateType.Message || update.Message!.Type != MessageType.Text)
                return;

            var chatId = update.Message.Chat.Id;
            var messageText = update.Message.Text;
            var username = update.Message.From.Username ?? "Unknown";

            // Автоматически авторизуем пользователя, который написал боту
            if (!_authorizedUsers.Contains(chatId))
            {
                _authorizedUsers.Add(chatId);
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: $"✅ Вы авторизованы! Теперь вы будете получать уведомления о состоянии тонеров принтеров.",
                    cancellationToken: cancellationToken
                );
            }

            // Обработка команд
            switch (messageText.ToLower())
            {
                case "/start":
                    await SendStartMessage(botClient, chatId, cancellationToken);
                    break;

                case "/printers":
                case "/принтеры":
                    await ShowPrintersList(botClient, chatId, cancellationToken);
                    break;

                case "/status":
                case "/состояние":
                    await ShowAllPrintersStatus(botClient, chatId, cancellationToken);
                    break;

                case "/low":
                case "/низкий":
                    await ShowLowTonerPrinters(botClient, chatId, cancellationToken);
                    break;

                case "/help":
                case "/помощь":
                    await SendHelpMessage(botClient, chatId, cancellationToken);
                    break;

                default:
                    // Проверяем, не является ли сообщение IP-адресом для детальной информации
                    if (System.Net.IPAddress.TryParse(messageText, out _))
                    {
                        await ShowPrinterDetails(botClient, chatId, messageText, cancellationToken);
                    }
                    else
                    {
                        await botClient.SendTextMessageAsync(
                            chatId: chatId,
                            text: "❓ Неизвестная команда. Используйте /help для списка команд.",
                            cancellationToken: cancellationToken
                        );
                    }
                    break;
            }
        }

        private static Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
        {
            var errorMessage = exception switch
            {
                ApiRequestException apiRequestException => $"Telegram API Error:\n[{apiRequestException.ErrorCode}]\n{apiRequestException.Message}",
                _ => exception.ToString()
            };

            OnBotStatusChanged($"Ошибка: {errorMessage}");
            return Task.CompletedTask;
        }

        // Остальные методы остаются без изменений...
        // (SendStartMessage, SendHelpMessage, ShowPrintersList, и т.д.)

        private static async Task SendStartMessage(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            var message = $"👋 *Добро пожаловать в бот мониторинга принтеров!*\n\n" +
                "Я буду отслеживать уровень тонера в ваших принтерах и сообщать, когда нужно заменить картридж.\n\n" +
                "📋 *Доступные команды:*\n" +
                "/printers - Список всех принтеров\n" +
                "/status - Состояние всех принтеров\n" +
                "/low - Принтеры с низким уровнем тонера (<10%)\n" +
                "/help - Подробная помощь\n\n" +
                "🔔 *Уведомления:*\n" +
                "• При уровне тонера <10% - предупреждение\n" +
                "• При уровне тонера <5% - срочная рекомендация\n" +
                "• При уровне тонера =0% - требование срочной замены";

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: message,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken
            );
        }

        private static async Task SendHelpMessage(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            var message = "📚 *Справка по командам*\n\n" +
                "*Основные команды:*\n" +
                "/start - Начать работу с ботом\n" +
                "/printers - Показать список всех принтеров\n" +
                "/status - Показать состояние всех принтеров\n" +
                "/low - Показать принтеры с низким уровнем тонера (<10%)\n\n" +
                "*Детальная информация:*\n" +
                "Отправьте IP-адрес принтера, чтобы увидеть подробную информацию о нём\n\n" +
                "*Уровни оповещения:*\n" +
                "🔴 *Критический (<5%)* - Срочно замените картридж\n" +
                "🟠 *Низкий (5-10%)* - Рекомендуется замена\n" +
                "🟡 *Средний (10-30%)* - Скоро потребуется замена\n" +
                "🟢 *Нормальный (>30%)* - Достаточный уровень\n\n" +
                "Автоматическая проверка выполняется каждые 30 минут.";

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: message,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken
            );
        }

        private static async Task ShowPrintersList(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            if (_mainWindow?.Printers == null || _mainWindow.Printers.Count == 0)
            {
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: "📭 Список принтеров пуст. Добавьте принтеры в программе.",
                    cancellationToken: cancellationToken
                );
                return;
            }

            var message = "📋 *Список принтеров:*\n\n";
            int index = 1;

            foreach (var printer in _mainWindow.Printers)
            {
                string statusEmoji = GetStatusEmoji(printer.PrinterStatus);
                message += $"{index}. {statusEmoji} *{printer.Name}*\n";
                message += $"   IP: `{printer.IpAddress}`\n";
                message += $"   Модель: {printer.Model ?? "Неизвестно"}\n";
                message += $"   Черный: {GetTonerEmoji(printer.BlackToner)} {printer.BlackToner}%\n";

                if (printer.ShowAnyColorToner)
                {
                    if (printer.CyanToner >= 0)
                        message += $"   🔵 Cyan: {printer.CyanToner}%\n";
                    if (printer.MagentaToner >= 0)
                        message += $"   🟣 Magenta: {printer.MagentaToner}%\n";
                    if (printer.YellowToner >= 0)
                        message += $"   🟡 Yellow: {printer.YellowToner}%\n";
                }

                message += $"   Статус: {printer.PrinterStatus}\n\n";
                index++;
            }

            message += "Для подробной информации отправьте IP-адрес принтера.";

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: message,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken
            );
        }

        private static async Task ShowAllPrintersStatus(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            if (_mainWindow?.Printers == null || _mainWindow.Printers.Count == 0)
            {
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: "📭 Список принтеров пуст.",
                    cancellationToken: cancellationToken
                );
                return;
            }

            var message = "📊 *Состояние принтеров:*\n\n";

            // Обновляем данные принтеров
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                foreach (var printer in _mainWindow.Printers)
                {
                    _mainWindow.UpdatePrinterData(printer);
                }
            });

            foreach (var printer in _mainWindow.Printers)
            {
                string statusEmoji = GetStatusEmoji(printer.PrinterStatus);
                string tonerStatus = GetTonerStatusText(printer.BlackToner);

                message += $"{statusEmoji} *{printer.Name}*\n";
                message += $"IP: `{printer.IpAddress}`\n";
                message += $"Тонер: {GetTonerEmoji(printer.BlackToner)} {printer.BlackToner}% - {tonerStatus}\n";

                if (printer.ShowAnyColorToner)
                {
                    var colorStatuses = new List<string>();
                    if (printer.CyanToner >= 0)
                        colorStatuses.Add($"🔵 C:{printer.CyanToner}%");
                    if (printer.MagentaToner >= 0)
                        colorStatuses.Add($"🟣 M:{printer.MagentaToner}%");
                    if (printer.YellowToner >= 0)
                        colorStatuses.Add($"🟡 Y:{printer.YellowToner}%");

                    if (colorStatuses.Any())
                        message += $"Цветные: {string.Join(" ", colorStatuses)}\n";
                }

                if (printer.WasteTonerLevel > 80)
                    message += $"⚠️ Бункер отработки: {printer.WasteTonerLevel}%\n";

                message += "\n";
            }

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: message,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken
            );
        }

        private static async Task ShowLowTonerPrinters(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            if (_mainWindow?.Printers == null || _mainWindow.Printers.Count == 0)
            {
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: "📭 Список принтеров пуст.",
                    cancellationToken: cancellationToken
                );
                return;
            }

            var lowTonerPrinters = new List<string>();
            var criticalPrinters = new List<string>();

            foreach (var printer in _mainWindow.Printers)
            {
                // Проверяем черный тонер
                if (printer.BlackToner <= 10)
                {
                    string message = $"• *{printer.Name}* ({printer.IpAddress})\n";
                    message += $"  Черный тонер: {GetTonerEmoji(printer.BlackToner)} {printer.BlackToner}%";

                    if (printer.BlackToner <= 0)
                        criticalPrinters.Add($"🔴 {message}\n  ⚠️ *СРОЧНО ЗАМЕНИТЕ КАРТРИДЖ!*");
                    else if (printer.BlackToner < 5)
                        criticalPrinters.Add($"🔴 {message}\n  ⚠️ *Критически низкий уровень!*");
                    else
                        lowTonerPrinters.Add($"🟠 {message}");
                }

                // Проверяем цветные тонеры
                if (printer.ShowAnyColorToner)
                {
                    if (printer.CyanToner <= 10)
                        AddColorLowToner(printer, "Cyan", printer.CyanToner, lowTonerPrinters, criticalPrinters);
                    if (printer.MagentaToner <= 10)
                        AddColorLowToner(printer, "Magenta", printer.MagentaToner, lowTonerPrinters, criticalPrinters);
                    if (printer.YellowToner <= 10)
                        AddColorLowToner(printer, "Yellow", printer.YellowToner, lowTonerPrinters, criticalPrinters);
                }
            }

            if (!criticalPrinters.Any() && !lowTonerPrinters.Any())
            {
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: "✅ У всех принтеров нормальный уровень тонера (>10%)",
                    cancellationToken: cancellationToken
                );
                return;
            }

            var messageText = "🔔 *Состояние тонеров:*\n\n";

            if (criticalPrinters.Any())
            {
                messageText += "*🔴 КРИТИЧЕСКИЙ УРОВЕНЬ:*\n";
                messageText += string.Join("\n", criticalPrinters);
                messageText += "\n\n";
            }

            if (lowTonerPrinters.Any())
            {
                messageText += "*🟠 НИЗКИЙ УРОВЕНЬ (<10%):*\n";
                messageText += string.Join("\n", lowTonerPrinters);
            }

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: messageText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken
            );
        }

        private static void AddColorLowToner(PrinterInfo printer, string color, int level,
            List<string> lowList, List<string> criticalList)
        {
            string colorEmoji = color switch
            {
                "Cyan" => "🔵",
                "Magenta" => "🟣",
                "Yellow" => "🟡",
                _ => "🎨"
            };

            string message = $"• *{printer.Name}* ({printer.IpAddress})\n";
            message += $"  {colorEmoji} {color}: {level}%";

            if (level <= 0)
                criticalList.Add($"🔴 {message}\n  ⚠️ *СРОЧНО ЗАМЕНИТЕ КАРТРИДЖ!*");
            else if (level < 5)
                criticalList.Add($"🔴 {message}\n  ⚠️ *Критически низкий уровень!*");
            else
                lowList.Add($"🟠 {message}");
        }

        private static async Task ShowPrinterDetails(ITelegramBotClient botClient, long chatId, string ip, CancellationToken cancellationToken)
        {
            var printer = _mainWindow?.Printers?.FirstOrDefault(p => p.IpAddress == ip);

            if (printer == null)
            {
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: $"❌ Принтер с IP {ip} не найден в списке.",
                    cancellationToken: cancellationToken
                );
                return;
            }

            // Обновляем данные принтера
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _mainWindow.UpdatePrinterData(printer);
            });

            var message = $"🔍 *Детальная информация о принтере*\n\n";
            message += $"*Название:* {printer.Name}\n";
            message += $"*IP адрес:* `{printer.IpAddress}`\n";
            message += $"*Модель:* {printer.Model ?? "Неизвестно"}\n";
            message += $"*Статус:* {GetStatusEmoji(printer.PrinterStatus)} {printer.PrinterStatus}\n\n";

            message += $"*Уровни тонера:*\n";
            message += $"⚫ Черный: {GetTonerEmoji(printer.BlackToner)} {printer.BlackToner}% - {GetTonerStatusText(printer.BlackToner)}\n";

            if (printer.ShowAnyColorToner)
            {
                if (printer.CyanToner >= 0)
                    message += $"🔵 Cyan: {printer.CyanToner}% - {GetTonerStatusText(printer.CyanToner)}\n";
                if (printer.MagentaToner >= 0)
                    message += $"🟣 Magenta: {printer.MagentaToner}% - {GetTonerStatusText(printer.MagentaToner)}\n";
                if (printer.YellowToner >= 0)
                    message += $"🟡 Yellow: {printer.YellowToner}% - {GetTonerStatusText(printer.YellowToner)}\n";
            }

            message += $"\n*Бункер отработки:* {printer.WasteTonerLevel}%\n";

            if (printer.WasteTonerLevel > 90)
                message += "⚠️ *Требуется замена бункера!*\n";
            else if (printer.WasteTonerLevel > 75)
                message += "⚠️ Бункер отработки скоро потребует замены\n";

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: message,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken
            );
        }

        private static void StartTonerMonitoring()
        {
            // Запускаем мониторинг каждые 30 минут
            _monitoringTimer = new Timer(async (state) =>
            {
                await CheckTonerLevels();
            }, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(30));
        }

        private static async Task CheckTonerLevels()
        {
            if (_mainWindow?.Printers == null || !_authorizedUsers.Any())
                return;

            var notifications = new List<string>();

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                foreach (var printer in _mainWindow.Printers)
                {
                    // Обновляем данные принтера
                    _mainWindow.UpdatePrinterData(printer);

                    // Проверяем черный тонер
                    CheckAndNotifyToner(printer, "Black", printer.BlackToner, notifications);

                    // Проверяем цветные тонеры
                    if (printer.ShowAnyColorToner)
                    {
                        if (printer.CyanToner >= 0)
                            CheckAndNotifyToner(printer, "Cyan", printer.CyanToner, notifications);
                        if (printer.MagentaToner >= 0)
                            CheckAndNotifyToner(printer, "Magenta", printer.MagentaToner, notifications);
                        if (printer.YellowToner >= 0)
                            CheckAndNotifyToner(printer, "Yellow", printer.YellowToner, notifications);
                    }
                }
            });

            // Отправляем уведомления всем авторизованным пользователям
            if (notifications.Any())
            {
                string message = "🔔 *Обнаружены проблемы с тонером:*\n\n" + string.Join("\n", notifications);

                foreach (var userId in _authorizedUsers)
                {
                    try
                    {
                        await _botClient.SendTextMessageAsync(
                            chatId: userId,
                            text: message,
                            parseMode: ParseMode.Markdown
                        );
                    }
                    catch (Exception ex)
                    {
                        OnBotStatusChanged($"Ошибка отправки уведомления пользователю {userId}: {ex.Message}");
                    }
                }
            }
        }

        private static void CheckAndNotifyToner(PrinterInfo printer, string color, int level, List<string> notifications)
        {
            string printerKey = $"{printer.IpAddress}_{color}";

            if (!_lastTonerLevels.ContainsKey(printerKey))
            {
                _lastTonerLevels[printerKey] = new Dictionary<string, int>();
                _lastTonerLevels[printerKey]["lastLevel"] = level;
                _lastTonerLevels[printerKey]["lastNotification"] = 0;
                return;
            }

            int lastLevel = _lastTonerLevels[printerKey]["lastLevel"];
            int lastNotification = _lastTonerLevels[printerKey]["lastNotification"];

            // Проверяем, нужно ли отправить уведомление
            bool shouldNotify = false;
            string colorName = GetColorName(color);
            string colorEmoji = GetColorEmoji(color);

            if (level <= 0 && lastNotification < 3) // Критический уровень
            {
                notifications.Add($"🔴 *{printer.Name}*\n" +
                    $"{colorEmoji} {colorName} тонер: {level}%\n" +
                    $"⚠️ *СРОЧНО ЗАМЕНИТЕ КАРТРИДЖ! Иначе принтер перестанет печатать!*");
                shouldNotify = true;
                _lastTonerLevels[printerKey]["lastNotification"] = 3;
            }
            else if (level < 5 && level > 0 && lastNotification < 2) // Меньше 5%
            {
                notifications.Add($"🔴 *{printer.Name}*\n" +
                    $"{colorEmoji} {colorName} тонер: {level}%\n" +
                    $"⚠️ *Критически низкий уровень! Срочно замените картридж!*");
                shouldNotify = true;
                _lastTonerLevels[printerKey]["lastNotification"] = 2;
            }
            else if (level < 10 && level >= 5 && lastNotification < 1) // Меньше 10%
            {
                notifications.Add($"🟠 *{printer.Name}*\n" +
                    $"{colorEmoji} {colorName} тонер: {level}%\n" +
                    $"Рекомендуется заменить картридж в ближайшее время.");
                shouldNotify = true;
                _lastTonerLevels[printerKey]["lastNotification"] = 1;
            }
            else if (level >= 10)
            {
                // Сбрасываем счетчик уведомлений, если уровень нормализовался
                _lastTonerLevels[printerKey]["lastNotification"] = 0;
            }

            if (shouldNotify || Math.Abs(level - lastLevel) >= 20) // Значительное изменение
            {
                _lastTonerLevels[printerKey]["lastLevel"] = level;
            }
        }

        private static async Task NotifyAllUsers(string message)
        {
            if (!_authorizedUsers.Any())
                return;

            foreach (var userId in _authorizedUsers)
            {
                try
                {
                    await _botClient.SendTextMessageAsync(
                        chatId: userId,
                        text: message,
                        parseMode: ParseMode.Markdown
                    );
                }
                catch (Exception ex)
                {
                    OnBotStatusChanged($"Ошибка отправки уведомления пользователю {userId}: {ex.Message}");
                }
            }
        }

        // Вспомогательные методы
        private static string GetStatusEmoji(string status)
        {
            if (string.IsNullOrEmpty(status)) return "⚪";

            status = status.ToLower();
            if (status.Contains("в сети") || status.Contains("online") || status.Contains("готов"))
                return "🟢";
            if (status.Contains("печать") || status.Contains("print"))
                return "🔄";
            if (status.Contains("ошибка") || status.Contains("error"))
                return "🔴";
            if (status.Contains("выключен") || status.Contains("off"))
                return "⚫";

            return "🟡";
        }

        private static string GetTonerEmoji(int level)
        {
            if (level <= 0) return "⚫";
            if (level < 5) return "🔴";
            if (level < 10) return "🟠";
            if (level < 30) return "🟡";
            if (level < 70) return "🟢";
            return "💚";
        }

        private static string GetTonerStatusText(int level)
        {
            if (level <= 0) return "КРИТИЧЕСКИЙ (0%)";
            if (level < 5) return "Критически низкий";
            if (level < 10) return "Низкий";
            if (level < 30) return "Средний";
            if (level < 70) return "Хороший";
            return "Отличный";
        }

        private static string GetColorName(string color)
        {
            return color switch
            {
                "Black" => "Черный",
                "Cyan" => "Голубой (Cyan)",
                "Magenta" => "Пурпурный (Magenta)",
                "Yellow" => "Желтый",
                _ => color
            };
        }

        private static string GetColorEmoji(string color)
        {
            return color switch
            {
                "Black" => "⚫",
                "Cyan" => "🔵",
                "Magenta" => "🟣",
                "Yellow" => "🟡",
                _ => "🎨"
            };
        }
    }
}