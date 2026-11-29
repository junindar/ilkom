namespace AzureFoundry.DocAssistant.Core.Extraction;

public static class DocumentDataExtensions
{
  
    public static DocumentData Normalized(this DocumentData data, IDocumentDefinition def)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(def);

        var result = new DocumentData();
        foreach (var spec in def.Fields)
        {
            data.Fields.TryGetValue(spec.Key, out var value);
            result.Fields[spec.Key] = ValueNormalizer.Normalize(spec.Type, value);
        }

        foreach (var row in data.Items)
        {
            var newRow = new Dictionary<string, string?>();
            foreach (var column in def.ItemColumns)
            {
                row.TryGetValue(column.Key, out var value);
                newRow[column.Key] = ValueNormalizer.Normalize(column.Type, value);
            }

            if (newRow.Values.Any(v => v is not null))
            {
                result.Items.Add(newRow);
            }
        }

        return result;
    }
}
