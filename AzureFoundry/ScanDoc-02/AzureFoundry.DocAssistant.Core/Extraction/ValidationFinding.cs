
namespace AzureFoundry.DocAssistant.Core.Extraction;

public sealed record ValidationFinding(string? Key, string Message)
{
    public static string ItemKey(int rowNumber, string column) => $"item:{rowNumber}:{column}";
}

public sealed record DocumentSummary(string? Title, DateOnly? Date, decimal? Total, string? Party);
