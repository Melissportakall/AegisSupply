using System.Runtime.CompilerServices;
using GenerativeAI;
using GenerativeAI.Microsoft.Extensions;
using GenerativeAI.Types;
using Microsoft.Extensions.AI;

namespace AegisSupply.Infrastructure.Services;

public sealed class GeminiChatClient(GenerativeModel model, HttpClient httpClient) : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var request = CreateRequest(messages, options);
        var response = await model.GenerateContentAsync(request, cancellationToken);
        return response.ToChatResponse(options)
            ?? throw new InvalidOperationException("Gemini returned an empty chat response.");
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var request = CreateRequest(messages, options);
        await foreach (var response in model.StreamContentAsync(request, cancellationToken))
            yield return response.ToChatResponseUpdate(options);
    }

    private GenerateContentRequest CreateRequest(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options)
    {
        var request = messages.ToGenerateContentRequest(options);
        if (model.Model.Contains("thinking", StringComparison.OrdinalIgnoreCase))
        {
            request.GenerationConfig ??= new GenerationConfig();
            request.GenerationConfig.ThinkingConfig = new ThinkingConfig
            {
                ThinkingLevel = ThinkingLevel.LOW
            };
        }
        return request;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() => httpClient.Dispose();
}
