using Microsoft.OData.Edm;
using Microsoft.OData.ModelBuilder;

namespace MyStash.CoreApi.Features.Securities;

internal static class SecurityODataModel
{
    public static IEdmModel GetModel()
    {
        var builder = new ODataConventionModelBuilder();
        builder.EntitySet<SecurityResponse>("Securities");
        return builder.GetEdmModel();
    }
}
