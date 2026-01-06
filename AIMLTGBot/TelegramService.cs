using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AIMLTGBot
{
    public class TelegramService : IDisposable
    {
        private readonly string _token;
        private readonly AIMLService _aimlService;
        private readonly Timer _timer;
        private int _lastUpdateId = 0;
        private bool _isRunning = true;

        public string Username { get; private set; }

        public TelegramService(string token, AIMLService aimlService)
        {
            _token = token;
            _aimlService = aimlService;
            Username = "HelpBot";

            // Получаем информацию о боте
            GetBotInfo();

            Console.WriteLine($"🤖 Бот @{Username} запущен!");

            // Запускаем таймер для проверки сообщений
            _timer = new Timer(CheckMessages, null, 0, 2000);
        }

        private void GetBotInfo()
        {
            try
            {
                using (var client = new HttpClient())
                {
                    string url = $"https://api.telegram.org/bot{_token}/getMe";
                    var response = client.GetAsync(url).Result;
                    if (response.IsSuccessStatusCode)
                    {
                        var json = response.Content.ReadAsStringAsync().Result;
                        // Простой парсинг JSON
                        int start = json.IndexOf("\"username\":\"") + 12;
                        if (start > 12)
                        {
                            int end = json.IndexOf("\"", start);
                            Username = json.Substring(start, end - start);
                        }
                    }
                }
            }
            catch
            {
                Username = "HelpBot";
            }
        }

        private async void CheckMessages(object state)
        {
            if (!_isRunning) return;

            try
            {
                using (var client = new HttpClient())
                {
                    string url = $"https://api.telegram.org/bot{_token}/getUpdates?offset={_lastUpdateId + 1}&timeout=1";
                    var response = await client.GetAsync(url);

                    if (response.IsSuccessStatusCode)
                    {
                        var json = await response.Content.ReadAsStringAsync();
                        ProcessUpdates(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка проверки сообщений: {ex.Message}");
            }
        }

        private void ProcessUpdates(string json)
        {
            try
            {
                int pos = 0;

                while (true)
                {
                    // Ищем update_id
                    int idStart = json.IndexOf("\"update_id\":", pos);
                    if (idStart == -1) break;

                    idStart += 12;
                    int idEnd = json.IndexOf(",", idStart);
                    string idStr = json.Substring(idStart, idEnd - idStart).Trim();
                    int updateId = int.Parse(idStr);

                    // Ищем сообщение
                    int msgStart = json.IndexOf("\"message\":{", idEnd);
                    if (msgStart == -1) break;

                    // Ищем chat id
                    int chatStart = json.IndexOf("\"chat\":{", msgStart);
                    int idChatStart = json.IndexOf("\"id\":", chatStart) + 5;
                    int idChatEnd = json.IndexOf(",", idChatStart);
                    string chatIdStr = json.Substring(idChatStart, idChatEnd - idChatStart).Trim();
                    long chatId = long.Parse(chatIdStr);

                    // Ищем текст сообщения
                    int textStart = json.IndexOf("\"text\":\"", idChatEnd);
                    if (textStart == -1) break;

                    textStart += 8;
                    int textEnd = json.IndexOf("\"", textStart);
                    string messageText = json.Substring(textStart, textEnd - textStart);

                    // ДЕКОДИРУЕМ Unicode escape-последовательности
                    messageText = DecodeUnicodeEscapes(messageText);

                    // Ищем имя пользователя
                    string userName = "Пользователь";
                    int nameStart = json.IndexOf("\"first_name\":\"", textEnd);
                    if (nameStart != -1)
                    {
                        nameStart += 14;
                        int nameEnd = json.IndexOf("\"", nameStart);
                        userName = json.Substring(nameStart, nameEnd - nameStart);
                        userName = DecodeUnicodeEscapes(userName);
                    }

                    // Обновляем lastUpdateId
                    if (updateId > _lastUpdateId)
                    {
                        _lastUpdateId = updateId;
                    }

                    // Обрабатываем сообщение
                    ProcessMessage(chatId, userName, messageText);

                    pos = textEnd;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка парсинга: {ex.Message}");
            }
        }

        private string DecodeUnicodeEscapes(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;

            // Декодируем Unicode escape-последовательности вида \u041f
            StringBuilder result = new StringBuilder();
            int i = 0;
            while (i < input.Length)
            {
                if (i + 5 < input.Length &&
                    input[i] == '\\' &&
                    input[i + 1] == 'u' &&
                    IsHexDigit(input[i + 2]) &&
                    IsHexDigit(input[i + 3]) &&
                    IsHexDigit(input[i + 4]) &&
                    IsHexDigit(input[i + 5]))
                {
                    // Извлекаем код символа
                    string hexCode = input.Substring(i + 2, 4);
                    int charCode = Convert.ToInt32(hexCode, 16);
                    result.Append((char)charCode);
                    i += 6;
                }
                else
                {
                    result.Append(input[i]);
                    i++;
                }
            }

            return result.ToString();
        }

        private bool IsHexDigit(char c)
        {
            return (c >= '0' && c <= '9') ||
                   (c >= 'A' && c <= 'F') ||
                   (c >= 'a' && c <= 'f');
        }

        private async void ProcessMessage(long chatId, string userName, string messageText)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {userName}: {messageText}");

            try
            {
                // Получаем ответ от AIML
                string response = _aimlService.Talk(chatId, userName, messageText);

                Console.WriteLine($"🤖 Бот: {response}");

                // Отправляем ответ
                await SendMessage(chatId, response);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка обработки: {ex.Message}");
            }
        }

        private async Task SendMessage(long chatId, string text)
        {
            try
            {
                using (var client = new HttpClient())
                {
                    // Альтернатива HttpUtility.UrlEncode
                    string encodedText = Uri.EscapeDataString(text);
                    string url = $"https://api.telegram.org/bot{_token}/sendMessage?chat_id={chatId}&text={encodedText}";

                    var response = await client.GetAsync(url);
                    if (!response.IsSuccessStatusCode)
                    {
                        Console.WriteLine($"Ошибка отправки: {response.StatusCode}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка отправки: {ex.Message}");
            }
        }

        public void Dispose()
        {
            _isRunning = false;
            _timer?.Dispose();
            Console.WriteLine("🛑 Бот остановлен.");
        }
    }
}