#if NET8_0
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace DictionaryHelper;

// Umbraco 13 exposes synchronous localization APIs. Keep the shared callers async
// without scheduling database work on a background thread.
internal static class LocalizationServiceExtensions
{
    public static Task<IEnumerable<ILanguage>> GetAllAsync(this ILocalizationService service)
        => Task.FromResult(service.GetAllLanguages());

    public static Task<IDictionaryItem?> GetAsync(this ILocalizationService service, string key)
        => Task.FromResult(service.GetDictionaryItemByKey(key));

    public static Task<IDictionaryItem?> GetAsync(this ILocalizationService service, Guid id)
        => Task.FromResult(service.GetDictionaryItemById(id));

    public static Task<IEnumerable<IDictionaryItem>> GetDescendantsAsync(this ILocalizationService service, Guid id)
        => Task.FromResult(service.GetDictionaryItemDescendants(id));
}
#endif
