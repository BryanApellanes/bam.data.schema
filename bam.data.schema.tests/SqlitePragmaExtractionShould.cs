using System.Data;
using System.Data.SQLite;
using Bam.Data.SQLite;
using Bam.DependencyInjection;
using Bam.Test;

namespace Bam.Data.Schema.Tests
{
    /// <summary>
    /// bam.data.schema#13: <see cref="SQLiteSchemaExtractor"/> quotes table names as SQL string literals when querying
    /// <c>PRAGMA TABLE_INFO</c>, so tables whose names contain <c>'</c> extract cleanly and untrusted database files
    /// cannot inject SQL through table names.
    /// </summary>
    [UnitTestMenu("SQLite pragma extraction should", Selector = "sqprgx")]
    public class SqlitePragmaExtractionShould : UnitTestMenuContainer
    {
        public SqlitePragmaExtractionShould(ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void ExtractColumnsFromATableWhoseNameContainsASingleQuote()
        {
            When.A<string>("extracts column metadata from a SQLite table whose name contains a single quote",
                () => TempDirectory(),
                directory =>
                {
                    try
                    {
                        const string tableName = "O'Reilly";
                        SQLiteDatabase database = SQLiteDatabase.FromFile(new FileInfo(Path.Combine(directory, "quoted.db")));
                        database.ExecuteSql("CREATE TABLE \"O'Reilly\" (Id INTEGER PRIMARY KEY, Title TEXT NOT NULL, Notes TEXT)");
                        SQLiteSchemaExtractor extractor = new SQLiteSchemaExtractor(database);
                        return new QuotedTableOutcome(
                            extractor.GetTableNames(),
                            extractor.GetColumnNames(tableName),
                            extractor.GetKeyColumnName(tableName),
                            extractor.GetColumnDataType(tableName, "Title"),
                            extractor.GetColumnNullable(tableName, "Title"),
                            extractor.GetColumnNullable(tableName, "Notes"));
                    }
                    finally
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDelete(directory);
                    }
                })
            .TheTest
            .ShouldPass<QuotedTableOutcome>((because, _, outcome) =>
            {
                because.ItsTrue($"the table list contains O'Reilly ({string.Join(",", outcome.Tables)})", outcome.Tables.SequenceEqual(new[] { "O'Reilly" }));
                because.ItsTrue($"all three columns are extracted ({string.Join(",", outcome.Columns)})", outcome.Columns.SequenceEqual(new[] { "Id", "Title", "Notes" }));
                because.ItsTrue($"Id is extracted as primary key ({outcome.KeyColumn})", outcome.KeyColumn == "Id");
                because.ItsTrue($"Title extracts as String ({outcome.TitleType})", outcome.TitleType == DataTypes.String);
                because.ItsTrue("Title NOT NULL is preserved", !outcome.TitleNullable);
                because.ItsTrue("Notes nullable is preserved", outcome.NotesNullable);
            })
            .SoBeHappy()
            .UnlessItFailed();
        }

        [UnitTest]
        public void NotExecuteInjectedSqlInATableName()
        {
            When.A<string>("extracts a SQLite database containing a table name crafted to inject SQL into PRAGMA TABLE_INFO",
                () => TempDirectory(),
                directory =>
                {
                    try
                    {
                        const string maliciousTable = "x'); CREATE TABLE Injected (Id INTEGER); --";
                        SQLiteDatabase database = SQLiteDatabase.FromFile(new FileInfo(Path.Combine(directory, "untrusted.db")));
                        database.ExecuteSql($"CREATE TABLE \"{maliciousTable}\" (Id INTEGER PRIMARY KEY, Payload TEXT)");
                        SQLiteSchemaExtractor extractor = new SQLiteSchemaExtractor(database);
                        string[] columns = extractor.GetColumnNames(maliciousTable);
                        string keyColumn = extractor.GetKeyColumnName(maliciousTable);
                        DataTypes payloadType = extractor.GetColumnDataType(maliciousTable, "Payload");
                        DataTable injectedCheck = database.GetDataTable("SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'Injected'");
                        return new InjectionOutcome(
                            SQLiteSchemaExtractor.FormatPragmaTableInfoSql(maliciousTable),
                            extractor.GetTableNames(),
                            columns,
                            keyColumn,
                            payloadType,
                            injectedCheck.Rows.Count);
                    }
                    finally
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDelete(directory);
                    }
                })
            .TheTest
            .ShouldPass<InjectionOutcome>((because, _, outcome) =>
            {
                because.ItsTrue($"single quotes are doubled in the PRAGMA literal ({outcome.Sql})",
                    outcome.Sql == "PRAGMA TABLE_INFO('x''); CREATE TABLE Injected (Id INTEGER); --')");
                because.ItsTrue("no Injected table was created", outcome.InjectedTableCount == 0);
                because.ItsTrue($"only the original table exists ({string.Join(",", outcome.Tables)})",
                    outcome.Tables.Length == 1 && outcome.Tables[0] == "x'); CREATE TABLE Injected (Id INTEGER); --");
                because.ItsTrue($"the oddly named table still extracts its columns ({string.Join(",", outcome.Columns)})",
                    outcome.Columns.SequenceEqual(new[] { "Id", "Payload" }));
                because.ItsTrue($"key column is extracted ({outcome.KeyColumn})", outcome.KeyColumn == "Id");
                because.ItsTrue($"Payload column type is String ({outcome.PayloadType})", outcome.PayloadType == DataTypes.String);
            })
            .SoBeHappy()
            .UnlessItFailed();
        }

        private static string TempDirectory()
        {
            string directory = Path.Combine(Path.GetTempPath(), "bam-sqprgx-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        private static void TryDelete(string directory)
        {
            try
            {
                Directory.Delete(directory, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private sealed record QuotedTableOutcome(
            string[] Tables,
            string[] Columns,
            string KeyColumn,
            DataTypes TitleType,
            bool TitleNullable,
            bool NotesNullable);

        private sealed record InjectionOutcome(
            string Sql,
            string[] Tables,
            string[] Columns,
            string KeyColumn,
            DataTypes PayloadType,
            int InjectedTableCount);
    }
}
