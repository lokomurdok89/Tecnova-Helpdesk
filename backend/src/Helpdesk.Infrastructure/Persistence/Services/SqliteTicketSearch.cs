using Microsoft.Data.Sqlite;

namespace Helpdesk.Infrastructure.Persistence.Services;

internal static class SqliteTicketSearch
{
    public const string FunctionName = "helpdesk_contains_ignore_case";

    public static void Register(SqliteConnection connection) =>
        // SQLite's built-in case-insensitive comparisons only fold ASCII.
        connection.CreateFunction<string, string, bool>(FunctionName,
            (text, term) => text.Contains(term, StringComparison.OrdinalIgnoreCase), isDeterministic: true);

    public static bool Contains(string text, string term) => throw new NotSupportedException("SQLite query only.");
}
