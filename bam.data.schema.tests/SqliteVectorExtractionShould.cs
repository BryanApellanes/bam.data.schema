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
                        database.ExecuteSql("CREATE TABLE Doc (Id INTEGER PRIMARY KEY, Fixed BLOB, Open BLOB, Raw BLOB)");
                        database.ExecuteSql($"CREATE TABLE {SQLiteVectorWidths.TableName} (TableName TEXT NOT NULL, ColumnName TEXT NOT NULL, Dimensions INTEGER NULL, IsOpenWidth INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (TableName, ColumnName))");
                        database.ExecuteSql($"INSERT INTO {SQLiteVectorWidths.TableName} VALUES ('Doc', 'Fixed', 3, 0), ('Doc', 'Open', 3, 1)");
                        SQLiteSchemaExtractor extractor = new SQLiteSchemaExtractor(database);
                        return new ExtractionOutcome(
                            extractor.GetTableNames(),
                            Describe(extractor, "Fixed"),
                            Describe(extractor, "Open"),
                            Describe(extractor, "Raw"));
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
                        return Describe(new SQLiteSchemaExtractor(database), "Raw");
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

        private static string Describe(SQLiteSchemaExtractor extractor, string columnName)
        {
            return $"{extractor.GetColumnDataType("Doc", columnName)}/{extractor.GetColumnDbDataType("Doc", columnName)}/{extractor.GetColumnMaxLength("Doc", columnName)}";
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

        private sealed record ExtractionOutcome(string[] Tables, string Fixed, string Open, string Raw);
    }
}
