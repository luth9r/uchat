using Microsoft.Extensions.DependencyInjection;

namespace uchat_blob;

public static class BlobDependencyInjection
{
    public static IServiceCollection AddUchatBlob(this IServiceCollection services)
    {
        services.AddSingleton<IBlobStore, LocalFileBlobStore>();
        services.AddSingleton<IBlobUrlSigner, HmacBlobUrlSigner>();
        return services;
    }
}
