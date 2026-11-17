using Pgvector;

namespace AegisSupply.Domain.Entities;

public sealed class SupplierContractChunk
{
    private SupplierContractChunk()
    {
    }

    public SupplierContractChunk(Guid id, Guid supplierId, string clauseText, Vector? embedding)
    {
        if (string.IsNullOrWhiteSpace(clauseText))
            throw new ArgumentException("Contract clause text is required.", nameof(clauseText));

        Id = id;
        SupplierId = supplierId;
        ClauseText = clauseText;
        Embedding = embedding;
    }

    public Guid Id { get; private set; }
    public Guid SupplierId { get; private set; }
    public string ClauseText { get; private set; } = string.Empty;
    public Vector? Embedding { get; private set; }
}
