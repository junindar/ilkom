namespace AzureFoundry.DocAssistant.Core.Extraction.Definitions;

public sealed class ReceiptDefinition(TimeProvider clock) : DocumentDefinitionBase
{
    public override DocumentClassification docClassification => DocumentClassification.Receipt;
    public override string Name => "Receipt";
    public override string Description =>
        "A receipt or sales slip from a shop, convenience store, restaurant, or gas station: " +
        "store name at the top, a list of items or menu items with prices, then the total paid.";

    public override IReadOnlyList<FieldSpec> Fields { get; } =
    [
        new("store_name", "Store name", FieldType.Text, Required: true),
        new("date", "Date", FieldType.Date, Required: true),
        new("currency", "Currency", FieldType.Text),
        new("subtotal", "Subtotal", FieldType.Money),
        new("tax", "Tax", FieldType.Money),
        new("total", "Total", FieldType.Money, Required: true),
    ];

    public override string? ItemsName => "Items";
    public override IReadOnlyList<FieldSpec> ItemColumns { get; } =
    [
        new("name", "Item", FieldType.Text, Required: true),
        new("quantity", "Quantity", FieldType.Number),
        new("unit_price", "Unit price", FieldType.Money),
        new("subtotal", "Subtotal", FieldType.Money),
    ];

    public override DocumentSummary Summarize(DocumentData data)
    {
        var store = data.Value("store_name");
        var total = ToDecimal(data.Value("total"));
        var title = store is null ? null : $"Receipt from {store}";
        return new DocumentSummary(title, ToDate(data.Value("date")), total, store);
    }

    protected override IEnumerable<ValidationFinding> ValidateSpecific(DocumentData data)
    {
        var date = ToDate(data.Value("date"));
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        if (date is not null && date.Value > today)
        {
            yield return new ValidationFinding("date", "The receipt date is in the future. Please check it again.");
        }

        foreach (var finding in ValidateArithmetic(data))
        {
            yield return finding;
        }
    }
}
