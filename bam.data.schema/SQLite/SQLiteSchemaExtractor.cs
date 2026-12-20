using Bam.Data.Schema;
using System.Data.SQLite;
using System.Data;

namespace Bam.Data.SQLite
{
    /// <summary>
    /// Extracts schema definitions from a SQLite database using PRAGMA and SQLITE_MASTER metadata.
    /// </summary>
    public class SQLiteSchemaExtractor : DaoSchemaExtractor
    {
        const string pragmaFormat = "PRAGMA TABLE_INFO('{0}')";
        
        /// <summary>
        /// Initializes a new instance of <see cref="SQLiteSchemaExtractor"/> for the specified database.
        /// </summary>
        /// <param name="database">The SQLite database to extract schema from.</param>
        public SQLiteSchemaExtractor(SQLiteDatabase database)
            : base()
        {
            Database = database;
            ConnectionString = database.ConnectionString!;
            _pragmaTables = new Dictionary<string, DataTable>();
        }

        /// <inheritdoc />
        public override DataTypes GetColumnDataType(string tableName, string columnName)
        {
            return TranslateDataType(GetColumnDbDataType(tableName, columnName));
        }

        /// <inheritdoc />
        /// <remarks>
        /// A BLOB column listed in <see cref="SQLiteVectorWidths.TableName"/> is a vector column (bam.data#6) and reports
        /// <c>vector</c>, so it extracts as <see cref="DataTypes.Vector"/> rather than a byte array.
        /// </remarks>
        public override string GetColumnDbDataType(string tableName, string columnName)
        {
            if (IsRecordedVector(tableName, columnName))
            {
                return "vector";
            }
            return GetDeclaredType(tableName, columnName) ?? "text";
        }

        /// <summary>
        /// The column's declared type from <c>PRAGMA table_info</c>, or null when the table has no such column. Names match
        /// without regard to ASCII case, as SQLite's do.
        /// </summary>
        private string? GetDeclaredType(string tableName, string columnName)
        {
            DataTable pragmaTable = GetPragmaTable(tableName);
            foreach (DataRow row in pragmaTable.Rows)
            {
                string rowName = (string)row["name"];
                if (rowName.Equals(columnName, StringComparison.OrdinalIgnoreCase))
                {
                    return (string)row["type"];
                }
            }
            return null;
        }

        /// <summary>
        /// True when the column is listed in <see cref="SQLiteVectorWidths.TableName"/> and is still declared <c>BLOB</c>, as
        /// the schema writer declares every vector column. A row the width table kept after a raw <c>DROP TABLE</c>, a
        /// rename or a re-created column of another type doesn't turn a column into a vector.
        /// </summary>
        private bool IsRecordedVector(string tableName, string columnName)
        {
            return GetVectorWidths().ContainsKey(new VectorColumnKey(tableName, columnName))
                && string.Equals(GetDeclaredType(tableName, columnName), "BLOB", StringComparison.OrdinalIgnoreCase);
        }

        /// <inheritdoc />
        /// <remarks>
        /// A vector column reports its recorded width, or an empty string for an open width that maps back to a
        /// parameterless <c>[VectorColumn]</c>. SQLite has no other declared lengths.
        /// </remarks>
        public override string GetColumnMaxLength(string tableName, string columnName)
        {
            if (IsRecordedVector(tableName, columnName) && GetVectorWidths()[new VectorColumnKey(tableName, columnName)] is int dimensions)
            {
                return dimensions.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            return string.Empty;
        }

        /// <inheritdoc />
        public override string[] GetColumnNames(string tableName)
        {
            DataTable pragmaTable = GetPragmaTable(tableName);
            List<string> columnNames = new List<string>();
            foreach(DataRow row in pragmaTable.Rows)
            {
                columnNames.Add(row["name"].ToString()!);
            }
            return columnNames.ToArray();
        }

        /// <inheritdoc />
        public override bool GetColumnNullable(string tableName, string columnName)
        {
            DataTable pragmaTable = GetPragmaTable(tableName);
            foreach(DataRow row in pragmaTable.Rows)
            {
                if (((string)row["name"]).Equals(columnName))
                {
                    return (long)row["notnull"] == 0;
                }
            }
            return true;
        }

        /// <inheritdoc />
        public override ForeignKeyColumn[] GetForeignKeyColumns()
        {
            string sql = @"SELECT sql 
	FROM(
		SELECT sql sql, type type, tbl_name tbl_name, name name from SQLITE_MASTER union all
		SELECT sql, type, tbl_name, name from SQLITE_TEMP_MASTER
	)
WHERE type != 'meta'
	AND sql NOTNULL
	AND name NOT LIKE 'sqlite_%'
ORDER BY SUBSTR(type, 2, 1), name";
            List<ForeignKeyColumn> results = new List<ForeignKeyColumn>();
            Database.QuerySingleColumn<string>(sql).Each(createStatement =>
            {
                string foreignKey = "FOREIGN KEY";
                string createTableStatement = createStatement.ReadUntil('(', out string columnDefinitions);
                string tableName = createTableStatement.DelimitSplit("[", "]")[1];
                columnDefinitions.DelimitSplit(",").Each(columnDefinition =>
                {
                    if(columnDefinition.StartsWith(foreignKey))
                    {
                        string[] segments = columnDefinition.TruncateFront(foreignKey.Length).DelimitSplit("(", ")", " ", "[", "]", "REFERENCES");
                        string columnName = segments[0];
                        string referencedTable = segments[1];
                        string referencedColumn = segments[2];
                        ForeignKeyColumn fk = new ForeignKeyColumn();
                        fk.TableName = tableName;
                        fk.ReferenceName = $"FK_{tableName}_{referencedTable}".RandomLetters(4);
                        fk.Name = columnName;
                        fk.ReferencedKey = referencedColumn;
                        fk.ReferencedTable = referencedTable;
                        results.Add(fk);
                    }
                });
            });
            return results.ToArray();
        }

        /// <inheritdoc />
        public override string GetKeyColumnName(string tableName)
        {
            DataTable pragmaTable = GetPragmaTable(tableName);
            foreach (DataRow row in pragmaTable.Rows)
            {
                if((long)row["pk"] == 1)
                {
                    return (string)row["name"];
                }
            }
            return string.Empty;
        }

        /// <inheritdoc />
        public override string GetSchemaName()
        {
            return Database.ConnectionName!;
        }

        /// <inheritdoc />
        public override string[] GetTableNames()
        {
            string sql = $"SELECT Name from SQLITE_MASTER where Type = 'table' and Name <> 'sqlite_sequence' and Name <> '{SQLiteVectorWidths.TableName}'";
            return Database.QuerySingleColumn<string>(sql).ToArray();
        }

        protected override void SetConnectionName(string connectionString)
        {
            SQLiteConnectionStringBuilder conn = new SQLiteConnectionStringBuilder(connectionString);
            Database.ConnectionName = Path.GetFileNameWithoutExtension(conn["Data Source"]!.ToString()!);
        }

        protected internal DataTypes TranslateDataType(string sqlDataType)
        {
            string dataType = sqlDataType.ToLowerInvariant();
            switch (dataType)
            {
                case "integer":
                case "int":
                case "smallint":
                case "mediumint":
                    return DataTypes.Int;
                case "text":
                    return DataTypes.String;
                case "blob":
                    return DataTypes.ByteArray;
                case "real":
                    return DataTypes.Decimal;
                case "bigint":
                    return DataTypes.ULong;
                case "datetime":
                    return DataTypes.DateTime;
                case "varchar":
                    return DataTypes.String;
                case "vector":
                    return DataTypes.Vector;
                default:
                    return DataTypes.String;
            }
        }

        Dictionary<VectorColumnKey, int?>? _vectorWidths;

        /// <summary>
        /// The vector columns recorded in <see cref="SQLiteVectorWidths.TableName"/>, with their declared widths: null for an
        /// open width, even once a first write has fixed its width in this database, so it regenerates as an open
        /// column. Empty when the database has no vector columns.
        /// </summary>
        private Dictionary<VectorColumnKey, int?> GetVectorWidths()
        {
            if (_vectorWidths == null)
            {
                // SQLite matches table and column names without regard to ASCII case, so the lookup does too.
                Dictionary<VectorColumnKey, int?> widths = new Dictionary<VectorColumnKey, int?>(VectorColumnKeyComparer.Instance);
                DataTable exists = Database.GetDataTable($"SELECT name FROM sqlite_master WHERE type = 'table' AND name = '{SQLiteVectorWidths.TableName}'");
                if (exists.Rows.Count > 0)
                {
                    DataTable rows = Database.GetDataTable($"SELECT TableName, ColumnName, Dimensions, IsOpenWidth FROM {SQLiteVectorWidths.TableName}");
                    foreach (DataRow row in rows.Rows)
                    {
                        bool openWidth = Convert.ToInt64(row["IsOpenWidth"], System.Globalization.CultureInfo.InvariantCulture) == 1;
                        int? dimensions = openWidth || row["Dimensions"] == DBNull.Value ? null : Convert.ToInt32(row["Dimensions"], System.Globalization.CultureInfo.InvariantCulture);
                        widths[new VectorColumnKey((string)row["TableName"], (string)row["ColumnName"])] = dimensions;
                    }
                }
                _vectorWidths = widths;
            }
            return _vectorWidths;
        }

        private readonly record struct VectorColumnKey(string TableName, string ColumnName);

        private sealed class VectorColumnKeyComparer : IEqualityComparer<VectorColumnKey>
        {
            public static readonly VectorColumnKeyComparer Instance = new VectorColumnKeyComparer();

            public bool Equals(VectorColumnKey x, VectorColumnKey y) =>
                StringComparer.OrdinalIgnoreCase.Equals(x.TableName, y.TableName) && StringComparer.OrdinalIgnoreCase.Equals(x.ColumnName, y.ColumnName);

            public int GetHashCode(VectorColumnKey key) =>
                HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(key.TableName), StringComparer.OrdinalIgnoreCase.GetHashCode(key.ColumnName));
        }

        Dictionary<string, DataTable> _pragmaTables;
        private DataTable GetPragmaTable(string tableName)
        {
            if (!_pragmaTables.ContainsKey(tableName))
            {
                _pragmaTables.Add(tableName, Database.GetDataTable(pragmaFormat.Format(tableName)));
            }
            return _pragmaTables[tableName];            
        }
    }
}
