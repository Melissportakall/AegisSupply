namespace AegisSupply.Application.Disruptions;

public interface IContractIngestionService
{
    Task<int> IngestAsync(
        Guid supplierId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken);
}
