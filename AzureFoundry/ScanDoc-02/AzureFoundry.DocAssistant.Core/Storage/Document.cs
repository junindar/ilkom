using AzureFoundry.DocAssistant.Core.Extraction;

namespace AzureFoundry.DocAssistant.Core.Storage;

public enum DocumentType
{
    Image = 0,
}

public enum DocumentStatus
{
    Unread = 0,
    Ready = 1,
         Structured = 2,
    NeedsReview = 3,
    Verified = 4,

}

public static class DocumentStatusExtensions
{
    public static bool HasText(this DocumentStatus status) => status != DocumentStatus.Unread;

    public static bool HasStructuredData(this DocumentStatus status) =>
        status is DocumentStatus.Structured or DocumentStatus.NeedsReview or DocumentStatus.Verified;
}

public sealed record Document(
    string Id,
    string Title,
    DocumentType Type,
    DateTime Time,
    DocumentStatus Status,
    string? Text,
    DocumentClassification? docClassification = null,
    DocumentData? Data = null,
    DocumentData? OriginalData = null,
    DocumentSummary? Summary = null,
    bool HasFile = true);

public sealed record DocumentFile(byte[] Bytes, string MediaType);

//public sealed record Document(
//    string Id,
//    string Title,
//    DocumentType Type,
//    DateTime Time,
//    DocumentStatus Status,
//    string? Text);

//public sealed record DocumentFile(
//    byte[] Bytes,
//    string MediaType);

