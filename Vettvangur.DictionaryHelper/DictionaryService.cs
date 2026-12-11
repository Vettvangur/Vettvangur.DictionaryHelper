#if NET8_0
using ILanguageService = Umbraco.Cms.Core.Services.ILocalizationService;
using IDictionaryItemService = Umbraco.Cms.Core.Services.ILocalizationService;
#endif
using System.Globalization;
using Jeffijoe.MessageFormat;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;
using DictionaryItem = DictionaryHelper.Models.DictionaryItem;

namespace DictionaryHelper;

public class DictionaryService : IDictionaryHelperService
{
    private readonly IDictionaryItemService _dictionaryItemService;
    private readonly ILanguageService _languageService;
    private readonly CultureFallbackPolicy _fallbackPolicy;
    public DictionaryService(IDictionaryItemService dictionaryItemService, ILanguageService languageService)
        : this(dictionaryItemService, languageService, Options.Create(new DictionaryHelperOptions())) { }

    public DictionaryService(IDictionaryItemService dictionaryItemService, ILanguageService languageService,
        IOptions<DictionaryHelperOptions> options)
    {
        _dictionaryItemService = dictionaryItemService;
        _languageService = languageService;
        _fallbackPolicy = new CultureFallbackPolicy(options.Value);
    }

    public IEnumerable<DictionaryItem> GetAll()
    {
        return DictionaryCache.Snapshot();
    }

    public bool KeyExist(string key)
    {
        return DictionaryCache.Snapshot().Any(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Seeds exact-culture defaults without using configured culture fallbacks.</summary>
    public async Task CreateDefaultValuesAsync(string key, IReadOnlyDictionary<string, string> defaultValues, string? parentKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (key.Split('.').Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Dictionary paths cannot contain empty segments.", nameof(key));
        var defaults = Extensions.NormalizeDefaults(defaultValues);
        // Validate every language before writing any defaults.
        if (defaults.Keys.Any(culture => !DictionaryCache.Languages.ContainsKey(culture)))
        {
            foreach (var language in await _languageService.GetAllAsync().ConfigureAwait(false))
                DictionaryCache.Languages[language.IsoCode] = language;
        }
        foreach (var culture in defaults.Keys)
            if (!DictionaryCache.Languages.ContainsKey(culture))
                throw new InvalidOperationException($"Dictionary language '{culture}' was not found.");

        foreach (var (culture, value) in defaults)
            await GetExactAsync(key, culture, value, parentKey, create: true).ConfigureAwait(false);
    }

    public DictionaryItem? GetDictionaryItem(string key)
        => DictionaryCache.Snapshot().FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    public IEnumerable<DictionaryItem> GetChildren(string key, string culture)
    {
        // Look up the root item by key and culture
        var rootItem = DictionaryCache.Find(key, culture);

        if (rootItem == null)
            return Enumerable.Empty<DictionaryItem>();

        // Find and return only the direct children of the root item that match the culture
        var children = DictionaryCache.Snapshot()
            .Where(x => x.Parent == rootItem.Id && x.Culture.Equals(culture, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return children;
    }

    public IEnumerable<DictionaryItem> GetDescendants(string key, string culture)
    {
        // Look up the root item by key and culture
        var rootItem = DictionaryCache.Find(key, culture);

        if (rootItem == null)
            return Enumerable.Empty<DictionaryItem>();

        // Read the cache once and group it by parent, so each level of the walk finds its
        // children directly instead of reading the whole cache again
        var childrenByParent = DictionaryCache.Snapshot()
            .Where(x => x.Culture.Equals(culture, StringComparison.OrdinalIgnoreCase))
            .ToLookup(x => x.Parent);

        // Use a queue to perform a breadth-first search for descendants
        var descendants = new List<DictionaryItem>();
        var itemsToProcess = new Queue<DictionaryItem>();
        itemsToProcess.Enqueue(rootItem);

        while (itemsToProcess.Any())
        {
            var currentItem = itemsToProcess.Dequeue();
            descendants.Add(currentItem);

            // Find all direct children of the current item that match the culture
            var children = childrenByParent[currentItem.Id];

            // Add children to the queue for further processing
            foreach (var child in children)
            {
                itemsToProcess.Enqueue(child);
            }
        }

        // Exclude the root item if only descendants are desired
        return descendants.Skip(1);
    }

    public IEnumerable<DictionaryItem> SearchByValueOrKey(string value)
    {
        return DictionaryCache.Snapshot().Where(x => x.Value.InvariantContains(value) || x.Key.InvariantContains(value));
    }

    // Bounded stripes coordinate transient service instances without retaining every key forever.
    private static readonly SemaphoreSlim[] CreationLocks = Enumerable.Range(0, 64)
        .Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public async Task<DictionaryItem?> GetByKeyAndCultureAsync(string key, string culture, string? defaultValue = null, string? parentKey = null, bool create = false)
    {
        ArgumentNullException.ThrowIfNull(culture);
        DictionaryItem? requested = null;
        foreach (var candidate in _fallbackPolicy.GetCultures(culture))
        {
            var item = await GetExactAsync(key, candidate, null, parentKey, create: false).ConfigureAwait(false);
            requested ??= item;
            if (!string.IsNullOrEmpty(item?.Value)) return item;
        }

        // Fallbacks are read-only. Only persist the caller's default in the requested culture
        // when no configured culture supplies a translation.
        if (create) return await GetExactAsync(key, culture, defaultValue, parentKey, create: true).ConfigureAwait(false);
        return requested?.WithValue(defaultValue ?? string.Empty);
    }

    /// <summary>Formats an ICU MessageFormat translation using the culture that supplied its template.</summary>
    public async Task<string> GetFormattedValueByKeyAndCultureAsync(string key, string culture,
        IReadOnlyDictionary<string, object?> arguments, string? defaultValue = null, string? parentKey = null, bool create = false)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var item = await GetByKeyAndCultureAsync(key, culture, defaultValue, parentKey, create).ConfigureAwait(false);
        var template = item?.Value ?? string.Empty;
        if (template.Length == 0) return string.Empty;
        var sourceCulture = CultureInfo.GetCultureInfo(item?.Culture ?? culture);
        try
        {
            // No global formatter state, unbounded parsed-template cache, or rendered-value cache.
            var formatter = new MessageFormatter(useCache: false);
            return formatter.FormatMessage(template, arguments, sourceCulture);
        }
        catch (Exception ex) when (ex is MessageFormatterException or FormatException or KeyNotFoundException or ArgumentException)
        {
            throw new FormatException($"Cannot format dictionary key '{key}' for culture '{sourceCulture.Name}'.", ex);
        }
    }

    private async Task<DictionaryItem?> GetExactAsync(string key, string culture, string? defaultValue = null, string? parentKey = null, bool create = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(culture);
        var keys = key.Split('.');
        if (keys.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Dictionary paths cannot contain empty segments.", nameof(key));

        Guid? parent = null;
        if (keys.Length == 1 && !string.IsNullOrEmpty(parentKey))
        {
            var parentItem = create
                ? await GetDictionaryItemAsync(parentKey, null, culture).ConfigureAwait(false)
                : FindParent(parentKey, culture, Guid.Empty);
            if (parentItem == null)
            {
                if (create) throw new InvalidOperationException($"Dictionary parent item '{parentKey}' was not found.");
                return Fallback(keys[^1], culture, defaultValue);
            }
            parent = parentItem.Id;
        }

        for (var i = 0; i < keys.Length; i++)
        {
            var final = i == keys.Length - 1;
            var item = create
                ? await GetOrCreateAsync(keys[i], parent, culture, final ? defaultValue : string.Empty,
                    allowDifferentParent: final && keys.Length > 1).ConfigureAwait(false)
                : final
                    // Umbraco dictionary keys are globally unique. Preserve the existing rule
                    // that a dotted path can reuse its final key even under another parent.
                    ? DictionaryCache.Find(keys[i], culture, keys.Length > 1 ? null : parent ?? Guid.Empty)
                    : FindParent(keys[i], culture, parent ?? Guid.Empty);
            if (item == null) return Fallback(keys[^1], culture, defaultValue);
            if (final)
                return string.IsNullOrEmpty(item.Value) ? item.WithValue(defaultValue ?? string.Empty) : item;
            parent = item.Id;
        }
        return Fallback(keys[^1], culture, defaultValue);
    }

    public async Task<string> GetValueByKeyAndCultureAsync(string key, string culture, string? defaultValue = null, string? parentKey = null, bool create = false)
        => (await GetByKeyAndCultureAsync(key, culture, defaultValue, parentKey, create).ConfigureAwait(false))?.Value ?? defaultValue ?? string.Empty;

    private static DictionaryItem? FindParent(string key, string culture, Guid parent)
        => DictionaryCache.Find(key, culture, parent)
            ?? DictionaryCache.Snapshot().FirstOrDefault(item => item.Parent == parent && item.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    private static DictionaryItem Fallback(string key, string culture, string? value)
        => new() { Key = key, Culture = culture, Value = value ?? string.Empty };

    private async Task<DictionaryItem?> GetOrCreateAsync(string key, Guid? parent, string culture, string? defaultValue, bool allowDifferentParent)
    {
        var gate = CreationLocks[(uint)StringComparer.OrdinalIgnoreCase.GetHashCode(key) % (uint)CreationLocks.Length];
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var item = await GetDictionaryItemAsync(key, parent, culture, allowDifferentParent).ConfigureAwait(false);
            if (item == null)
            {
                try
                {
                    item = await CreateDictionaryItemAsync(key, defaultValue, parent, culture).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Another server may have inserted the globally unique key after our lookup.
                    // Recover only if it now exists with an acceptable parent; otherwise preserve the failure.
                    item = await GetDictionaryItemAsync(key, parent, culture, allowDifferentParent).ConfigureAwait(false);
                    if (item == null) throw;
                }
            }
            if (item != null && string.IsNullOrEmpty(item.Value))
                item = await SetDefaultValueAsync(item, defaultValue, culture).ConfigureAwait(false);
            if (item != null) DictionaryCache.Store(item);
            return item;
        }
        finally { gate.Release(); }
    }

    private async Task<DictionaryItem?> GetDictionaryItemAsync(string key, Guid? parent, string culture, bool allowDifferentParent = false)
    {
        var parentId = parent ?? Guid.Empty;
        var cachedItem = DictionaryCache.Find(key, culture, allowDifferentParent ? null : parentId);

        if (cachedItem != null)
        {
            return cachedItem;
        }

        var item = await _dictionaryItemService.GetAsync(key).ConfigureAwait(false);

        if (item == null)
        {
            return null;
        }

        if (item.ParentId != parent && !allowDifferentParent)
        {
            throw new InvalidOperationException($"Dictionary item '{key}' exists under a different parent.");
        }

        var translation = item.Translations.FirstOrDefault(x => x.LanguageIsoCode.Equals(culture, StringComparison.OrdinalIgnoreCase));

        return new DictionaryItem
        {
            Id = item.Key,
            Key = item.ItemKey,
            Parent = item.ParentId ?? Guid.Empty,
            Culture = culture,
            Value = translation?.Value ?? string.Empty
        };
    }

    private async Task<DictionaryItem> SetDefaultValueAsync(DictionaryItem item, string? defaultValue, string culture)
    {
        if (string.IsNullOrEmpty(defaultValue))
        {
            return item;
        }

        var dictionaryItem = await _dictionaryItemService.GetAsync(item.Id).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Dictionary item '{item.Key}' was not found.");
        var translation = dictionaryItem.Translations.FirstOrDefault(x => x.LanguageIsoCode.Equals(culture, StringComparison.OrdinalIgnoreCase));

        if (translation == null)
        {
            DictionaryCache.Languages.TryGetValue(culture, out ILanguage? language);
            language ??= (await _languageService.GetAllAsync().ConfigureAwait(false))
                .FirstOrDefault(x => x.IsoCode.Equals(culture, StringComparison.OrdinalIgnoreCase));

            if (language == null)
            {
                throw new InvalidOperationException($"Dictionary language '{culture}' was not found.");
            }

            dictionaryItem.Translations = dictionaryItem.Translations
                .Append(new DictionaryTranslation(language, defaultValue))
                .ToList();
        }
        else
        {
            // A previous request/server may have filled this value since the cache read.
            if (!string.IsNullOrEmpty(translation.Value)) return item.WithValue(translation.Value);
            translation.Value = defaultValue;
        }

#if NET8_0
        _dictionaryItemService.Save(dictionaryItem);
#else
        var update = await _dictionaryItemService.UpdateAsync(dictionaryItem, Guid.Empty).ConfigureAwait(false);

        if (!update.Success)
        {
            throw new Exception($"Failed to update dictionary item. Key: {item.Key} Status: {update.Status}", update.Exception);
        }

#endif
        return item.WithValue(defaultValue);
    }

    private async Task<DictionaryItem?> CreateDictionaryItemAsync(string key, string? defaultValue, Guid? parent, string culture)
    {
        DictionaryCache.Languages.TryGetValue(culture, out ILanguage? language);

        if (language != null)
        {
            var dictItem = new Umbraco.Cms.Core.Models.DictionaryItem(parent, key);

            var translations = new List<DictionaryTranslation>();

            foreach (var la in DictionaryCache.Languages)
            {
                translations.Add(new DictionaryTranslation(
                    la.Value,
                    la.Key.Equals(culture, StringComparison.OrdinalIgnoreCase) ? defaultValue ?? "" : ""));
            }

            dictItem.Translations = translations;

#if NET8_0
            _dictionaryItemService.Save(dictItem);
            return new DictionaryItem
            {
                Culture = culture,
                Id = dictItem.Key,
                Key = key,
                Value = defaultValue ?? "",
                Parent = parent ?? Guid.Empty
            };
#else
            var dict = await _dictionaryItemService.CreateAsync(dictItem, Guid.Empty).ConfigureAwait(false);

            if (dict.Success)
            {
                var result = dict.Result;

                return new DictionaryItem()
                {
                    Culture = culture,
                    Id = result.Key,
                    Key = key,
                    Value = defaultValue ?? "",
                    Parent = parent ?? Guid.Empty
                };
            }

            throw new Exception($"Failed to create dictionary item. Key: {key} Status: {dict.Status.ToString()}", dict.Exception);

#endif
        }

        return null;
    }
}
