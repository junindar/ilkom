namespace AzureFoundry.DocAssistant.Core.Extraction;


public sealed record ClassificationResult(DocumentClassification docClassification, double Score);

public interface IDocumentClassifier
{
   
    Task<ClassificationResult> ClassifyAsync(string text, IReadOnlyList<IDocumentDefinition> candidates, CancellationToken ct = default);
}

public interface IDocumentExtractor
{
   
    Task<DocumentData> ExtractAsync(IDocumentDefinition definition, byte[] image, string mediaType, string ocrText, CancellationToken ct = default);
}


public sealed class ExtractionException(string message, Exception? inner = null) : Exception(message, inner);
