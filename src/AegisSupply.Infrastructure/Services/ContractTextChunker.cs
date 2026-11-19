namespace AegisSupply.Infrastructure.Services;

public static class ContractTextChunker
{
    public static IReadOnlyList<string> Split(string text, int maxLength = 1_200, int overlap = 150)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        ArgumentOutOfRangeException.ThrowIfNegative(overlap);
        if (overlap >= maxLength)
            throw new ArgumentOutOfRangeException(nameof(overlap), "Overlap must be smaller than the chunk length.");

        var chunks = new List<string>();
        var start = 0;
        while (start < text.Length)
        {
            while (start < text.Length && char.IsWhiteSpace(text[start]))
                start++;
            if (start == text.Length)
                break;

            var end = Math.Min(start + maxLength, text.Length);
            if (end < text.Length)
            {
                var whitespace = text.LastIndexOf(' ', end - 1, end - start);
                if (whitespace > start + maxLength / 2)
                    end = whitespace;
            }

            var chunk = text[start..end].Trim();
            if (chunk.Length > 0)
                chunks.Add(chunk);
            if (end == text.Length)
                break;

            var next = Math.Max(end - overlap, start + 1);
            while (next < text.Length && char.IsWhiteSpace(text[next]))
                next++;
            start = next;
        }

        return chunks;
    }
}
