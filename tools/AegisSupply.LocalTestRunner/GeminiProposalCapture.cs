using AegisSupply.Application.Disruptions;
using AegisSupply.Infrastructure.Services;
using Microsoft.Extensions.AI;
using System.Diagnostics;
using System.Text.Json;

internal sealed class GeminiProposalCapture(string path)
{
    public string CapturePath => path;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly Dictionary<string, object?> _document = new()
    {
        ["capturedAtUtc"] = DateTimeOffset.UtcNow,
        ["captureScope"] = "Local synthetic proposal test; API keys and request headers are not recorded.",
        ["httpExchanges"] = new List<object>(),
        ["httpFailures"] = new List<object>()
    };

    private object? _chatRequest;

    public static string CreateFilePath()
    {
        var directory = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, ".local-diagnostics"));
        Directory.CreateDirectory(directory);
        return Path.Combine(
            directory,
            $"gemini-proposal-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmssfff}.json");
    }

    public Task RecordEmbeddingSearchRequestAsync(
        string query,
        IReadOnlyCollection<Guid> supplierIds,
        int limit)
    {
        _document["embeddingSearch"] = new
        {
            model = "gemini-embedding-001",
            taskType = "RETRIEVAL_QUERY",
            dimensions = 768,
            query,
            supplierIds,
            limit
        };
        return SaveAsync();
    }

    public Task RecordRetrievedClausesAsync(IReadOnlyList<RelevantContractClause> clauses)
    {
        _document["clauseRetrieval"] = new
        {
            status = "Succeeded",
            clauseCount = clauses.Count,
            clauses = clauses.Select(clause => new
            {
                clause.SupplierId,
                clause.CosineDistance,
                clause.ClauseText
            }).ToArray()
        };
        return SaveAsync();
    }

    public Task RecordEmbeddingResponseAsync(
        int embeddingCount,
        IReadOnlyList<int> dimensions,
        bool allValuesFinite,
        long elapsedMilliseconds)
    {
        _document["embeddingResponse"] = new
        {
            status = "Succeeded",
            embeddingCount,
            dimensions,
            allValuesFinite,
            elapsedMilliseconds
        };
        return SaveAsync();
    }

    public Task RecordEmbeddingFailureAsync(Exception exception, long elapsedMilliseconds)
    {
        _document["embeddingFailure"] = new
        {
            exceptionType = exception.GetType().FullName,
            exceptionMessage = exception.Message,
            elapsedMilliseconds
        };
        return SaveAsync();
    }

    public Task RecordClauseSearchFailureAsync(Exception exception, long elapsedMilliseconds)
    {
        _document["clauseRetrieval"] = new
        {
            status = "Failed",
            exceptionType = exception.GetType().FullName,
            exceptionMessage = exception.Message,
            elapsedMilliseconds
        };
        return SaveAsync();
    }

    public Task RecordChatRequestAsync(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        _chatRequest = new
        {
            model = "gemini-3.8-flash",
            messages = messages.Select(message => new
            {
                role = message.Role.ToString(),
                text = string.Concat(message.Contents
                    .OfType<TextContent>()
                    .Select(content => content.Text))
            }).ToArray(),
            options = new
            {
                options?.Temperature,
                options?.MaxOutputTokens,
                jsonSchema = ChatResponseFormat
                    .ForJsonSchema<ResolutionProposalService.ProposalSet>()
                    .Schema?.GetRawText()
            }
        };
        _document["chatRequest"] = _chatRequest;
        return SaveAsync();
    }

    public Task RecordChatResponseAsync(ChatResponse response)
    {
        var usage = response.Usage;
        _document["chatResponse"] = new
        {
            rawText = response.Text,
            characterCount = response.Text?.Length,
            finishReason = response.FinishReason?.ToString(),
            usage = usage is null
                ? null
                : new
                {
                    usage.InputTokenCount,
                    usage.OutputTokenCount,
                    usage.TotalTokenCount
                }
        };
        return SaveAsync();
    }

    public Task RecordProposalOutcomeAsync(string status, int? savedProposalCount = null, string? failureType = null)
    {
        _document["proposalPipelineOutcome"] = new
        {
            status,
            savedProposalCount,
            failureType
        };
        return SaveAsync();
    }

    public Task RecordChatFailureAsync(Exception exception)
    {
        _document["chatFailure"] = new
        {
            exceptionType = exception.GetType().FullName,
            exceptionMessage = exception.Message
        };
        return SaveAsync();
    }

    public Task RecordHttpResponseAsync(
        string method,
        string path,
        int statusCode,
        long elapsedMilliseconds,
        string? requestBody,
        string? responseBody)
    {
        var exchanges = (List<object>)_document["httpExchanges"]!;
        exchanges.Add(new
        {
            method,
            path,
            statusCode,
            elapsedMilliseconds,
            requestBody,
            responseBody
        });
        return SaveAsync();
    }

    public Task RecordHttpFailureAsync(
        string method,
        string path,
        long elapsedMilliseconds,
        string? requestBody,
        Exception exception)
    {
        var failures = (List<object>)_document["httpFailures"]!;
        failures.Add(new
        {
            method,
            path,
            elapsedMilliseconds,
            requestBody,
            exceptionType = exception.GetType().FullName,
            exceptionMessage = exception.Message
        });
        return SaveAsync();
    }

    private Task SaveAsync() =>
        File.WriteAllTextAsync(path, JsonSerializer.Serialize(_document, SerializerOptions));
}

internal sealed class CapturingGeminiHttpHandler(GeminiProposalCapture capture) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.AbsolutePath ?? "(unknown)";
        var stopwatch = Stopwatch.StartNew();
        string? requestBody = null;
        try
        {
            if (request.Content is not null)
                requestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            var response = await base.SendAsync(request, cancellationToken);
            var responseBody = response.Content is null
                ? null
                : await response.Content.ReadAsStringAsync(cancellationToken);
            await capture.RecordHttpResponseAsync(
                request.Method.Method,
                path,
                (int)response.StatusCode,
                stopwatch.ElapsedMilliseconds,
                requestBody,
                responseBody);
            return response;
        }
        catch (Exception exception)
        {
            await capture.RecordHttpFailureAsync(
                request.Method.Method,
                path,
                stopwatch.ElapsedMilliseconds,
                requestBody,
                exception);
            throw;
        }
    }
}

internal sealed class CapturingChatClient(
    IChatClient inner,
    GeminiProposalCapture capture) : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var messageArray = messages.ToArray();
        await capture.RecordChatRequestAsync(messageArray, options);
        try
        {
            var response = await inner.GetResponseAsync(messageArray, options, cancellationToken);
            await capture.RecordChatResponseAsync(response);
            return response;
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            await capture.RecordChatFailureAsync(exception);
            throw;
        }
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        inner.GetStreamingResponseAsync(messages, options, cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        inner.GetService(serviceType, serviceKey);

    public void Dispose() => inner.Dispose();
}

internal sealed class CapturingContractClauseSearch(
    IContractClauseSearch inner,
    GeminiProposalCapture capture) : IContractClauseSearch
{
    public async Task<IReadOnlyList<RelevantContractClause>> SearchRelevantChunksAsync(
        string query,
        IReadOnlyCollection<Guid> supplierIds,
        int limit,
        CancellationToken cancellationToken)
    {
        await capture.RecordEmbeddingSearchRequestAsync(query, supplierIds, limit);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var clauses = await inner.SearchRelevantChunksAsync(query, supplierIds, limit, cancellationToken);
            await capture.RecordRetrievedClausesAsync(clauses);
            return clauses;
        }
        catch (Exception exception)
        {
            await capture.RecordClauseSearchFailureAsync(exception, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }
}

internal sealed class CapturingEmbeddingGenerator(
    IEmbeddingGenerator<string, Embedding<float>> inner,
    GeminiProposalCapture capture) : IEmbeddingGenerator<string, Embedding<float>>
{
    public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var embeddings = await inner.GenerateAsync(values, options, cancellationToken);
            var dimensions = embeddings.Select(embedding => embedding.Dimensions).ToArray();
            var allValuesFinite = embeddings.All(embedding =>
                embedding.Vector.ToArray().All(float.IsFinite));
            await capture.RecordEmbeddingResponseAsync(
                embeddings.Count,
                dimensions,
                allValuesFinite,
                stopwatch.ElapsedMilliseconds);
            return embeddings;
        }
        catch (Exception exception)
        {
            await capture.RecordEmbeddingFailureAsync(exception, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this)
            ? this
            : inner.GetService(serviceType, serviceKey);

    public void Dispose() => inner.Dispose();
}
