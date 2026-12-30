using System.Text.Json;

// Модели учебного материала. Сами тексты лежат в файле content.json.
public record Question(string Text, string[] Options, int Correct, string Explanation);
public record Topic(string Id, string Title, string Lesson, string Task, string Solution,
    string Link, Question[] Questions);
public record GlossaryItem(string Term, string Definition);
public record Content(Topic[] Topics, GlossaryItem[] Glossary, string Materials)
{
    public static Content Load(string path) =>
        JsonSerializer.Deserialize<Content>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidOperationException("Файл content.json пуст");
}
