using AegisSupply.Infrastructure.Services;
using Microsoft.Extensions.AI;
using System.Text.Json;

namespace AegisSupply.Infrastructure.Tests;

public sealed class ContractTextChunkerTests
{
    [Fact]
    public void Split_preserves_configured_overlap_without_exceeding_chunk_length()
    {
        const int maxLength = 40;
        const int overlap = 10;
        var text = new string('x', 100);

        var chunks = ContractTextChunker.Split(text, maxLength, overlap);

        Assert.Equal(3, chunks.Count);
        Assert.All(chunks, chunk => Assert.InRange(chunk.Length, 1, maxLength));
        for (var index = 1; index < chunks.Count; index++)
            Assert.Equal(chunks[index - 1][^overlap..], chunks[index][..overlap]);
    }

    [Fact]
    public void Split_ignores_whitespace_only_input()
    {
        Assert.Empty(ContractTextChunker.Split(" \n\t "));
    }

    [Fact]
    public void Split_rejects_overlap_that_cannot_make_forward_progress()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ContractTextChunker.Split("text", 20, 20));
    }

    [Fact]
    public void Proposal_response_type_produces_a_structured_json_schema()
    {
        var format = ChatResponseFormat.ForJsonSchema<ResolutionProposalService.ProposalSet>();

        Assert.NotNull(format.Schema);
        Assert.Equal(JsonValueKind.Object, format.Schema.Value.ValueKind);
    }
}
