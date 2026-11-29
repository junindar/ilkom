using System;
using System.Collections.Generic;
using System.Text;
using AzureFoundry.DocAssistant.Core.Ai;
using AzureFoundry.DocAssistant.Core.Extraction;
using Microsoft.Extensions.AI;

namespace AzureFoundry.DocAssistant.Infrastructure.Foundry;

public sealed class FoundryDocumentExtractor(IChatClientFactory factory)
    : FoundryServiceBase(factory), IDocumentExtractor
{
    internal const int MaxOcrChars = 20_000;

    public async Task<DocumentData> ExtractAsync(
        IDocumentDefinition definition, byte[] image, string mediaType, string ocrText, CancellationToken ct = default)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, DocumentPrompt.Extraction(definition)),
            new(ChatRole.User,
            [
                new TextContent("OCR text (for reference):\n" + Truncate(ocrText, MaxOcrChars) +
                                 "\n\nFill in the JSON from this document image."),
                new DataContent(image, mediaType),
            ]),
        ];

        return AnswerParser.ParseData(definition, await AskJsonAsync(messages, ct));
    }
}
