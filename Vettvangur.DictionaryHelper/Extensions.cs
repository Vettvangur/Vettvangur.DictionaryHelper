using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Web.Common;

namespace DictionaryHelper;

public static class Extensions
{
    /// <summary>
    /// Returns the dictionary value for the key specified
    /// </summary>
    /// <param name="key">Dictionary key</param>
    /// <param name="defaultValue">Optional: If dictionary item is not found and has empty value then default value will be returned</param>
    /// <param name="parentKey">Optional: Key will be created as a child of the parent key.</param>
    /// <param name="create">Optional: If key does not exist it will be created. Requires default value.</param>
    /// <returns>Dictionary string value</returns>
    [Obsolete("Inject IDictionaryHelperService and call DictionaryValue or GetValueByKeyAndCultureAsync instead.")]
    public static async Task<string> DictionaryValue(this UmbracoHelper helper, string key, string? defaultValue = null, string? parentKey = null, bool create = false)
    {
        string culture = Thread.CurrentThread.CurrentCulture.Name;

        var provider = Configuration.Resolver;
        if (provider == null) return defaultValue ?? string.Empty;
        await using var scope = provider.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetService<IDictionaryHelperService>();

        if (svc == null)         {
            return defaultValue ?? "";
        }

        var value = await svc.GetValueByKeyAndCultureAsync(key, culture, defaultValue, parentKey, create).ConfigureAwait(false);

        return value ?? defaultValue ?? "";
    }
    /// <summary>Returns a translation using the explicitly injected helper service.</summary>
    public static Task<string> DictionaryValue(this IDictionaryHelperService service, string key, string? defaultValue = null, string? parentKey = null, bool create = false)
        => service.GetValueByKeyAndCultureAsync(key, System.Globalization.CultureInfo.CurrentCulture.Name, defaultValue, parentKey, create);

    /// <summary>Formats a translation with named arguments using the current culture.</summary>
    public static Task<string> DictionaryFormat(this IDictionaryHelperService service, string key,
        IReadOnlyDictionary<string, object?> arguments, string? defaultValue = null, string? parentKey = null, bool create = false)
        => service.GetFormattedValueByKeyAndCultureAsync(key, System.Globalization.CultureInfo.CurrentCulture.Name, arguments, defaultValue, parentKey, create);
}
