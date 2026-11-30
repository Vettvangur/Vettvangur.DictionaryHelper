using DictionaryHelper.Models;

namespace DictionaryHelper;

/// <summary>Reads immutable dictionary items and optionally creates missing keys and translations.</summary>
public interface IDictionaryHelperService
{
    IEnumerable<DictionaryItem> GetAll();
    bool KeyExist(string key);
    DictionaryItem? GetDictionaryItem(string key);
    IEnumerable<DictionaryItem> GetChildren(string key, string culture);
    IEnumerable<DictionaryItem> GetDescendants(string key, string culture);
    IEnumerable<DictionaryItem> SearchByValueOrKey(string value);
    Task<DictionaryItem?> GetByKeyAndCultureAsync(string key, string culture, string? defaultValue = null, string? parentKey = null, bool create = false);
    Task<string> GetValueByKeyAndCultureAsync(string key, string culture, string? defaultValue = null, string? parentKey = null, bool create = false);
}
