using System.Text;

namespace Bam.Data.Schema
{
    /// <summary>
    /// Renders a <see cref="TableIndex"/> as the argument list of a generated <c>[Bam.Data.Index(...)]</c> attribute, for
    /// example <c>"ActorHandle", "TimeUtc", Unique = true</c>. Every string is written as an escaped C# literal.
    /// </summary>
    public class TableIndexModel
    {
        /// <summary>
        /// Creates a model for the specified index.
        /// </summary>
        /// <param name="index">The index to render.</param>
        public TableIndexModel(TableIndex index)
        {
            ArgumentNullException.ThrowIfNull(index);
            Index = index;
        }

        /// <summary>
        /// The index being rendered.
        /// </summary>
        public TableIndex Index { get; }

        /// <summary>
        /// The attribute's argument list: the column names positionally, then any named arguments that differ from the
        /// attribute's defaults.
        /// </summary>
        public string Arguments
        {
            get
            {
                List<string> arguments = Index.ColumnNames.Select(Literal).ToList();
                if (Index.Name != null)
                {
                    arguments.Add("Name = " + Literal(Index.Name));
                }
                if (Index.Unique)
                {
                    arguments.Add("Unique = true");
                }
                if (Index.ColumnOrders != null)
                {
                    arguments.Add("ColumnOrders = new[] { " + string.Join(", ", Index.ColumnOrders.Select(o => "Bam.Data.SortOrder." + o)) + " }");
                }
                if (Index.AccessMethod != null)
                {
                    arguments.Add("AccessMethod = " + Literal(Index.AccessMethod));
                }
                if (Index.OperatorClass != null)
                {
                    arguments.Add("OperatorClass = " + Literal(Index.OperatorClass));
                }
                if (Index.StorageParameters != null)
                {
                    arguments.Add("StorageParameters = " + Literal(Index.StorageParameters));
                }
                return string.Join(", ", arguments);
            }
        }

        /// <summary>
        /// Writes a value as a regular C# string literal, escaping backslashes, quotes and control characters.
        /// </summary>
        /// <param name="value">The value to write.</param>
        public static string Literal(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            StringBuilder literal = new StringBuilder("\"");
            foreach (char c in value)
            {
                switch (c)
                {
                    case '\\': literal.Append("\\\\"); break;
                    case '"': literal.Append("\\\""); break;
                    case '\n': literal.Append("\\n"); break;
                    case '\r': literal.Append("\\r"); break;
                    case '\t': literal.Append("\\t"); break;
                    case '\0': literal.Append("\\0"); break;
                    default:
                        if (char.IsControl(c) || c == '\u2028' || c == '\u2029' || c == '\u0085')
                        {
                            literal.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            literal.Append(c);
                        }
                        break;
                }
            }
            return literal.Append('"').ToString();
        }
    }
}
