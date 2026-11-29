namespace AzureFoundry.DocAssistant.Core.Extraction;

public sealed class DocumentData
{
    public Dictionary<string, string?> Fields { get; init; } = [];
    public List<Dictionary<string, string?>> Items { get; init; } = [];

    public DocumentData Clone() => new()
    {
        Fields = new Dictionary<string, string?>(Fields),
        Items = [.. Items.Select(row => new Dictionary<string, string?>(row))],
    };

    public string? Value(string key) =>
        Fields.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    public bool EqualsData(DocumentData? other)
    {
        if (other is null || Items.Count != other.Items.Count)
        {
            return false;
        }

        return FieldsEqual(Fields, other.Fields) && Items.Zip(other.Items).All(p => FieldsEqual(p.First, p.Second));
    }
    private static bool FieldsEqual(Dictionary<string, string?> a, Dictionary<string, string?> b)
    {
        foreach (var key in a.Keys.Union(b.Keys))
        {
            a.TryGetValue(key, out var x);
            b.TryGetValue(key, out var y);
            if (string.IsNullOrWhiteSpace(x) != string.IsNullOrWhiteSpace(y) ||
                (!string.IsNullOrWhiteSpace(x) && x != y))
            {
                return false;
            }
        }

        return true;
    }
}
