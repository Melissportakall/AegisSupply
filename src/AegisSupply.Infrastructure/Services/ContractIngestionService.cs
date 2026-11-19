using System.Text;
using AegisSupply.Application.Disruptions;
using AegisSupply.Domain.Entities;
using AegisSupply.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Pgvector;
using UglyToad.PdfPig;

namespace AegisSupply.Infrastructure.Services;

public sealed class ContractIngestionService(
    AegisSupplyDbContext dbContext,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator) : IContractIngestionService
{
    private const int MaxDocumentBytes = 15 * 1024 * 1024;
    private const int MaxExtractedTextLength = 1_000_000;
    private const int EmbeddingBatchSize = 50;
    private const int VectorDimensions = 768;

    public async Task<int> IngestAsync(
        Guid supplierId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(content);
        var extension = Path.GetExtension(fileName);
        if (!extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only .txt and .pdf contract files are supported.", nameof(fileName));

        if (!await dbContext.Suppliers.AnyAsync(supplier => supplier.Id == supplierId, cancellationToken))
            throw new KeyNotFoundException("Supplier was not found.");

        using var document = await ReadLimitedAsync(content, cancellationToken);
        var text = await ExtractTextAsync(fileName, document, cancellationToken);
        if (text.Length > MaxExtractedTextLength)
            throw new InvalidDataException($"Extracted contract text exceeds the {MaxExtractedTextLength} character limit.");

        var chunks = ContractTextChunker.Split(text);
        if (chunks.Count == 0)
            throw new InvalidDataException("The contract contains no extractable text.");

        var entities = new List<SupplierContractChunk>(chunks.Count);
        for (var offset = 0; offset < chunks.Count; offset += EmbeddingBatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = chunks.Skip(offset).Take(EmbeddingBatchSize).ToArray();
            var generated = await embeddingGenerator.GenerateAsync(
                batch,
                new EmbeddingGenerationOptions { Dimensions = VectorDimensions },
                cancellationToken);
            if (generated.Count != batch.Length)
                throw new InvalidOperationException("The embedding provider returned an incomplete batch.");

            for (var index = 0; index < batch.Length; index++)
            {
                var vector = generated[index].Vector.ToArray();
                if (vector.Length != VectorDimensions)
                    throw new InvalidOperationException(
                        $"Expected {VectorDimensions}-dimension embeddings; received {vector.Length}.");

                entities.Add(new SupplierContractChunk(
                    Guid.NewGuid(),
                    supplierId,
                    batch[index],
                    new Vector(vector)));
            }
        }

        dbContext.SupplierContractChunks.AddRange(entities);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entities.Count;
    }

    private static async Task<MemoryStream> ReadLimitedAsync(Stream content, CancellationToken cancellationToken)
    {
        var copy = new MemoryStream();
        var completed = false;
        try
        {
            var buffer = new byte[81_920];
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (copy.Length + read > MaxDocumentBytes)
                    throw new InvalidDataException($"Contract files must not exceed {MaxDocumentBytes / 1024 / 1024} MB.");
                await copy.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            copy.Position = 0;
            completed = true;
            return copy;
        }
        finally
        {
            if (!completed)
                await copy.DisposeAsync();
        }
    }

    private static async Task<string> ExtractTextAsync(
        string fileName,
        MemoryStream document,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(fileName);
        if (extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
        {
            using var reader = new StreamReader(
                document,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        if (!extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only .txt and .pdf contract files are supported.", nameof(fileName));

        var text = new StringBuilder();
        using var pdf = PdfDocument.Open(document);
        foreach (var page in pdf.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();
            text.AppendLine(page.Text);
            if (text.Length > MaxExtractedTextLength)
                throw new InvalidDataException(
                    $"Extracted contract text exceeds the {MaxExtractedTextLength} character limit.");
        }

        return text.ToString();
    }
}
