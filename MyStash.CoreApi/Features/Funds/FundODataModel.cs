using Microsoft.OData.Edm;
using Microsoft.OData.ModelBuilder;

namespace MyStash.CoreApi.Features.Funds;

internal static class FundODataModel
{
    public static IEdmModel GetModel()
    {
        var builder = new ODataConventionModelBuilder();
        builder.EntitySet<FundResponse>("Funds");
        return builder.GetEdmModel();
    }
}
