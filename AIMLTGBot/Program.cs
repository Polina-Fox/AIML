using System;
using System.IO;
using System.Reflection;

namespace AIMLTGBot
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.InputEncoding = System.Text.Encoding.UTF8;

            Console.WriteLine("=== Telegram AIML Bot ===");

            // Определяем путь к файлу с токеном
            string tokenPath = GetTokenPath();
            Console.WriteLine($"Ищу токен в: {tokenPath}");

            // Читаем токен
            string token;
            try
            {
                if (File.Exists(tokenPath))
                {
                    token = File.ReadAllText(tokenPath).Trim();
                    Console.WriteLine($"Токен найден: {token.Substring(0, Math.Min(10, token.Length))}...");
                }
                else
                {
                    Console.WriteLine("Файл TGToken.txt не найден!");
                    token = "ВСТАВЬТЕ_ТОКЕН_СЮДА";

                    // Создаем файл рядом с исполняемым файлом
                    string exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                    string targetPath = Path.Combine(exeDir, "TGToken.txt");
                    File.WriteAllText(targetPath, token);
                    Console.WriteLine($"Создал файл в: {targetPath}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка чтения токена: {ex.Message}");
                token = "ВСТАВЬТЕ_ТОКЕН_СЮДА";
            }

            if (token == "ВСТАВЬТЕ_ТОКЕН_СЮДА" || string.IsNullOrEmpty(token) || token.Length < 10)
            {
                Console.WriteLine("\n❌ Токен не найден или неверный!");
                Console.WriteLine("\nКак получить токен:");
                Console.WriteLine("1. Откройте Telegram");
                Console.WriteLine("2. Найдите @BotFather");
                Console.WriteLine("3. Отправьте /newbot");
                Console.WriteLine("4. Следуйте инструкциям");
                Console.WriteLine("5. Получите токен (пример: 1234567890:ABCdefGHIjklMNOpqrSTUvwxYZ)");
                Console.WriteLine($"\nВставьте токен в файл: {tokenPath}");
                Console.WriteLine("\nНажмите Enter...");
                Console.ReadLine();
                return;
            }

            try
            {
                Console.WriteLine("\n🔄 Инициализация...");
                var aimlService = new AIMLService();
                using (var telegramService = new TelegramService(token, aimlService))
                {
                    Console.WriteLine($"\n✅ Бот @{telegramService.Username} запущен!");
                    Console.WriteLine("\n📱 Теперь можете:");
                    Console.WriteLine("1. Найти бота в Telegram");
                    Console.WriteLine("2. Начать общение");
                    Console.WriteLine("\n🛑 Для остановки нажмите Enter...");
                    Console.ReadLine();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n❌ Ошибка запуска: {ex.Message}");
                Console.WriteLine("\nНажмите Enter...");
                Console.ReadLine();
            }
        }

        private static string GetTokenPath()
        {
            // Пробуем несколько возможных мест

            // 1. Рядом с исполняемым файлом
            string exePath = Assembly.GetExecutingAssembly().Location;
            string exeDir = Path.GetDirectoryName(exePath);
            string path1 = Path.Combine(exeDir, "TGToken.txt");

            // 2. В папке проекта (для разработки)
            string projectDir = Directory.GetCurrentDirectory();
            string path2 = Path.Combine(projectDir, "TGToken.txt");

            // 3. В bin/Debug или bin/Release
            string binPath = AppDomain.CurrentDomain.BaseDirectory;
            string path3 = Path.Combine(binPath, "TGToken.txt");

            Console.WriteLine($"Возможные пути:");
            Console.WriteLine($"1. {path1}");
            Console.WriteLine($"2. {path2}");
            Console.WriteLine($"3. {path3}");

            // Проверяем по очереди
            if (File.Exists(path1)) return path1;
            if (File.Exists(path2)) return path2;
            if (File.Exists(path3)) return path3;

            // Возвращаем путь, где создадим файл
            return path3; // Обычно это bin/Debug/TGToken.txt
        }
    }
}