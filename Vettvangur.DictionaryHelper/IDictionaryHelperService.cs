using DictionaryHelper.Models;

namespace DictionaryHelper;

/// <summary>Reads immutable dictionary items and optionally creates missing keys and translations.</summary>
public interface IDictionaryHelperService
{
    IEnumerable<DictionaryItem> GetAll();
    bool KeyExist(string key);
    /// <summary>Creates missing keys and fills empty translations for the supplied cultures, preserving existing values.</summary>
    Task CreateDefaultValuesAsync(string key, IReadOnlyDictionary<string, string> defaultValues, string? parentKey = null);
    DictionaryItem? GetDictionaryItem(string key);
    IEnumerable<DictionaryItem> GetChildren(string key, string culture);
    IEnumerable<DictionaryItem> GetDescendants(string key, string culture);
    IEnumerable<DictionaryItem> SearchByValueOrKey(string value);
    Task<DictionaryItem?> GetByKeyAndCultureAsync(string key, string culture, string? defaultValue = null, string? parentKey = null, bool create = false);
    Task<string> GetValueByKeyAndCultureAsync(string key, string culture, string? defaultValue = null, string? parentKey = null, bool create = false);
    /// <summary>Formats an ICU template with named arguments and culture-specific plural rules.</summary>
    Task<string> GetFormattedValueByKeyAndCultureAsync(string key, string culture, IReadOnlyDictionary<string, object?> arguments, string? defaultValue = null, string? parentKey = null, bool create = false);
}
