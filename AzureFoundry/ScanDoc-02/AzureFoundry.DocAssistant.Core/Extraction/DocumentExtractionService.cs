using AzureFoundry.DocAssistant.Core.Ocr;
using AzureFoundry.DocAssistant.Core.Storage;

namespace AzureFoundry.DocAssistant.Core.Extraction;

public sealed class DocumentExtractionService(
    IDocumentStore store,
    DocumentScanService scan,
    IDocumentClassifier classifier,
    IDocumentExtractor extractor,
    DocumentDefinitionRegistry registry)
{
   
    public const double ConfidenceThreshold = 0.6;

    public async Task<Document> ExtractAsync(
        string id, DocumentClassification? chosenClassification = null, bool force = false, CancellationToken ct = default)
    {
        var document = await scan.ReadAsync(id, ct); // idempoten: tidak membaca ulang bila sudah Ready

        if (document.Status.HasStructuredData() && !force)
        {
            return document;
        }

        if (document.Status == DocumentStatus.Verified)
        {
            throw new ExtractionException(
                "This document has already been verified, so it will not be re-extracted. Edit the data directly in the form instead.");
        }

        var file = await store.GetFileAsync(id, ct)
            ?? throw new ExtractionException("The original image for this document is gone, so its data can't be re-extracted.");

        var text = document.Text ?? "";
        var docClassification = chosenClassification ?? await GuessClassificationAsync(text, ct);
        var definition = registry.Get(docClassification);

        var data = (await extractor.ExtractAsync(definition, file.Bytes, file.MediaType, text, ct)).Normalized(definition);
        var status = StatusFor(definition.Validate(data));

        await store.SaveExtractionAsync(
            id, new ExtractionResult(definition.docClassification, definition.SchemaVersion, data, definition.Summarize(data), status), ct);
        return await GetOrThrowAsync(id, ct);
    }

    public async Task<Document> SaveCorrectionAsync(string id, DocumentData data, CancellationToken ct = default)
    {
        var document = await GetOrThrowAsync(id, ct);
        var definition = DefinitionFor(document);
        var clean = data.Normalized(definition);
        await store.SaveCorrectionAsync(id, clean, definition.Summarize(clean), StatusFor(definition.Validate(clean)), ct);
        return await GetOrThrowAsync(id, ct);
    }

    public async Task<Document> ApproveAsync(string id, CancellationToken ct = default)
    {
        await store.ChangeStatusAsync(id, DocumentStatus.Verified, ct);
        return await GetOrThrowAsync(id, ct);
    }

    public async Task<Document> DeleteOriginalImageAsync(string id, CancellationToken ct = default)
    {
        var document = await GetOrThrowAsync(id, ct);
        if (document.Status != DocumentStatus.Verified)
        {
            throw new ExtractionException(
                "The original image can only be deleted after the data has been verified, so nothing is lost before it's reviewed.");
        }

        await store.DeleteFileAsync(id, ct);
        return await GetOrThrowAsync(id, ct);
    }


    public IReadOnlyList<ValidationFinding> Check(DocumentClassification docClassification, DocumentData data)
    {
        var definition = registry.Get(docClassification);
        return definition.Validate(data.Normalized(definition));
    }

    private async Task<DocumentClassification> GuessClassificationAsync(string text, CancellationToken ct)
    {
        var result = await classifier.ClassifyAsync(text, registry.All, ct);
        return result.Score >= ConfidenceThreshold ? result.docClassification : DocumentClassification.Other;
    }

    private static DocumentStatus StatusFor(IReadOnlyList<ValidationFinding> findings) =>
        findings.Count == 0 ? DocumentStatus.Structured : DocumentStatus.NeedsReview;

    private IDocumentDefinition DefinitionFor(Document document) =>
        document.docClassification is { } docClassification && document.Data is not null
            ? registry.Get(docClassification)
            : throw new ExtractionException("This document does not have structured data yet. Process it first.");

    private async Task<Document> GetOrThrowAsync(string id, CancellationToken ct) =>
        await store.GetAsync(id, ct) ?? throw new ExtractionException($"Document '{id}' was not found.");
}
