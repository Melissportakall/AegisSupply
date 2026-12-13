using GenerativeAI.Microsoft.Extensions;
using Microsoft.Extensions.AI;
using System.Text.Json;

namespace AegisSupply.Infrastructure.Tests;

public sealed class GeminiToolCallingTests
{
    [Fact]
    public async Task Function_invocation_pipeline_executes_tool_and_continues_chat()
    {
        var invocations = 0;
        Func<string, string> lookup = productId =>
        {
            invocations++;
            return $"offer-data:{productId}";
        };
        var tool = AIFunctionFactory.Create(lookup, "GetOffer", "Looks up an offer.");
        var chatClient = new ScriptedChatClient(
            new ChatResponse(new ChatMessage(
                ChatRole.Assistant,
                [new FunctionCallContent(
                    "call-1",
                    "GetOffer",
                    new Dictionary<string, object?> { ["productId"] = "SKU-1" })])),
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "Analysis complete.")));
        var invokingClient = new ChatClientBuilder(chatClient)
            .UseFunctionInvocation(configure: client =>
            {
                client.MaximumIterationsPerRequest = 2;
                client.MaximumConsecutiveErrorsPerRequest = 0;
            })
            .Build();

        var response = await invokingClient.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "Look up product SKU-1.")],
            new ChatOptions { Tools = [tool] });

        Assert.Equal(1, invocations);
        Assert.Equal("Analysis complete.", response.Text);
        Assert.Equal(2, chatClient.RequestCount);
    }

    [Fact]
    public void Gemini_adapter_maps_meai_tools_to_function_declarations()
    {
        Func<string, string> lookup = productId => productId;
        var tool = AIFunctionFactory.Create(lookup, "GetOffer", "Looks up an offer.");
        var request = new[]
            {
                new ChatMessage(ChatRole.User, "Look up product SKU-1.")
            }
            .ToGenerateContentRequest(new ChatOptions { Tools = [tool] });

        var geminiTool = Assert.Single(request.Tools!);
        var declaration = Assert.Single(geminiTool.FunctionDeclarations!);
        Assert.Equal("GetOffer", declaration.Name);
    }

    [Fact]
    public void Gemini_adapter_encodes_tool_results_as_json_objects()
    {
        var messages = new[]
        {
            new ChatMessage(ChatRole.User, "Look up product SKU-1."),
            new ChatMessage(
                ChatRole.Assistant,
                [new FunctionCallContent("call-1", "GetOffer", new Dictionary<string, object?>())]),
            new ChatMessage(
                ChatRole.Tool,
                [new FunctionResultContent(
                    "call-1",
                    new { offers = new[] { new { supplierId = "supplier-1" } } })])
        };
        var request = messages.ToGenerateContentRequest();
        var functionResponse = request.Contents![2].Parts!.Single().FunctionResponse!;
        using var responseJson = JsonDocument.Parse(JsonSerializer.Serialize(functionResponse.Response));

        Assert.Equal(JsonValueKind.Object, responseJson.RootElement.ValueKind);
    }

    private sealed class ScriptedChatClient(params ChatResponse[] responses) : IChatClient
    {
        private int _nextResponse;

        public int RequestCount { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            RequestCount++;
            return Task.FromResult(responses[_nextResponse++]);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
