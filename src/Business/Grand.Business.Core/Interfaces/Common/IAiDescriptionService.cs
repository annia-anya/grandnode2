namespace Grand.Business.Core.Interfaces.Common;

public interface IAiDescriptionService
{
    /// <summary>
    ///     Generates a product description using AI based on the product's name, category, and attributes.
    /// </summary>
    /// <param name="productName">The name of the product</param>
    /// <param name="categoryName">The product's category name</param>
    /// <param name="attributes">List of product attribute values to include as context</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Generated product description as plain text</returns>
    Task<string> GenerateDescriptionAsync(
        string productName,
        string categoryName,
        IEnumerable<string> attributes,
        CancellationToken cancellationToken = default);
}
