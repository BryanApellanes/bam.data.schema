using System.Data.SQLite;
using Bam.Data.SQLite;
using Bam.DependencyInjection;
using Bam.Test;

namespace Bam.Data.Schema.Tests
{
    /// <summary>
    /// bam.data#6 step 3: <see cref="SQLiteSchemaExtractor"/> reads <see cref="SQLiteVectorWidths.TableName"/> to turn
    /// recorded BLOB columns back into vector columns, fixed or open, and leaves the table itself out.
    /// </summary>
    [UnitTestMenu("SQLite vector extraction should", Selector = "sqvecx")]
    public class SqliteVectorExtractionShould : UnitTestMenuContainer
    {
        public SqliteVectorExtractionShould(ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void ExtractRecordedBlobsAsVectorColumns()
        {
            When.A<string>("extracts a table with a fixed vector, an open vector already written 3 wide, and a plain BLOB",
                () => TempDirectory(),
                directory =>
                {
                    try
                    {
                        SQLiteDatabase database = SQLiteDatabase.FromFile(new FileInfo(Path.Combine(directory, "vectors.db")));
                        // The vector columns are added the way the schema writer adds them, so the width table and its
                        // rows are bam.data's own; then a 3-wide write fixes the open column's width in this database.
                        database.ExecuteSql("CREATE TABLE Doc (Id INTEGER PRIMARY KEY, Raw BLOB)");
                        SQLiteSqlStringBuilder add = new SQLiteSqlStringBuilder();
                        add.WriteAddColumn("Doc", new VectorColumnAttribute(3) { Name = "Fixed" });
                        add.WriteAddColumn("Doc", new VectorColumnAttribute { Name = "Open" });
                        database.ExecuteSchemaScript(add, new SQLiteParameterBuilder());
                        database.ExecuteSql("INSERT INTO Doc (Id, Open) VALUES (1, x'000000000000803F00000000')");
                        SQLiteSchemaExtractor extractor = new SQLiteSchemaExtractor(database);
                        return new ExtractionOutcome(
                            extractor.GetTableNames(),
                            Describe(extractor, "Doc", "Fixed"),
                            Describe(extractor, "Doc", "Open"),
                            Describe(extractor, "Doc", "Raw"),
                            Describe(extractor, "doc", "open"));
                    }
                    finally
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDelete(directory);
                    }
                })
            .TheTest
            .ShouldPass<ExtractionOutcome>((because, _, outcome) =>
            {
                because.ItsTrue($"the width table is not extracted as a table ({string.Join(",", outcome.Tables)})", outcome.Tables.SequenceEqual(new[] { "Doc" }));
                because.ItsTrue($"a fixed column extracts as a 3-wide vector ({outcome.Fixed})", outcome.Fixed == "Vector/vector/3");
                because.ItsTrue($"an open column stays open after its first write ({outcome.Open})", outcome.Open == "Vector/vector/");
                because.ItsTrue($"an unrecorded BLOB stays a byte array ({outcome.Raw})", outcome.Raw == "ByteArray/BLOB/");
                because.ItsTrue($"names match without regard to case, as SQLite's do ({outcome.OtherCase})", outcome.OtherCase == "Vector/vector/");
            })
            .SoBeHappy()
            .UnlessItFailed();
        }

        [UnitTest]
        public void LeaveBlobsAloneWithoutAWidthTable()
        {
            When.A<string>("extracts a BLOB from a database with no vector columns",
                () => TempDirectory(),
                directory =>
                {
                    try
                    {
                        SQLiteDatabase database = SQLiteDatabase.FromFile(new FileInfo(Path.Combine(directory, "plain.db")));
                        database.ExecuteSql("CREATE TABLE Doc (Id INTEGER PRIMARY KEY, Raw BLOB)");
                        return Describe(new SQLiteSchemaExtractor(database), "Doc", "Raw");
                    }
                    finally
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDelete(directory);
                    }
                })
            .TheTest
            .ShouldPass<string>((because, _, raw) =>
            {
                because.ItsTrue($"the BLOB is a byte array ({raw})", raw == "ByteArray/BLOB/");
            })
            .SoBeHappy()
            .UnlessItFailed();
        }

        private static string Describe(SQLiteSchemaExtractor extractor, string tableName, string columnName)
        {
            return $"{extractor.GetColumnDataType(tableName, columnName)}/{extractor.GetColumnDbDataType(tableName, columnName)}/{extractor.GetColumnMaxLength(tableName, columnName)}";
        }

        private static string TempDirectory()
        {
            string directory = Path.Combine(Path.GetTempPath(), "bam-sqvecx-" + Guid.NewGuid().ToString("N"));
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

        private sealed record ExtractionOutcome(string[] Tables, string Fixed, string Open, string Raw, string OtherCase);
    }
}
