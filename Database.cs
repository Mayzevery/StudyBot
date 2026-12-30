using Microsoft.Data.Sqlite;

// Хранение результатов тестов в SQLite (файл studybot.db).
public class Database
{
    private const string ConnectionString = "Data Source=studybot.db";

    public Database() => Execute(
        @"CREATE TABLE IF NOT EXISTS results (
            id         INTEGER PRIMARY KEY AUTOINCREMENT,
            user_id    INTEGER NOT NULL,
            topic_id   TEXT    NOT NULL,
            score      INTEGER NOT NULL,
            created_at TEXT    NOT NULL DEFAULT CURRENT_TIMESTAMP)");

    public void SaveResult(long userId, string topicId, int score) => Execute(
        "INSERT INTO results (user_id, topic_id, score) VALUES ($user, $topic, $score)",
        ("$user", userId), ("$topic", topicId), ("$score", score));

    // Лучший балл пользователя по каждой теме.
    public Dictionary<string, int> BestScores(long userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT topic_id, MAX(score) FROM results WHERE user_id = $user GROUP BY topic_id";
        command.Parameters.AddWithValue("$user", userId);

        var scores = new Dictionary<string, int>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            scores[reader.GetString(0)] = reader.GetInt32(1);
        return scores;
    }

    private static SqliteConnection Open()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    private static void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }
}
