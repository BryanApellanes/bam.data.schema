/*
	Copyright © Bryan Apellanes 2015  
*/
using System.Reflection;
using Bam.Data.Schema;

namespace Bam.Data.Repositories
{
    /// <summary>
    /// Class that provides database schema like relationships
    /// for CLR types.  This class should not be instantiated
    /// directly, instead see <see cref="Bam.Data.Schema.SchemaProvider"/>
    /// </summary>
    public class TypeSchema : ITypeSchema
	{
        /// <summary>
        /// Initializes a new empty instance of <see cref="TypeSchema"/>.
        /// </summary>
        public TypeSchema() { }

        /// <summary>
        /// Gets or sets the set of warnings generated during schema creation.
        /// </summary>
        public HashSet<ITypeSchemaWarning> Warnings { get; set; } = null!;

		/// <summary>
		/// Gets or sets the set of CLR types that map to database tables.
		/// </summary>
		public HashSet<Type> Tables { get; set; } = null!;

		/// <summary>
		/// Gets or sets the set of foreign key relationships between types.
		/// </summary>
		public HashSet<ITypeFk> ForeignKeys { get; set; } = null!;

		/// <summary>
		/// Gets or sets the set of many-to-many cross-reference relationships between types.
		/// </summary>
		public HashSet<ITypeXref> Xrefs { get; set; } = null!;

		/// <summary>
		/// Gets or sets how to treat properties whose type is not explicitly supported.
		/// </summary>
		public DefaultDataTypeBehaviors DefaultDataTypeBehavior { get; set; }

        /// <summary>
        /// Returns a string representation of this type schema, including sorted tables, foreign key hashes, cross-reference
        /// hashes, and each table type's attributes (<see cref="ToAttributeInfoString(Type)"/>), so a change that only adds
        /// or edits an attribute, such as an <c>[Index]</c>, changes <see cref="Hash"/> and regenerates the DAO
        /// (bam.data.repositories#40).
        /// </summary>
        /// <returns>A multi-line string representing the schema structure.</returns>
        public override string ToString()
        {
            List<Type> sortedTables = Tables.ToList();
            sortedTables.Sort((t1, t2) => (t1.FullName ?? string.Empty).CompareTo(t2.FullName));
            List<ITypeFk> sortedForeignKeys = ForeignKeys.ToList();
            sortedForeignKeys.Sort((f1, f2) => f1.Hash.CompareTo(f2.Hash));
            List<ITypeXref> sortedXrefs = Xrefs.ToList();
            sortedXrefs.Sort((x1, x2) => x1.Hash.CompareTo(x2.Hash));
            string tables = sortedTables.ToInfoString();
            string tablesInfo = Tables.ToInfoHash();
            string foreignKeyHashes = string.Join("\r\n\t", sortedForeignKeys.Select(fk => fk.Hash).ToArray());
            string xrefHashes = string.Join("\r\n\t", sortedXrefs.Select(x => x.Hash).ToArray());
            string attributes = string.Join("\r\n", sortedTables.Select(table => $"{table.FullName}\r\n{ToAttributeInfoString(table)}"));
            return $"{tables}\r\n{tablesInfo}\r\nFKHashes:\r\n\t{foreignKeyHashes}\r\nXrefHashes:\r\n\t{xrefHashes}\r\nAttributes:\r\n{attributes}";
        }

        /// <summary>
        /// Renders the attributes declared on a type and on each of its public properties, with their arguments, in a
        /// stable order: the type's own attributes first, then each property's by property name, each list sorted. The
        /// type's name is not included, so two types with the same attributes render the same. Every attribute counts,
        /// not only bam.data's: a nullability or column change shows up whichever attribute carries it, and a needless
        /// regeneration costs one compile.
        /// </summary>
        /// <param name="type">The type to render.</param>
        /// <returns>The rendered attributes.</returns>
        public static string ToAttributeInfoString(Type type)
        {
            List<string> lines = new List<string> { $"\t{RenderAttributes(type.GetCustomAttributesData())}" };
            List<PropertyInfo> properties = type.GetProperties().ToList();
            properties.Sort((p1, p2) => string.CompareOrdinal(p1.Name, p2.Name));
            foreach (PropertyInfo property in properties)
            {
                lines.Add($"\t{property.Name}: {RenderAttributes(property.GetCustomAttributesData())}");
            }

            return string.Join("\r\n", lines);
        }

        private static string RenderAttributes(IEnumerable<CustomAttributeData> attributes)
        {
            List<string> rendered = attributes.Select(attribute => attribute.ToString()).ToList();
            rendered.Sort(string.CompareOrdinal);
            return string.Join(" ", rendered);
        }
        
        /// <summary>
        /// The sha1 of this TypeSchema.
        /// </summary>
        public string Hash => ToString().Sha1();

        string _name = null!;
        /// <summary>
        /// Gets or sets the name of this TypeSchema. Defaults to the <see cref="Hash"/> value if not explicitly set.
        /// </summary>
        public string Name
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_name))
                {
                    _name = Hash;
                }
                return _name;
            }
            set => _name = value;
        }
	}
}
