namespace AzureFoundry.DocAssistant.Core.Extraction;

public abstract class DocumentDefinitionBase : IDocumentDefinition
{
    private const decimal _tolerance = 0.01m;

    public abstract DocumentClassification docClassification { get; }
    public abstract string Name { get; }
    public abstract string Description { get; }
    public virtual bool Sensitive => false;
    public virtual int SchemaVersion => 1;
    public abstract IReadOnlyList<FieldSpec> Fields { get; }
    public virtual string? ItemsName => null;
    public virtual IReadOnlyList<FieldSpec> ItemColumns => [];
    public abstract DocumentSummary Summarize(DocumentData data);

    public IReadOnlyList<ValidationFinding> Validate(DocumentData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var findings = new List<ValidationFinding>();

        foreach (var spec in Fields)
        {
            CheckValue(spec, data.Value(spec.Key), spec.Key, findings);
        }

        for (var i = 0; i < data.Items.Count; i++)
        {
            var row = data.Items[i];
            var hasContent = row.Values.Any(v => !string.IsNullOrWhiteSpace(v));
            foreach (var spec in ItemColumns)
            {
                row.TryGetValue(spec.Key, out var value);
                var key = ValidationFinding.ItemKey(i + 1, spec.Key);
                CheckValue(spec with { Required = spec.Required && hasContent },
                    string.IsNullOrWhiteSpace(value) ? null : value, key, findings);
            }
        }

       
        findings.AddRange(ValidateSpecific(data));
        return findings;
    }

    protected virtual IEnumerable<ValidationFinding> ValidateSpecific(DocumentData data) => [];

    protected static decimal? ToDecimal(string? value) => ValueNormalizer.TryParseNumber(value, out var d) ? d : null;

    protected static DateOnly? ToDate(string? value) => ValueNormalizer.TryParseDate(value, out var t) ? t : null;

    protected static bool AreEqual(decimal a, decimal b) => Math.Abs(a - b) <= _tolerance;
 
    protected static IEnumerable<ValidationFinding> ValidateArithmetic(DocumentData data)
    {
        var lineSubtotalSum = 0m;
        var rowsWithSubtotal = 0;

        for (var i = 0; i < data.Items.Count; i++)
        {
            var row = data.Items[i];
            var quantity = ToDecimal(GetValue(row, "quantity"));
            var unitPrice = ToDecimal(GetValue(row, "unit_price"));
            var subtotal = ToDecimal(GetValue(row, "subtotal"));

            if (subtotal is not null)
            {
                lineSubtotalSum += subtotal.Value;
                rowsWithSubtotal++;
            }

            if (quantity is not null && unitPrice is not null && subtotal is not null &&
                !AreEqual(quantity.Value * unitPrice.Value, subtotal.Value))
            {
                yield return new ValidationFinding(
                    ValidationFinding.ItemKey(i + 1, "subtotal"),
                    $"Row {i + 1}: quantity x unit price ({ValueNormalizer.FormatDisplay(quantity.Value * unitPrice.Value)}) " +
                    $"does not match the line subtotal ({ValueNormalizer.FormatDisplay(subtotal.Value)}).");
            }
        }

        var documentSubtotal = ToDecimal(data.Value("subtotal"));
        var tax = ToDecimal(data.Value("tax"));
        var total = ToDecimal(data.Value("total"));

        if (documentSubtotal is not null && rowsWithSubtotal > 0 && rowsWithSubtotal == data.Items.Count &&
            !AreEqual(lineSubtotalSum, documentSubtotal.Value))
        {
            yield return new ValidationFinding(
                "subtotal",
                $"The sum of the line subtotals ({ValueNormalizer.FormatDisplay(lineSubtotalSum)}) " +
                $"does not match the subtotal ({ValueNormalizer.FormatDisplay(documentSubtotal.Value)}).");
        }

        if (documentSubtotal is not null && tax is not null && total is not null &&
            !AreEqual(documentSubtotal.Value + tax.Value, total.Value))
        {
            yield return new ValidationFinding(
                "total",
                $"Subtotal plus tax ({ValueNormalizer.FormatDisplay(documentSubtotal.Value + tax.Value)}) " +
                $"does not match the total ({ValueNormalizer.FormatDisplay(total.Value)}).");
        }
    }

    protected static string? GetValue(Dictionary<string, string?> row, string key) =>
        row.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    protected static string CurrencyPrefix(string? currency) =>
        string.IsNullOrWhiteSpace(currency) || currency.Equals("IDR", StringComparison.OrdinalIgnoreCase)
            ? "Rp" : currency.Trim().ToUpperInvariant();

    private static void CheckValue(FieldSpec spec, string? value, string key, List<ValidationFinding> findings)
    {
        if (value is null)
        {
            if (spec.Required)
            {
                findings.Add(new ValidationFinding(key, $"{spec.Label} is required."));
            }

            return;
        }

        switch (spec.Type)
        {
            case FieldType.Date when !ValueNormalizer.TryParseDate(value, out _):
                findings.Add(new ValidationFinding(key,
                    $"{spec.Label}: date format not recognized. Use year-month-day, e.g. 2026-10-09."));
                break;

            case FieldType.Number or FieldType.Money when !ValueNormalizer.TryParseNumber(value, out _):
                findings.Add(new ValidationFinding(key, $"{spec.Label} must be a number."));
                break;
        }
    }
}
