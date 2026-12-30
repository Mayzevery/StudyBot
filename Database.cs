using Microsoft.Data.Sqlite;

// Хранение пользователей, результатов и ошибок в SQLite.
public class Database
{
    private readonly string _connectionString;

    public Database(string path)
    {
        _connectionString = $"Data Source={path}";
        Execute(@"
            CREATE TABLE IF NOT EXISTS users (
                user_id INTEGER PRIMARY KEY,
                name    TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS results (
                id         INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id    INTEGER NOT NULL,
                topic_id   TEXT    NOT NULL,
                score      INTEGER NOT NULL,
                created_at TEXT    NOT NULL DEFAULT CURRENT_TIMESTAMP);
            CREATE TABLE IF NOT EXISTS mistakes (
                user_id  INTEGER NOT NULL,
                question TEXT    NOT NULL,
                PRIMARY KEY (user_id, question));");
    }

    public void SaveUser(long userId, string name) => Execute(
        "INSERT INTO users (user_id, name) VALUES ($user, $name) " +
        "ON CONFLICT(user_id) DO UPDATE SET name = $name",
        ("$user", userId), ("$name", name));

    public void SaveResult(long userId, string topicId, int score) => Execute(
        "INSERT INTO results (user_id, topic_id, score) VALUES ($user, $topic, $score)",
        ("$user", userId), ("$topic", topicId), ("$score", score));

    public void AddMistake(long userId, string question) => Execute(
        "INSERT OR IGNORE INTO mistakes (user_id, question) VALUES ($user, $q)",
        ("$user", userId), ("$q", question));

    public void RemoveMistake(long userId, string question) => Execute(
        "DELETE FROM mistakes WHERE user_id = $user AND question = $q",
        ("$user", userId), ("$q", question));

    public HashSet<string> Mistakes(long userId) =>
        Query("SELECT question FROM mistakes WHERE user_id = $user",
            r => r.GetString(0), ("$user", userId)).ToHashSet();

    // Лучший балл пользователя по каждой теме.
    public Dictionary<string, int> BestScores(long userId) =>
        Query("SELECT topic_id, MAX(score) FROM results WHERE user_id = $user GROUP BY topic_id",
            r => (Topic: r.GetString(0), Score: r.GetInt32(1)), ("$user", userId))
        .ToDictionary(x => x.Topic, x => x.Score);

    public int Attempts(long userId) =>
        Query("SELECT COUNT(*) FROM results WHERE user_id = $user",
            r => r.GetInt32(0), ("$user", userId)).FirstOrDefault();

    // Рейтинг: сумма лучших баллов по всем темам.
    public List<(string Name, int Points)> Top(int count) => Query(
        @"SELECT u.name, SUM(b.best) AS points
          FROM (SELECT user_id, topic_id, MAX(score) AS best FROM results
                GROUP BY user_id, topic_id) b
          JOIN users u ON u.user_id = b.user_id
          GROUP BY b.user_id ORDER BY points DESC LIMIT $count",
        r => (r.GetString(0), r.GetInt32(1)), ("$count", count));

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map,
        params (string Name, object Value)[] parameters)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);

        var rows = new List<T>();
        using var reader = command.ExecuteReader();
        while (reader.Read()) rows.Add(map(reader));
        return rows;
    }
}
