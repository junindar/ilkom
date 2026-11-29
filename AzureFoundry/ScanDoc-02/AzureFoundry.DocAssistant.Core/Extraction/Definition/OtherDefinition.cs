namespace AzureFoundry.DocAssistant.Core.Extraction.Definitions;


public sealed class OtherDefinition : DocumentDefinitionBase
{
    public override DocumentClassification docClassification => DocumentClassification.Other;

    public override string Name => "Other document";

    public override string Description =>
        "A document that doesn't match any other kind, such as a letter, form, announcement, or brochure.";

    public override IReadOnlyList<FieldSpec> Fields { get; } =
    [
        new("title", "Title", FieldType.Text, Hint: "The document's title or subject, kept short"),
        new("summary", "Summary", FieldType.Text, Hint: "The document's content in one or two sentences"),
    ];

    public override string? ItemsName => "Key information";

    public override IReadOnlyList<FieldSpec> ItemColumns { get; } =
    [
        new("key", "Label", FieldType.Text, Required: true, Hint: "What the information is, e.g. Letter number, Deadline, Sender"),
        new("value", "Value", FieldType.Text),
    ];

    public override DocumentSummary Summarize(DocumentData data) => new(data.Value("title"), null, null, null);
}
