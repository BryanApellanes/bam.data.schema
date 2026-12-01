using Bam.Data.Repositories;
using Bam.Test;

namespace Bam.Data.Schema.Tests
{
    /// <summary>
    /// bam.generators#43: POCO [Index] declarations are carried onto the table, rendered as attribute arguments, and refused
    /// at generation when they name something that isn't a column.
    /// </summary>
    [UnitTestMenu("Table indexes Should", Selector = "tis")]
    public class TableIndexShould : UnitTestMenuContainer
    {
        public TableIndexShould(Bam.DependencyInjection.ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void CarryClassAndPropertyIndexesOntoTheTable()
        {
            When.A<SchemaProvider>("creates a schema for a POCO with class-level, inherited and property-level indexes",
                () => new SchemaProvider(),
                provider =>
                {
                    DaoSchemaDefinitionCreateResult result = provider.CreateDaoSchemaDefinition(new[] { typeof(IndexedThing) }, "IndexSchema" + 8.RandomLetters());
                    Table table = (Table)result.DaoSchemaDefinition.GetTable("IndexedThing");
                    string[] arguments = table.Indexes.Select(i => new TableIndexModel(i).Arguments).ToArray();
                    return new IndexOutcome(arguments);
                })
                .TheTest
                .ShouldPass<IndexOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"three indexes were carried ({string.Join(" | ", outcome.Arguments)})", outcome.Arguments.Length == 3);
                    because.ItsTrue("a class-level index on an inherited property names its column", outcome.Arguments.Contains("\"Key\", Unique = true"));
                    because.ItsTrue("a two-column index keeps its order and named arguments",
                        outcome.Arguments.Contains("\"Owner\", \"When\", Name = \"ix_owner_when\", ColumnOrders = new[] { Bam.Data.SortOrder.Ascending, Bam.Data.SortOrder.Descending }, AccessMethod = \"btree\""));
                    because.ItsTrue("a property-level index indexes that property's column", outcome.Arguments.Contains("\"Label\""));
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void AcceptAnIndexOnAForeignKeyColumnThePocoDoesNotDeclare()
        {
            When.A<SchemaProvider>("creates a schema for a child POCO whose index names the foreign key column its parent's collection adds",
                () => new SchemaProvider(),
                provider =>
                {
                    DaoSchemaDefinitionCreateResult result = provider.CreateDaoSchemaDefinition(new[] { typeof(IndexedParent), typeof(IndexedChild) }, "FkIndexSchema" + 8.RandomLetters());
                    Table child = (Table)result.DaoSchemaDefinition.GetTable("IndexedChild");
                    return child.Indexes.Select(i => new TableIndexModel(i).Arguments).ToArray();
                })
                .TheTest
                .ShouldPass<string[]>((because, arguments) =>
                {
                    because.ItsTrue($"the index on the synthesized IndexedParentId column was carried ({string.Join(" | ", arguments)})",
                        arguments.Length == 1 && arguments[0] == "\"IndexedParentId\"");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void RefuseAnIndexNamingSomethingThatIsNotAColumn()
        {
            When.A<SchemaProvider>("creates a schema for a POCO whose class-level index names a property it doesn't have",
                () => new SchemaProvider(),
                provider =>
                {
                    try
                    {
                        provider.CreateDaoSchemaDefinition(new[] { typeof(MisindexedThing) }, "MisindexSchema" + 8.RandomLetters());
                        return "no exception";
                    }
                    catch (InvalidOperationException ex)
                    {
                        return ex.Message;
                    }
                })
                .TheTest
                .ShouldPass<string>((because, message) =>
                {
                    because.ItsTrue($"generation fails and names the missing column ({message})", message.Contains("Nope") && message.Contains("not a column"));
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void WriteEveryStringAsAnEscapedLiteral()
        {
            When.A<TableIndexModel>("renders an index whose name holds quotes, a backslash and control characters",
                () => new TableIndexModel(new TableIndex { ColumnNames = new[] { "A" }, Name = "a\"b\\c\nd\u0001e\u2028f" }),
                model => model.Arguments)
                .TheTest
                .ShouldPass<string>((because, arguments) =>
                {
                    because.ItsTrue($"the name is one escaped literal ({arguments})", arguments == "\"A\", Name = \"a\\\"b\\\\c\\nd\\u0001e\\u2028f\"");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        private sealed record IndexOutcome(string[] Arguments);
    }

    public abstract class KeyedThingBase
    {
        public string Key { get; set; } = null!;
    }

    [Index(nameof(Key), Unique = true)]
    [Index(nameof(Owner), nameof(When), Name = "ix_owner_when", ColumnOrders = new[] { SortOrder.Ascending, SortOrder.Descending }, AccessMethod = "btree")]
    public class IndexedThing : KeyedThingBase
    {
        public ulong Id { get; set; }

        public string Owner { get; set; } = null!;

        public DateTime When { get; set; }

        [Index]
        public string Label { get; set; } = null!;
    }

    public class IndexedParent
    {
        public ulong Id { get; set; }

        public string Name { get; set; } = null!;

        public virtual List<IndexedChild> Children { get; set; } = null!;
    }

    [Index("IndexedParentId")]
    public class IndexedChild
    {
        public ulong Id { get; set; }

        public string Note { get; set; } = null!;
    }

    [Index("Nope")]
    public class MisindexedThing
    {
        public ulong Id { get; set; }

        public string Name { get; set; } = null!;
    }
}
