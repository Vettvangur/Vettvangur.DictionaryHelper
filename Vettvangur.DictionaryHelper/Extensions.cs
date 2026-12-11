using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Web.Common;

namespace DictionaryHelper;

public static class Extensions
{
    /// <summary>Short alias for DictionaryValue using the current culture.</summary>
    public static Task<string> Value(this IDictionaryHelperService service, string key,
        string? defaultValue = null, string? parentKey = null, bool create = false)
        => service.DictionaryValue(key, defaultValue, parentKey, create);

    /// <summary>Short alias for DictionaryValue with culture/value pairs.</summary>
    public static Task<string> Value(this IDictionaryHelperService service, string key,
        ImmutableArray<(string Culture, string Value)> defaultValues, string? parentKey = null, bool create = false)
        => service.DictionaryValue(key, defaultValues, parentKey, create);

    /// <summary>Short alias for DictionaryValue with a culture-to-value dictionary.</summary>
    public static Task<string> Value<TDefaults>(this IDictionaryHelperService service, string key,
        TDefaults defaultValues, string? parentKey = null, bool create = false)
        where TDefaults : IReadOnlyDictionary<string, string>
        => service.DictionaryValue(key, defaultValues, parentKey, create);

    /// <summary>Short alias for DictionaryFormat with name/value pairs.</summary>
    public static Task<string> Format(this IDictionaryHelperService service, string key,
        ImmutableArray<(string Name, object? Value)> arguments, string? defaultValue = null, string? parentKey = null, bool create = false)
        => service.DictionaryFormat(key, arguments, defaultValue, parentKey, create);

    /// <summary>Short alias for DictionaryFormat with named arguments.</summary>
    public static Task<string> Format(this IDictionaryHelperService service, string key,
        IReadOnlyDictionary<string, object?> arguments, string? defaultValue = null, string? parentKey = null, bool create = false)
        => service.DictionaryFormat(key, arguments, defaultValue, parentKey, create);

    /// <summary>Returns the current-culture value and optionally creates defaults from culture/value pairs.</summary>
    public static Task<string> DictionaryValue(this UmbracoHelper helper, string key,
        ImmutableArray<(string Culture, string Value)> defaultValues, string? parentKey = null, bool create = false)
        => helper.DictionaryValue(key, NormalizeDefaults(defaultValues.AsSpan()), parentKey, create);

    /// <summary>Returns the current-culture value and optionally creates defaults from culture/value pairs.</summary>
    public static Task<string> DictionaryValue(this IDictionaryHelperService service, string key,
        ImmutableArray<(string Culture, string Value)> defaultValues, string? parentKey = null, bool create = false)
        => service.DictionaryValue(key, NormalizeDefaults(defaultValues.AsSpan()), parentKey, create);

    private static Dictionary<string, string> NormalizeDefaults(ReadOnlySpan<(string Culture, string Value)> defaultValues)
    {
        var defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (culture, value) in defaultValues)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(culture);
            ArgumentNullException.ThrowIfNull(value);
            if (!defaults.TryAdd(culture, value))
                throw new ArgumentException($"Duplicate default culture '{culture}'.", nameof(defaultValues));
        }
        return defaults;
    }

    // Generic overloads keep existing DictionaryValue("key", null) calls unambiguous.
    /// <summary>Returns the current-culture value and optionally creates defaults for all supplied cultures.</summary>
    public static async Task<string> DictionaryValue<TDefaults>(this UmbracoHelper helper, string key,
        TDefaults defaultValues, string? parentKey = null, bool create = false)
        where TDefaults : IReadOnlyDictionary<string, string>
    {
        var defaults = NormalizeDefaults(defaultValues);
        var culture = System.Globalization.CultureInfo.CurrentCulture.Name;
        defaults.TryGetValue(culture, out var defaultValue);
        var provider = Configuration.Resolver;
        if (provider == null) return defaultValue ?? string.Empty;
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetService<IDictionaryHelperService>();
        if (service == null) return defaultValue ?? string.Empty;
        if (create) await service.CreateDefaultValuesAsync(key, defaults, parentKey).ConfigureAwait(false);
        return await service.GetValueByKeyAndCultureAsync(key, culture, defaultValue, parentKey).ConfigureAwait(false);
    }

    /// <summary>Returns the current-culture value and optionally creates defaults for all supplied cultures.</summary>
    public static async Task<string> DictionaryValue<TDefaults>(this IDictionaryHelperService service, string key,
        TDefaults defaultValues, string? parentKey = null, bool create = false)
        where TDefaults : IReadOnlyDictionary<string, string>
    {
        var defaults = NormalizeDefaults(defaultValues);
        var culture = System.Globalization.CultureInfo.CurrentCulture.Name;
        defaults.TryGetValue(culture, out var defaultValue);
        if (create) await service.CreateDefaultValuesAsync(key, defaults, parentKey).ConfigureAwait(false);
        return await service.GetValueByKeyAndCultureAsync(key, culture, defaultValue, parentKey).ConfigureAwait(false);
    }

    internal static Dictionary<string, string> NormalizeDefaults(IReadOnlyDictionary<string, string> defaultValues)
    {
        ArgumentNullException.ThrowIfNull(defaultValues);
        var defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (culture, value) in defaultValues)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(culture);
            ArgumentNullException.ThrowIfNull(value);
            if (!defaults.TryAdd(culture, value))
                throw new ArgumentException($"Duplicate default culture '{culture}'.", nameof(defaultValues));
        }
        return defaults;
    }

    /// <summary>
    /// Returns the dictionary value for the key specified
    /// </summary>
    /// <param name="key">Dictionary key</param>
    /// <param name="defaultValue">Optional: If dictionary item is not found and has empty value then default value will be returned</param>
    /// <param name="parentKey">Optional: Key will be created as a child of the parent key.</param>
    /// <param name="create">Optional: If key does not exist it will be created. Requires default value.</param>
    /// <returns>Dictionary string value</returns>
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

    /// <summary>Formats a translation with name/value pairs using the current culture.</summary>
    public static Task<string> DictionaryFormat(this IDictionaryHelperService service, string key,
        ImmutableArray<(string Name, object? Value)> arguments, string? defaultValue = null, string? parentKey = null, bool create = false)
    {
        var namedArguments = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (name, value) in arguments.AsSpan())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            if (!namedArguments.TryAdd(name, value))
                throw new ArgumentException($"Duplicate argument name '{name}'.", nameof(arguments));
        }
        return service.DictionaryFormat(key, namedArguments, defaultValue, parentKey, create);
    }

    /// <summary>Formats a translation with named arguments using the current culture.</summary>
    public static Task<string> DictionaryFormat(this IDictionaryHelperService service, string key,
        IReadOnlyDictionary<string, object?> arguments, string? defaultValue = null, string? parentKey = null, bool create = false)
        => service.GetFormattedValueByKeyAndCultureAsync(key, System.Globalization.CultureInfo.CurrentCulture.Name, arguments, defaultValue, parentKey, create);
}
