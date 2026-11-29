namespace AzureFoundry.DocAssistant.Core.Extraction.Definitions;

public sealed class InvoiceDefinition : DocumentDefinitionBase
{
    public override DocumentClassification docClassification => DocumentClassification.Invoice;

    public override string Name => "Invoice";

    public override string Description =>
        "An invoice or bill from a supplier to a customer: has an invoice number, invoice date, " +
        "due date or payment terms, a breakdown of goods or services, and a total amount due.";

    public override IReadOnlyList<FieldSpec> Fields { get; } =
    [
        new("supplier", "Supplier", FieldType.Text, Required: true, Hint: "The company issuing the invoice"),
        new("invoice_number", "Invoice number", FieldType.Text, Required: true),
        new("invoice_date", "Invoice date", FieldType.Date, Required: true),
        new("due_date", "Due date", FieldType.Date, Hint: "Payment deadline"),
        new("payment_terms", "Payment terms", FieldType.Text, Hint: "E.g. Net 15 or 30 days"),
        new("currency", "Currency", FieldType.Text, Hint: "Three-letter code, e.g. IDR or USD"),
        new("customer", "Bill to", FieldType.Text, Hint: "Name of the billing recipient"),
        new("subtotal", "Subtotal", FieldType.Money),
        new("tax", "Tax", FieldType.Money),
        new("total", "Total due", FieldType.Money, Required: true),
    ];

    public override string? ItemsName => "Line items";

    public override IReadOnlyList<FieldSpec> ItemColumns { get; } =
    [
        new("description", "Description", FieldType.Text, Required: true),
        new("quantity", "Quantity", FieldType.Number),
        new("unit_price", "Unit price", FieldType.Money),
        new("subtotal", "Subtotal", FieldType.Money),
    ];

    public override DocumentSummary Summarize(DocumentData data)
    {
        var number = data.Value("invoice_number");
        var supplier = data.Value("supplier");
        var title = number is null && supplier is null
            ? null
            : "Invoice " + string.Join(" - ", new[] { number, supplier }.Where(s => s is not null));
        return new DocumentSummary(title, ToDate(data.Value("invoice_date")), ToDecimal(data.Value("total")), supplier);
    }

    protected override IEnumerable<ValidationFinding> ValidateSpecific(DocumentData data)
    {
        var invoiceDate = ToDate(data.Value("invoice_date"));
        var dueDate = ToDate(data.Value("due_date"));
        if (invoiceDate is not null && dueDate is not null && dueDate.Value < invoiceDate.Value)
        {
            yield return new ValidationFinding("due_date", "The due date is earlier than the invoice date.");
        }

        foreach (var finding in ValidateArithmetic(data))
        {
            yield return finding;
        }
    }
}
