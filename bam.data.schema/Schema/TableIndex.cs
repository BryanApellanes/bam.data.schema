namespace Bam.Data.Schema
{
    /// <summary>
    /// An index declared on a table, carried from a POCO's <see cref="IndexAttribute"/> to the generated DAO, where it is
    /// written back as an <see cref="IndexAttribute"/> so <c>SchemaWriter.WriteCreateIndexes</c> creates it. Column names are
    /// the table's column names, not the POCO's property names.
    /// </summary>
    public class TableIndex
    {
        /// <summary>
        /// The index name, or null for the default <c>ix_{table}_{columns}</c>.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Whether the index is unique.
        /// </summary>
        public bool Unique { get; set; }

        /// <summary>
        /// The indexed columns, in order, by column name.
        /// </summary>
        public string[] ColumnNames { get; set; } = Array.Empty<string>();

        /// <summary>
        /// One sort order per column, or null when none was declared.
        /// </summary>
        public SortOrder[]? ColumnOrders { get; set; }

        /// <summary>
        /// The provider access method (for example <c>gin</c> on Postgres), or null.
        /// </summary>
        public string? AccessMethod { get; set; }

        /// <summary>
        /// The provider operator class, or null.
        /// </summary>
        public string? OperatorClass { get; set; }

        /// <summary>
        /// The provider storage parameters, or null.
        /// </summary>
        public string? StorageParameters { get; set; }

        /// <summary>
        /// Builds a table index from an <see cref="IndexAttribute"/> whose columns have already been resolved to column names.
        /// A property-level attribute's <see cref="IndexAttribute.Order"/> becomes the single column's order.
        /// </summary>
        /// <param name="attribute">The attribute declared on the POCO.</param>
        /// <param name="columnNames">The indexed column names, in order.</param>
        /// <param name="propertyLevel">True when the attribute was declared on a property rather than the class.</param>
        public static TableIndex FromAttribute(IndexAttribute attribute, string[] columnNames, bool propertyLevel)
        {
            ArgumentNullException.ThrowIfNull(attribute);
            ArgumentNullException.ThrowIfNull(columnNames);
            SortOrder[]? orders = propertyLevel
                ? (attribute.Order == SortOrder.Unspecified ? null : new[] { attribute.Order })
                : attribute.ColumnOrders;
            return new TableIndex
            {
                Name = attribute.Name,
                Unique = attribute.Unique,
                ColumnNames = columnNames,
                ColumnOrders = orders,
                AccessMethod = attribute.AccessMethod,
                OperatorClass = attribute.OperatorClass,
                StorageParameters = attribute.StorageParameters
            };
        }
    }
}
