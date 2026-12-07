using Bam.Data.Repositories;
using Bam.Data.Schema;
using Bam.DependencyInjection;
using Bam.Test;

namespace Bam.Data.Schema.Tests
{
    /// <summary>
    /// bam.generators#44: a POCO string property's <see cref="TextColumnAttribute"/> reaches its schema column.
    /// </summary>
    [UnitTestMenu("Text column schema should", Selector = "tcs")]
    public class TextColumnSchemaShould : UnitTestMenuContainer
    {
        public TextColumnSchemaShould(ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void CarryTextColumnDeclarationsIntoTheSchema()
        {
            When.A<SchemaProvider>("creates a schema for a POCO with unbounded, bounded and default string properties",
                () => new SchemaProvider(),
                provider =>
                {
                    DaoSchemaDefinitionCreateResult result = provider.CreateDaoSchemaDefinition(new[] { typeof(TextThing) }, "TextSchema" + 8.RandomLetters());
                    Table table = (Table)result.DaoSchemaDefinition.GetTable("TextThing");
                    Column unbounded = (Column)table["StackTrace"];
                    Column bounded = (Column)table["Summary"];
                    Column plain = (Column)table["Name"];
                    return new TextOutcome(unbounded.DbDataType, unbounded.MaxLength, bounded.DbDataType, bounded.MaxLength, plain.DbDataType, plain.MaxLength,
                        $"[Bam.Data.Column(Name=\"{unbounded.Name}\", DbDataType=\"{unbounded.DbDataType}\", MaxLength=\"{unbounded.MaxLength}\", AllowNull={unbounded.AllowNull.ToString().ToLower()})]");
                })
                .TheTest
                .ShouldPass<TextOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"[TextColumn] gives an unbounded Text column ({outcome.UnboundedType}, '{outcome.UnboundedLength}')",
                        outcome.UnboundedType == "Text" && string.IsNullOrEmpty(outcome.UnboundedLength));
                    because.ItsTrue($"[TextColumn(MaxLength = 16000)] gives VarChar(16000) ({outcome.BoundedType}, {outcome.BoundedLength})",
                        outcome.BoundedType == "VarChar" && outcome.BoundedLength == "16000");
                    because.ItsTrue($"an unmarked string stays VarChar(4000) ({outcome.PlainType}, {outcome.PlainLength})",
                        outcome.PlainType == "VarChar" && outcome.PlainLength == "4000");
                    because.ItsTrue($"the generated column attribute carries the Text type ({outcome.UnboundedAttribute})",
                        outcome.UnboundedAttribute.Contains("DbDataType=\"Text\", MaxLength=\"\""));
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void RefuseATextColumnOnANonStringProperty()
        {
            When.A<SchemaProvider>("applies [TextColumn] to an int property",
                () => new SchemaProvider(),
                _ =>
                {
                    Column column = new Column("Count", DataTypes.Int);
                    try
                    {
                        SchemaProvider.ApplyTextColumn(typeof(MisplacedTextThing).GetProperty(nameof(MisplacedTextThing.Count))!, column);
                        return string.Empty;
                    }
                    catch (InvalidOperationException ex)
                    {
                        return ex.Message;
                    }
                })
                .TheTest
                .ShouldPass<string>((because, message) =>
                    because.ItsTrue($"it refuses, naming the property ({message})", message.Contains("MisplacedTextThing.Count")))
                .SoBeHappy()
                .UnlessItFailed();
        }

        private sealed class MisplacedTextThing
        {
            [TextColumn]
            public int Count { get; set; }
        }

        private sealed record TextOutcome(string UnboundedType, string UnboundedLength, string BoundedType, string BoundedLength, string PlainType, string PlainLength,
            string UnboundedAttribute);
    }

    public class TextThing
    {
        public ulong Id { get; set; }

        public string Name { get; set; } = null!;

        [TextColumn]
        public string? StackTrace { get; set; }

        [TextColumn(MaxLength = 16000)]
        public string? Summary { get; set; }
    }

}
