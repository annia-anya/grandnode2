using Grand.Business.Core.Interfaces.Catalog.Products;
using Grand.Business.Core.Interfaces.Common;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Business.Core.Interfaces.Common.Security;
using Grand.Business.Core.Interfaces.ExportImport;
using Grand.Business.Core.Interfaces.Storage;
using Grand.Web.Admin.Controllers;
using Grand.Web.AdminShared.Interfaces;
using Grand.Web.Common.Localization;
using Microsoft.Extensions.Configuration;
using Moq;

namespace Grand.Web.Admin.Tests.Controllers;

public static class ProductControllerFactory
{
    public static ProductController CreateWithAiService(IAiDescriptionService aiDescriptionService)
    {
        return new ProductController(
            new Mock<IProductViewModelService>().Object,
            new Mock<IProductService>().Object,
            new Mock<IInventoryManageService>().Object,
            new Mock<ILanguageService>().Object,
            new Mock<ITranslationService>().Object,
            new Mock<IProductReservationService>().Object,
            new Mock<IAuctionService>().Object,
            new Mock<IDateTimeService>().Object,
            new Mock<IPermissionService>().Object,
            new Mock<IEnumTranslationService>().Object,
            aiDescriptionService,
            new Mock<IConfiguration>().Object
        );
    }
}
