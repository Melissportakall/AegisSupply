using GenerativeAI;
using GenerativeAI.Types;
using Microsoft.Extensions.AI;

namespace AegisSupply.Infrastructure.Services;

public sealed class GeminiEmbeddingGenerator(
    EmbeddingModel model,
    HttpClient httpClient) : IEmbeddingGenerator<string, Embedding<float>>
{
    private const int VectorDimensions = 768;
    private const int MaxBatchSize = 100;

    public EmbeddingGeneratorMetadata Metadata { get; } =
        new(GoogleAIModels.GeminiEmbedding, new Uri("https://ai.google.dev/"), defaultModelDimensions: VectorDimensions);

    public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var texts = values.ToArray();
        if (texts.Length == 0)
            return new GeneratedEmbeddings<Embedding<float>>([]);
        if (texts.Length > MaxBatchSize)
            throw new ArgumentOutOfRangeException(nameof(values), $"A maximum of {MaxBatchSize} texts may be embedded per request.");

        var dimensions = options?.Dimensions ?? VectorDimensions;
        if (dimensions != VectorDimensions)
            throw new ArgumentOutOfRangeException(nameof(options), $"Gemini embeddings must use {VectorDimensions} dimensions.");

        var taskType = GetTaskType(options);
        var requests = texts.Select(text => new EmbedContentRequest
        {
            Content = new Content(text, Roles.User),
            TaskType = taskType,
            OutputDimensionality = VectorDimensions
        });
        var response = await model.BatchEmbedContentAsync(requests, cancellationToken);
        var results = response.Embeddings?
            .Where(embedding => embedding?.Values is not null)
            .Select(embedding => new Embedding<float>(embedding!.Values!.ToArray()))
            .ToArray() ?? [];

        if (results.Length != texts.Length)
            throw new InvalidOperationException(
                $"Gemini returned {results.Length} embeddings for {texts.Length} inputs.");
        if (results.Any(embedding => embedding.Dimensions != VectorDimensions))
            throw new InvalidOperationException(
                $"Gemini returned an embedding that does not contain {VectorDimensions} dimensions.");

        return new GeneratedEmbeddings<Embedding<float>>(results);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() => httpClient.Dispose();

    private static TaskType GetTaskType(EmbeddingGenerationOptions? options)
    {
        if (options?.AdditionalProperties?.TryGetValue("TaskType", out var value) == true)
        {
            if (value is TaskType taskType)
                return taskType;
            if (value is string taskTypeName &&
                Enum.TryParse<TaskType>(taskTypeName, ignoreCase: true, out var parsed) &&
                Enum.IsDefined(parsed))
                return parsed;
            throw new ArgumentException("Embedding TaskType must be a supported Gemini task type.", nameof(options));
        }

        return TaskType.RETRIEVAL_DOCUMENT;
    }
}
