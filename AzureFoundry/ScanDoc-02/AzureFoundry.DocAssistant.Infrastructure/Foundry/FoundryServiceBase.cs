using AzureFoundry.DocAssistant.Core.Ai;
using AzureFoundry.DocAssistant.Core.Extraction;
using Microsoft.Extensions.AI;

namespace AzureFoundry.DocAssistant.Infrastructure.Foundry;

public abstract class FoundryServiceBase(IChatClientFactory factory)
{
    private IChatClient? _client;

   
    private static readonly ChatOptions _jsonOptions = new() { ResponseFormat = ChatResponseFormat.Json };

    protected async Task<string> AskJsonAsync(IList<ChatMessage> messages, CancellationToken ct)
    {
        try
        {
            _client ??= factory.Create();
            var response = await _client.GetResponseAsync(messages, _jsonOptions, ct);
            var text = response.Text.Trim();

            return text.Length > 0
                ? text
                : throw new ExtractionException("The model did not return an answer. Try processing it again.");
        }
        catch (OperationCanceledException) { throw; }
        catch (ExtractionException) { throw; }
        catch (AiException ex) { throw new ExtractionException(ex.Message, ex); }
        catch (Exception ex) { throw new ExtractionException(factory.GetErrorMessage(ex), ex); }
    }

    protected static string Truncate(string text, int maxChars) =>
        text.Length <= maxChars ? text : text[..maxChars];
}
