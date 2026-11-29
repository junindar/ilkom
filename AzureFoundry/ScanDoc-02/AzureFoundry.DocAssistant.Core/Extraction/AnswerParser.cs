using System.Globalization;
using System.Text.Json;

namespace AzureFoundry.DocAssistant.Core.Extraction;


public static class AnswerParser
{
    public static DocumentData ParseData(IDocumentDefinition def, string answer)
    {
        ArgumentNullException.ThrowIfNull(def);
        var root = OpenObject(answer);


        var fieldsObject = root.TryGetProperty("fields", out var f) && f.ValueKind == JsonValueKind.Object ? f : root;
        var data = new DocumentData();

        foreach (var spec in def.Fields)
        {
            data.Fields[spec.Key] = ValueNormalizer.Normalize(spec.Type, FindValue(fieldsObject, spec.Key));
        }

        if (def.ItemColumns.Count > 0 && FindProperty(root, "items") is { ValueKind: JsonValueKind.Array } list)
        {
            foreach (var element in list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object))
            {
                var row = new Dictionary<string, string?>();
                foreach (var column in def.ItemColumns)
                {
                    row[column.Key] = ValueNormalizer.Normalize(column.Type, FindValue(element, column.Key));
                }

                if (row.Values.Any(v => v is not null))
                {
                    data.Items.Add(row);
                }
            }
        }

        return data;
    }

    public static ClassificationResult ParseClassification(IReadOnlyList<IDocumentDefinition> candidates, string answer)
    {
        var root = OpenObject(answer);
        var code = FindValue(root, "kind");
        var rawScore = FindValue(root, "score");

        var docClassification = DocumentClassification.Other;
        var score = 0.0;

        if (code is not null &&
            Enum.TryParse<DocumentClassification>(code, ignoreCase: true, out var guessed) &&
            candidates.Any(p => p.docClassification == guessed))
        {
            docClassification = guessed;
            score = double.TryParse(rawScore, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? Math.Clamp(s, 0, 1) : 0;
        }

        return new ClassificationResult(docClassification, score);
    }

    private static JsonElement OpenObject(string answer)
    {
        var text = answer ?? "";
        var start = text.IndexOf('{', StringComparison.Ordinal);
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            throw new ExtractionException("The model's answer was not in JSON form. Try processing it again.");
        }

        try
        {
            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
            return doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            throw new ExtractionException("The model's answer could not be read as JSON. Try processing it again.", ex);
        }
    }

    private static JsonElement? FindProperty(JsonElement element, string name)
    {
        foreach (var p in element.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return p.Value;
            }
        }

        return null;
    }

    private static string? FindValue(JsonElement element, string name) => FindProperty(element, name) is { } v
        ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        }
        : null;
}
