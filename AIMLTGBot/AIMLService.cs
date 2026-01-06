using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace AIMLTGBot
{
    public class AIMLService
    {
        private class AimlCategory
        {
            public string Pattern { get; set; }
            public string That { get; set; }
            public string Template { get; set; }
        }

        private class UserData
        {
            public string UserName { get; set; }
            public string LastTopic { get; set; }
            public string LastBotMessage { get; set; }
        }

        private readonly Dictionary<long, UserData> _users = new Dictionary<long, UserData>();
        private readonly List<AimlCategory> _categories = new List<AimlCategory>();

        public AIMLService()
        {
            Console.WriteLine("🚀 Инициализация AIML сервиса...");
            LoadAimlFiles();
        }

        private void LoadAimlFiles()
        {
            try
            {
                Directory.CreateDirectory("aiml");
                string[] aimlFiles = Directory.GetFiles("aiml", "*.aiml");

                foreach (var file in aimlFiles)
                {
                    Console.WriteLine($"📄 Загружаю AIML файл: {Path.GetFileName(file)}");
                    LoadAimlFile(file);
                }

                Console.WriteLine($"✅ Загружено {_categories.Count} AIML категорий");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Ошибка загрузки AIML: {ex.Message}");
            }
        }

        private void LoadAimlFile(string filePath)
        {
            try
            {
                var xmlDoc = new XmlDocument();
                xmlDoc.Load(filePath);

                var categoryNodes = xmlDoc.SelectNodes("//category");

                foreach (XmlNode categoryNode in categoryNodes)
                {
                    var category = new AimlCategory();

                    // Читаем pattern
                    var patternNode = categoryNode.SelectSingleNode("pattern");
                    if (patternNode != null)
                    {
                        category.Pattern = NormalizePattern(patternNode.InnerText.Trim());
                    }

                    // Читаем that (контекст)
                    var thatNode = categoryNode.SelectSingleNode("that");
                    if (thatNode != null)
                    {
                        category.That = NormalizeText(thatNode.InnerText.Trim());
                    }

                    // Читаем template
                    var templateNode = categoryNode.SelectSingleNode("template");
                    if (templateNode != null)
                    {
                        category.Template = templateNode.InnerXml;
                    }

                    if (!string.IsNullOrEmpty(category.Pattern) && !string.IsNullOrEmpty(category.Template))
                    {
                        _categories.Add(category);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Ошибка парсинга AIML файла: {ex.Message}");
            }
        }

        public string Talk(long userId, string telegramName, string message)
        {
            try
            {
                Console.WriteLine($"\n📨 Сообщение от {telegramName} (ID: {userId}): '{message}'");

                if (!_users.TryGetValue(userId, out var user))
                {
                    user = new UserData { UserName = telegramName };
                    _users[userId] = user;
                    Console.WriteLine($"   Создан новый пользователь: {user.UserName}");
                }

                // Нормализуем сообщение для поиска паттерна
                string normalizedMessage = NormalizeText(message);
                Console.WriteLine($"   Нормализовано: '{normalizedMessage}'");

                string response = FindAimlResponse(normalizedMessage, user);
                user.LastBotMessage = response;

                Console.WriteLine($"🤖 Ответ: {response}");
                return response;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Ошибка: {ex.Message}");
                return "Произошла ошибка. Попробуйте еще раз.";
            }
        }

        private string NormalizeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            // Приводим к верхнему регистру
            text = text.ToUpperInvariant();

            // Заменяем русскую Ё на Е
            text = text.Replace('Ё', 'Е');

            // Удаляем знаки препинания (но сохраняем звездочки для паттернов)
            text = Regex.Replace(text, @"[^\w\s\*]", " ");

            // Удаляем лишние пробелы
            text = Regex.Replace(text, @"\s+", " ");

            return text.Trim();
        }

        private string NormalizePattern(string pattern)
        {
            // Нормализуем паттерн, но сохраняем wildcards (*)
            string normalized = NormalizeText(pattern);

            // Удаляем двойные звездочки
            normalized = Regex.Replace(normalized, @"\*+", "*");

            return normalized;
        }

        private string FindAimlResponse(string input, UserData user)
        {
            // Сначала ищем категории с подходящим that (контекстом)
            if (!string.IsNullOrEmpty(user.LastBotMessage))
            {
                string normalizedLastBot = NormalizeText(user.LastBotMessage);
                foreach (var category in _categories.Where(c => !string.IsNullOrEmpty(c.That)))
                {
                    if (normalizedLastBot.Contains(category.That) &&
                        MatchPattern(category.Pattern, input))
                    {
                        return ProcessTemplate(category.Template, user, category.Pattern, input);
                    }
                }
            }

            // Затем ищем категории без that
            foreach (var category in _categories.Where(c => string.IsNullOrEmpty(c.That)))
            {
                if (MatchPattern(category.Pattern, input))
                {
                    return ProcessTemplate(category.Template, user, category.Pattern, input);
                }
            }

            return "Я лучше всего разбираюсь в распознавании образов. " +
                   "Спроси меня: 'Какие образы ты распознаешь?' или 'Расскажи о кнопке Play'";
        }

        private bool MatchPattern(string pattern, string input)
        {
            if (pattern == "*") return true;

            if (pattern == input) return true;

            // Обрабатываем wildcards
            if (pattern.Contains("*"))
            {
                string regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", "(.*)") + "$";
                return Regex.IsMatch(input, regexPattern, RegexOptions.IgnoreCase);
            }

            return false;
        }

        private string ExtractWildcardContent(string pattern, string input)
        {
            if (!pattern.Contains("*")) return string.Empty;

            string regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", "(.*)") + "$";
            var match = Regex.Match(input, regexPattern, RegexOptions.IgnoreCase);

            if (match.Success && match.Groups.Count > 1)
            {
                return match.Groups[1].Value.Trim();
            }

            return string.Empty;
        }

        private string ProcessTemplate(string template, UserData user, string pattern, string input)
        {
            string result = template;
            string starContent = ExtractWildcardContent(pattern, input);

            // Обработка <star/>
            if (!string.IsNullOrEmpty(starContent))
            {
                result = result.Replace("<star/>", starContent);
            }

            // Обработка <set> тегов (должна быть перед <get>)
            ProcessSetTags(ref result, user);

            // Обработка <get> тегов
            result = ProcessGetTags(result, user);

            // Обработка <condition>
            result = ProcessConditionTags(result, user);

            // Обработка <random>
            result = ProcessRandomTag(result);

            // Обработка <srai>
            result = ProcessSraiTags(result, user);

            // Удаляем <think> теги
            result = result.Replace("<think>", "").Replace("</think>", "");

            // Удаляем оставшиеся XML теги
            result = Regex.Replace(result, @"<[^>]+>", "");

            return result.Trim();
        }

        private void ProcessSetTags(ref string template, UserData user)
        {
            // Обработка <set name="username">
            int usernameSetStart;
            while ((usernameSetStart = template.IndexOf("<set name=\"username\">")) != -1)
            {
                int start = usernameSetStart + 21;
                int end = template.IndexOf("</set>", start);
                if (end > start)
                {
                    string usernameValue = template.Substring(start, end - start).Trim();
                    user.UserName = usernameValue;
                    template = template.Remove(usernameSetStart, end + 7 - usernameSetStart);
                }
            }

            // Обработка <set name="last_topic">
            int topicSetStart;
            while ((topicSetStart = template.IndexOf("<set name=\"last_topic\">")) != -1)
            {
                int start = topicSetStart + 24;
                int end = template.IndexOf("</set>", start);
                if (end > start)
                {
                    string topicValue = template.Substring(start, end - start).Trim();
                    user.LastTopic = topicValue;
                    template = template.Remove(topicSetStart, end + 7 - topicSetStart);
                }
            }
        }

        private string ProcessGetTags(string template, UserData user)
        {
            string result = template;

            // Обработка <get name="username"/>
            result = result.Replace("<get name=\"username\"/>",
                string.IsNullOrEmpty(user.UserName) ? "друг" : user.UserName);

            // Обработка <get name="last_topic"/>
            result = result.Replace("<get name=\"last_topic\"/>",
                string.IsNullOrEmpty(user.LastTopic) ? "ни о чем" : user.LastTopic);

            return result;
        }

        private string ProcessConditionTags(string template, UserData user)
        {
            string result = template;

            // Обработка условий для username
            int conditionStart;
            while ((conditionStart = result.IndexOf("<condition name=\"username\">")) != -1)
            {
                int conditionEnd = result.IndexOf("</condition>", conditionStart);
                if (conditionEnd == -1) break;

                string conditionBlock = result.Substring(conditionStart, conditionEnd + 12 - conditionStart);
                string selectedContent = "";

                if (string.IsNullOrEmpty(user.UserName))
                {
                    // Выбираем первый li (value="")
                    int liStart = conditionBlock.IndexOf("<li value=\"\">");
                    if (liStart != -1)
                    {
                        liStart += 13;
                        int liEnd = conditionBlock.IndexOf("</li>", liStart);
                        if (liEnd > liStart)
                        {
                            selectedContent = conditionBlock.Substring(liStart, liEnd - liStart);
                        }
                    }
                }
                else
                {
                    // Выбираем второй li (без value)
                    int firstLiEnd = conditionBlock.IndexOf("</li>");
                    if (firstLiEnd != -1)
                    {
                        int liStart = conditionBlock.IndexOf("<li>", firstLiEnd);
                        if (liStart != -1)
                        {
                            liStart += 4;
                            int liEnd = conditionBlock.IndexOf("</li>", liStart);
                            if (liEnd > liStart)
                            {
                                selectedContent = conditionBlock.Substring(liStart, liEnd - liStart);
                            }
                        }
                    }
                }

                result = result.Replace(conditionBlock, selectedContent);
            }

            return result;
        }

        private string ProcessRandomTag(string template)
        {
            string result = template;

            int randomStart;
            while ((randomStart = result.IndexOf("<random>")) != -1)
            {
                int randomEnd = result.IndexOf("</random>", randomStart);
                if (randomEnd == -1) break;

                string randomBlock = result.Substring(randomStart, randomEnd + 9 - randomStart);
                var options = new List<string>();

                int liStart = randomBlock.IndexOf("<li>");
                while (liStart != -1)
                {
                    liStart += 4;
                    int liEnd = randomBlock.IndexOf("</li>", liStart);
                    if (liEnd == -1) break;

                    string option = randomBlock.Substring(liStart, liEnd - liStart).Trim();
                    options.Add(option);
                    liStart = randomBlock.IndexOf("<li>", liEnd);
                }

                if (options.Count > 0)
                {
                    Random rnd = new Random();
                    string selected = options[rnd.Next(options.Count)];
                    result = result.Replace(randomBlock, selected);
                }
                else
                {
                    result = result.Replace(randomBlock, "");
                }
            }

            return result;
        }

        private string ProcessSraiTags(string template, UserData user)
        {
            string result = template;

            int sraiStart;
            while ((sraiStart = result.IndexOf("<srai>")) != -1)
            {
                int sraiEnd = result.IndexOf("</srai>", sraiStart);
                if (sraiEnd == -1) break;

                string sraiContent = result.Substring(sraiStart + 6, sraiEnd - sraiStart - 6);
                string normalizedSrai = NormalizeText(sraiContent);

                // Ищем категорию с таким паттерном
                string sraiResponse = "Не понимаю";
                foreach (var category in _categories)
                {
                    if (category.Pattern == normalizedSrai)
                    {
                        sraiResponse = ProcessTemplate(category.Template, user, category.Pattern, normalizedSrai);
                        break;
                    }
                }

                result = result.Replace($"<srai>{sraiContent}</srai>", sraiResponse);
            }

            return result;
        }
    }
}