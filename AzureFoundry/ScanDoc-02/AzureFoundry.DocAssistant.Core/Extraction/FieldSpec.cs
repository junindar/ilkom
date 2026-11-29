namespace AzureFoundry.DocAssistant.Core.Extraction;
public enum FieldType
{
    Text,
    Date,   
    Number,
    Money,  
}

public sealed record FieldSpec(
    string Key,
    string Label,
    FieldType Type = FieldType.Text,
    bool Required = false,
    string? Hint = null,
    bool Sensitive = false);
