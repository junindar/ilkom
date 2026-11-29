using AzureFoundry.DocAssistant.Core.Extraction;
using AzureFoundry.DocAssistant.Core.Extraction.Definitions;
using AzureFoundry.DocAssistant.Core.Ocr;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AzureFoundry.DocAssistant.Core;

public static class CoreServiceCollectionExtensions
{
    public static IServiceCollection AddDocAssistantCore(this IServiceCollection services)
    {
        services.AddSingleton<DocumentScanService>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IDocumentDefinition, ReceiptDefinition>();
        services.AddSingleton<IDocumentDefinition, InvoiceDefinition>();
        services.AddSingleton<IDocumentDefinition, IdCardDefinition>();
        services.AddSingleton<IDocumentDefinition, OtherDefinition>();
        services.AddSingleton<DocumentDefinitionRegistry>();
        services.AddSingleton<DocumentExtractionService>();
        return services;
    }
}
