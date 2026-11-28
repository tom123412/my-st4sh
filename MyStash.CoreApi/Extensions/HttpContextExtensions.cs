namespace MyStash.CoreApi.Extensions;

internal static class HttpContextExtensions
{
    extension(HttpContext httpContext)
    {
        public string Audience
        {
            get
            {
                var config = httpContext.RequestServices.GetRequiredService<IConfiguration>();
                return config["Auth0:Audience"]!;
            }
        }
    }
}