namespace Grand.Web.Admin.Models.Catalog;

public class GenerateDescriptionRequest
{
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public List<string> Attributes { get; set; } = new();
}
