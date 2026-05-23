namespace Grand.Business.Core.Interfaces.Common;

public interface IAiDescriptionService
{
    Task<string> GenerateDescriptionAsync(
        string productName,
        string categoryName,
        IEnumerable<string> attributes,
        CancellationToken cancellationToken = default);
}
