namespace Egineering.UrlShortener.Services.Interfaces;

public interface IAzureTableStorageService
{
    Task<string> GetUrlFromVanityAsync(string vanity);
    Task<bool> VanityExistsAsync(string vanity);
    IEnumerable<ShortenedUrl> GetAllPublicUrls();
    Task<string> AddUrl(UrlRequest urlRequest);
    Task ReplaceUrl(UrlRequest urlRequest);
    Task TogglePublic(string vanity);
}
