using System.Globalization;
using System.Text;

namespace AzureFoundry.DocAssistant.Core.Extraction;

public static class DocumentPrompt
{
    public static string Classification(IReadOnlyList<IDocumentDefinition> candidates)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You classify a document from its OCR text.");
        sb.AppendLine("Choose exactly one kind from the list below (use its code exactly):");
       
        foreach (var d in candidates)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"- {d.docClassification}: {d.Description}");
        }

        sb.AppendLine();
        sb.AppendLine("Reply with ONLY one JSON object, no other text, no code fences:");
        sb.AppendLine("{\"kind\": \"<code>\", \"score\": <number between 0 and 1 for how confident you are>}");
        sb.Append("If unsure, choose Other and give a low score.");
        return sb.ToString();
    }

    public static string Extraction(IDocumentDefinition def)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"You extract data from a document of kind \"{def.Name}\".");
        sb.AppendLine("Fill the JSON object below from the document image. The OCR text is given as a " +
                       "reference; if the image and the text disagree, trust the image.");
        sb.AppendLine("- Use exactly the keys below. Use null for anything missing or unreadable. Do not guess.");
        sb.AppendLine("- Dates are written yyyy-MM-dd. Numbers and money have no currency symbol, decimal point as separator.");
        sb.AppendLine();
        sb.AppendLine("Keys under \"fields\":");
        foreach (var f in def.Fields)
        {
            sb.AppendLine(FieldLine(f));
        }

        if (def.ItemsName is not null && def.ItemColumns.Count > 0)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"\"items\" holds one object for every row under \"{def.ItemsName}\". Keys for each row:");
            foreach (var k in def.ItemColumns)
            {
                sb.AppendLine(FieldLine(k));
            }
        }

        return sb.ToString();
    }

    private static string FieldLine(FieldSpec f) =>
        $"- {f.Key}: {f.Label}" + (string.IsNullOrWhiteSpace(f.Hint) ? "" : $". {f.Hint}");
}
