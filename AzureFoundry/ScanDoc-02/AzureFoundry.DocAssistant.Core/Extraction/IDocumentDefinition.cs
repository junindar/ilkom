namespace AzureFoundry.DocAssistant.Core.Extraction;

public interface IDocumentDefinition
{
    DocumentClassification docClassification { get; }
    string Name { get; }              
    string Description { get; }       
    bool Sensitive { get; }           
    int SchemaVersion { get; }       

    IReadOnlyList<FieldSpec> Fields { get; }
    string? ItemsName { get; }       
    IReadOnlyList<FieldSpec> ItemColumns { get; }

    IReadOnlyList<ValidationFinding> Validate(DocumentData data);
    DocumentSummary Summarize(DocumentData data);
}
