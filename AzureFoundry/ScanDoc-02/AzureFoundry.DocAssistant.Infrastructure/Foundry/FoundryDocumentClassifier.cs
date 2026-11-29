using AzureFoundry.DocAssistant.Core.Ai;
using AzureFoundry.DocAssistant.Core.Extraction;
using AzureFoundry.DocAssistant.Infrastructure.Foundry;
using Microsoft.Extensions.AI;

namespace AzureFoundry.DocAssistant.Infrastructure.Foundry;

public sealed class FoundryDocumentClassifier(IChatClientFactory factory)
    : FoundryServiceBase(factory), IDocumentClassifier
{
    internal const int MaxChars = 4_000;

    public async Task<ClassificationResult> ClassifyAsync(
        string text, IReadOnlyList<IDocumentDefinition> candidates, CancellationToken ct = default)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, DocumentPrompt.Classification(candidates)),
            new(ChatRole.User, "Document text:\n" + Truncate(text, MaxChars)),
        ];

        return AnswerParser.ParseClassification(candidates, await AskJsonAsync(messages, ct));
    }
}
