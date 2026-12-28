using System.Collections;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;
using Credible.Transforms.Resources;

namespace Credible.Transforms.Handlers;

/// <summary>
/// Sets the value of the elements, attributes or text nodes selected by an XPath expression, e.g.
/// <c>/configuration/appSettings/add[@key='Db']/@value</c>. The rest of the document, including its whitespace,
/// comments and XML declaration, is kept as it is.
/// </summary>
public class XmlTransformHandler : TransformHandler<XmlTransformOptions>
{
    public override Task<string> ExecuteAsync(
        string input,
        XmlTransformOptions? options,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrEmpty(options?.Path))
        {
            return Task.FromResult(input);
        }

        var document = XDocument.Parse(input, LoadOptions.PreserveWhitespace);

        if (document.XPathEvaluate(options.Path) is not IEnumerable result)
        {
            throw new InvalidOperationException(
                string.Format(CultureInfo.CurrentCulture, TransformErrorTexts.PathWithoutNodes, options.Path)
            );
        }

        var nodes = result.Cast<XObject>().ToList();

        if (nodes.Count == 0)
        {
            if (options.IgnoreInvalidPath)
            {
                return Task.FromResult(input);
            }

            throw new InvalidOperationException(
                string.Format(CultureInfo.CurrentCulture, TransformErrorTexts.PathInvalid, options.Path)
            );
        }

        var value = options.Value ?? string.Empty;

        foreach (var node in nodes)
        {
            switch (node)
            {
                case XElement element:
                    element.Value = value;
                    break;
                case XAttribute attribute:
                    attribute.Value = value;
                    break;
                case XText text:
                    text.Value = value;
                    break;
                default:
                    throw new InvalidOperationException(
                        string.Format(
                            CultureInfo.CurrentCulture,
                            TransformErrorTexts.NodeNotSettable,
                            options.Path,
                            node.NodeType
                        )
                    );
            }
        }

        var output = Serialize(document);

        // the parser turns CRLF into LF
        if (input.Contains("\r\n", StringComparison.Ordinal))
        {
            output = output.Replace("\n", "\r\n", StringComparison.Ordinal);
        }

        return Task.FromResult(output);
    }

    private static string Serialize(XDocument document)
    {
        // no formatting and no newline conversion, so the whitespace of the input is kept
        var settings = new XmlWriterSettings
        {
            OmitXmlDeclaration = true,
            Indent = false,
            NewLineHandling = NewLineHandling.None,
        };
        var content = new StringBuilder();
        using (var writer = XmlWriter.Create(content, settings))
        {
            document.Save(writer);
        }

        // the declaration is written as it was: the writer would write the encoding of the StringBuilder (UTF-16)
        return document.Declaration + content.ToString();
    }
}

public class XmlTransformOptions
{
    /// <summary>
    /// Don't fail if <see cref="Path"/> selects nothing, leave the input as it is.
    /// </summary>
    public bool IgnoreInvalidPath { get; set; }

    /// <summary>
    /// An XPath expression that selects the elements, attributes or text nodes to set. Every selected node is set.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    /// The new value. It's escaped as needed, so it can't add elements.
    /// </summary>
    public string? Value { get; set; }
}
