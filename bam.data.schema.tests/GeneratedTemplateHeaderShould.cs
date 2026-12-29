using System.Reflection;
using System.Text;
using Bam.Data.Schema;
using Bam.DependencyInjection;
using Bam.Test;

namespace Bam.Data.Schema.Tests
{
    /// <summary>
    /// bam.data.schema#16: pins that <c>Collection.tmpl</c> and <c>ColumnsClass.tmpl</c> carry the same generated-code
    /// header block as the other generated DAO class templates so first-run regeneration recognizes their output directly.
    /// </summary>
    [UnitTestMenu("Generated Template Header Should", Selector = "gths")]
    public class GeneratedTemplateHeaderShould : UnitTestMenuContainer
    {
        private const string ExpectedHeader = "/*\n\tThis file was generated and should not be modified directly\n*/";

        public GeneratedTemplateHeaderShould(ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void StartCollectionAndColumnsTemplatesAndRenderedOutputWithGeneratedHeader()
        {
            When.A<Assembly>("loads the DAO templates and renders Collection and Columns output for a table",
                () => typeof(DaoGenerator).Assembly,
                assembly =>
                {
                    string classTemplate = ReadEmbeddedTemplate(assembly, "Class.tmpl");
                    string collectionTemplate = ReadEmbeddedTemplate(assembly, "Collection.tmpl");
                    string columnsTemplate = ReadEmbeddedTemplate(assembly, "ColumnsClass.tmpl");

                    Table table = new Table("Widget");
                    table.AddColumn("Id", DataTypes.ULong);
                    table.AddColumn("Name", DataTypes.String);
                    string renderedCollection = RenderCollectionPreview(collectionTemplate, "Sample.Data.Dao", table);
                    string renderedColumns = RenderColumnsPreview(columnsTemplate, "Sample.Data.Dao", table);

                    return new HeaderOutcome(
                        NormalizeNewlines(classTemplate),
                        NormalizeNewlines(collectionTemplate),
                        NormalizeNewlines(columnsTemplate),
                        NormalizeNewlines(renderedCollection),
                        NormalizeNewlines(renderedColumns));
                })
            .TheTest
            .ShouldPass<HeaderOutcome>((because, _, outcome) =>
            {
                because.ItsTrue("Class.tmpl starts with the canonical generated-code header",
                    outcome.ClassTemplate.StartsWith(ExpectedHeader + "\n", StringComparison.Ordinal));
                because.ItsTrue("Collection.tmpl starts with the same generated-code header",
                    outcome.CollectionTemplate.StartsWith(ExpectedHeader + "\n", StringComparison.Ordinal));
                because.ItsTrue("ColumnsClass.tmpl starts with the same generated-code header",
                    outcome.ColumnsTemplate.StartsWith(ExpectedHeader + "\n", StringComparison.Ordinal));
                because.ItsTrue("rendered Collection class starts with the generated-code header and declares WidgetCollection",
                    outcome.RenderedCollection.StartsWith(ExpectedHeader + "\n", StringComparison.Ordinal)
                    && outcome.RenderedCollection.Contains("public class WidgetCollection: DaoCollection<WidgetColumns, Widget>", StringComparison.Ordinal));
                because.ItsTrue("rendered Columns class starts with the generated-code header and declares WidgetColumns",
                    outcome.RenderedColumns.StartsWith(ExpectedHeader + "\n", StringComparison.Ordinal)
                    && outcome.RenderedColumns.Contains("public class WidgetColumns: QueryFilter<WidgetColumns>, IFilterToken", StringComparison.Ordinal));
            })
            .SoBeHappy()
            .UnlessItFailed();
        }

        private static string ReadEmbeddedTemplate(Assembly assembly, string fileName)
        {
            string? resourceName = assembly
                .GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith($".Schema.Templates.{fileName}", StringComparison.Ordinal));
            if (resourceName == null)
            {
                throw new InvalidOperationException($"Embedded template resource not found: {fileName}");
            }

            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                throw new InvalidOperationException($"Unable to open embedded template stream: {resourceName}");
            }

            using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        private static string RenderCollectionPreview(string template, string ns, Table table)
        {
            return template
                .Replace("@Namespace", ns, StringComparison.Ordinal)
                .Replace("@(Model.ClassName)", table.ClassName, StringComparison.Ordinal)
                .Replace("@Model.ClassName", table.ClassName, StringComparison.Ordinal);
        }

        private static string RenderColumnsPreview(string template, string ns, Table table)
        {
            string keyName = table.Key?.Name ?? "Id";
            return template
                .Replace("@Namespace", ns, StringComparison.Ordinal)
                .Replace("@(Model.ClassName)", table.ClassName, StringComparison.Ordinal)
                .Replace("@Model.ClassName", table.ClassName, StringComparison.Ordinal)
                .Replace("@(Model.Key.Name)", keyName, StringComparison.Ordinal);
        }

        private static string NormalizeNewlines(string value)
        {
            return value.Replace("\r\n", "\n", StringComparison.Ordinal);
        }

        private sealed record HeaderOutcome(
            string ClassTemplate,
            string CollectionTemplate,
            string ColumnsTemplate,
            string RenderedCollection,
            string RenderedColumns);
    }
}
