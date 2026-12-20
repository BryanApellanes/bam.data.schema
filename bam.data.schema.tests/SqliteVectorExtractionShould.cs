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
        public void ExtractAWriterBuiltVectorDatabase()
        {
            When.A<string>("runs Extract(), the path bamdb takes, over a database whose vector columns the writer added",
                () => TempDirectory(),
                directory =>
                {
                    try
                    {
                        SQLiteDatabase database = SQLiteDatabase.FromFile(new FileInfo(Path.Combine(directory, "extract.db")));
                        database.ExecuteSql("CREATE TABLE [Doc] ([Id] INTEGER PRIMARY KEY)");
                        SQLiteSqlStringBuilder add = new SQLiteSqlStringBuilder();
                        add.WriteAddColumn("Doc", new VectorColumnAttribute(3) { Name = "Fixed" });
                        add.WriteAddColumn("Doc", new VectorColumnAttribute { Name = "Open" });
                        database.ExecuteSchemaScript(add, new SQLiteParameterBuilder());
                        DaoSchemaDefinition schema = new SQLiteSchemaExtractor(database).Extract();
                        string[] tables = schema.Tables.Select(table => table.Name).ToArray();
                        IColumn[] columns = schema.Tables.Where(table => table.Name == "Doc").SelectMany(table => table.Columns).ToArray();
                        return new ExtractOutcome(tables, Column(columns, "Fixed"), Column(columns, "Open"));
                    }
                    finally
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDelete(directory);
                    }
                })
            .TheTest
            .ShouldPass<ExtractOutcome>((because, _, outcome) =>
            {
                because.ItsTrue($"the schema holds Doc only, not the width table ({string.Join(",", outcome.Tables)})", outcome.Tables.SequenceEqual(new[] { "Doc" }));
                because.ItsTrue($"Fixed is a 3-wide vector ({outcome.Fixed})", outcome.Fixed == "Vector/3");
                because.ItsTrue($"Open is an open vector ({outcome.Open})", outcome.Open == "Vector/");
            })
            .SoBeHappy()
            .UnlessItFailed();
        }

        private static string Column(IColumn[] columns, string name)
        {
            IColumn? column = columns.FirstOrDefault(candidate => candidate.Name == name);
            return column == null ? "missing" : $"{column.DataType}/{column.MaxLength}";
        }

        [UnitTest]
        public void IgnoreAWidthRowWhoseColumnIsNoLongerABlob()
        {
            When.A<string>("extracts a table re-created with raw SQL after its vector columns were recorded, Open now TEXT",
                () => TempDirectory(),
                directory =>
                {
                    try
                    {
                        SQLiteDatabase database = SQLiteDatabase.FromFile(new FileInfo(Path.Combine(directory, "stale.db")));
                        database.ExecuteSql("CREATE TABLE Doc (Id INTEGER PRIMARY KEY)");
                        SQLiteSqlStringBuilder add = new SQLiteSqlStringBuilder();
                        add.WriteAddColumn("Doc", new VectorColumnAttribute(3) { Name = "Fixed" });
                        add.WriteAddColumn("Doc", new VectorColumnAttribute { Name = "Open" });
                        database.ExecuteSchemaScript(add, new SQLiteParameterBuilder());
                        // A raw DROP TABLE skips the writer's width cleanup, so both width rows outlive their columns.
                        database.ExecuteSql("DROP TABLE Doc");
                        database.ExecuteSql("CREATE TABLE Doc (Id INTEGER PRIMARY KEY, Fixed BLOB, Open TEXT)");
                        SQLiteSchemaExtractor extractor = new SQLiteSchemaExtractor(database);
                        return new StaleOutcome(Describe(extractor, "Doc", "Open"), Describe(extractor, "Doc", "Fixed"));
                    }
                    finally
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDelete(directory);
                    }
                })
            .TheTest
            .ShouldPass<StaleOutcome>((because, _, outcome) =>
            {
                because.ItsTrue($"a recorded column re-created as TEXT extracts as text ({outcome.Open})", outcome.Open == "String/TEXT/");
                because.ItsTrue($"one re-created as BLOB still matches its row; the writer is what keeps the table current ({outcome.Fixed})", outcome.Fixed == "Vector/vector/3");
            })
            .SoBeHappy()
            .UnlessItFailed();
        }

        [UnitTest]
        public void FoldOnlyAsciiCaseAsSqliteDoes()
        {
            When.A<string>("extracts a vector column \u00C4 next to a plain BLOB \u00E4, names SQLite keeps apart",
                () => TempDirectory(),
                directory =>
                {
                    try
                    {
                        SQLiteDatabase database = SQLiteDatabase.FromFile(new FileInfo(Path.Combine(directory, "fold.db")));
                        database.ExecuteSql("CREATE TABLE Doc (Id INTEGER PRIMARY KEY)");
                        SQLiteSqlStringBuilder add = new SQLiteSqlStringBuilder();
                        add.WriteAddColumn("Doc", new VectorColumnAttribute(3) { Name = "\u00C4" });
                        database.ExecuteSchemaScript(add, new SQLiteParameterBuilder());
                        database.ExecuteSql("ALTER TABLE Doc ADD COLUMN \"\u00E4\" BLOB");
                        SQLiteSchemaExtractor extractor = new SQLiteSchemaExtractor(database);
                        return new FoldOutcome(Describe(extractor, "Doc", "\u00C4"), Describe(extractor, "Doc", "\u00E4"));
                    }
                    finally
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDelete(directory);
                    }
                })
            .TheTest
            .ShouldPass<FoldOutcome>((because, _, outcome) =>
            {
                because.ItsTrue($"the recorded column is a vector ({outcome.Upper})", outcome.Upper == "Vector/vector/3");
                because.ItsTrue($"the other is still a byte array, not folded onto it ({outcome.Lower})", outcome.Lower == "ByteArray/BLOB/");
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

        private sealed record ExtractOutcome(string[] Tables, string Fixed, string Open);

        private sealed record FoldOutcome(string Upper, string Lower);

        private sealed record StaleOutcome(string Open, string Fixed);

        private sealed record ExtractionOutcome(string[] Tables, string Fixed, string Open, string Raw, string OtherCase);
    }
}
