using Bam.Data.Repositories;
using Bam.Test;

namespace Bam.Data.Schema.Tests
{
    /// <summary>
    /// bam.data.repositories#40: <see cref="TypeSchema.Hash"/> decides whether a cached DAO assembly is reused, so an
    /// attribute added to a POCO in place, such as an <c>[Index]</c>, has to change it.
    /// </summary>
    [UnitTestMenu("TypeSchema hash Should", Selector = "tsh")]
    public class TypeSchemaHashShould : UnitTestMenuContainer
    {
        public TypeSchemaHashShould(Bam.DependencyInjection.ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void RenderAnAttributeAddedToAProperty()
        {
            When.A<TypeSchemaHashShould>("renders the attributes of a type, its twin, and the same shape with an [Index] added",
                () => this,
                _ => new RenderOutcome(
                    TypeSchema.ToAttributeInfoString(typeof(HashPlain.HashedThing)),
                    TypeSchema.ToAttributeInfoString(typeof(HashPlainTwin.HashedThing)),
                    TypeSchema.ToAttributeInfoString(typeof(HashIndexed.HashedThing))))
                .TheTest
                .ShouldPass<RenderOutcome>((because, outcome) =>
                {
                    because.ItsTrue("two types with the same attributes render the same, whatever their names", outcome.Plain == outcome.Twin);
                    because.ItsTrue($"the [Index] changes the rendering ({outcome.Indexed})", outcome.Plain != outcome.Indexed && outcome.Indexed.Contains("IndexAttribute", StringComparison.Ordinal));
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void CarryTheAttributesIntoAStableHash()
        {
            When.A<SchemaProvider>("creates the type schema of the indexed type twice",
                () => new SchemaProvider(),
                provider =>
                {
                    TypeSchema first = provider.CreateTypeSchema(new[] { typeof(HashIndexed.HashedThing) }, "HashSchema");
                    TypeSchema second = new SchemaProvider().CreateTypeSchema(new[] { typeof(HashIndexed.HashedThing) }, "HashSchema");
                    return new HashOutcome(first.Hash, second.Hash, first.ToString().Contains(TypeSchema.ToAttributeInfoString(typeof(HashIndexed.HashedThing)), StringComparison.Ordinal));
                })
                .TheTest
                .ShouldPass<HashOutcome>((because, outcome) =>
                {
                    because.ItsTrue("the schema string carries the type's attributes", outcome.CarriesAttributes);
                    because.ItsTrue($"and hashes the same every time ({outcome.First}, {outcome.Second})", outcome.First == outcome.Second);
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        private sealed record RenderOutcome(string Plain, string Twin, string Indexed);

        private sealed record HashOutcome(string First, string Second, bool CarriesAttributes);
    }
}

namespace Bam.Data.Schema.Tests.HashPlain
{
    public class HashedThing
    {
        public ulong Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}

namespace Bam.Data.Schema.Tests.HashPlainTwin
{
    public class HashedThing
    {
        public ulong Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}

namespace Bam.Data.Schema.Tests.HashIndexed
{
    public class HashedThing
    {
        public ulong Id { get; set; }

        [Index]
        public string Name { get; set; } = string.Empty;
    }
}
