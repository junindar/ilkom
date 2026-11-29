namespace AzureFoundry.DocAssistant.Core.Extraction;

public sealed class DocumentDefinitionRegistry
{
    private readonly Dictionary<DocumentClassification, IDocumentDefinition> _map;

    public DocumentDefinitionRegistry(IEnumerable<IDocumentDefinition> definitions)
    {
        All = [.. definitions.OrderBy(d => d.docClassification)];
        _map = All.ToDictionary(d => d.docClassification);

        if (!_map.ContainsKey(DocumentClassification.Other))
        {
            throw new InvalidOperationException("A definition for 'Other' is required as a safety net.");
        }
    }

    public IReadOnlyList<IDocumentDefinition> All { get; }

    public IDocumentDefinition Get(DocumentClassification docClassification) => _map.TryGetValue(docClassification, out var d) ? d : _map[DocumentClassification.Other];
}
