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
        var request = messages.ToGenerateContentRequest(options);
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
        var request = messages.ToGenerateContentRequest(options);
        await foreach (var response in model.StreamContentAsync(request, cancellationToken))
            yield return response.ToChatResponseUpdate(options);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() => httpClient.Dispose();
}
