using System.Globalization;

namespace DictionaryHelper;

/// <summary>Opt-in translation fallback settings. Empty defaults preserve exact-culture lookups.</summary>
public sealed class DictionaryHelperOptions
{
    public const string SectionName = "DictionaryHelper";

    /// <summary>Ordered fallbacks for a requested culture. These lists are not recursively expanded.</summary>
    public Dictionary<string, string[]> CultureFallbacks { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Try neutral parent cultures after the culture-specific fallbacks.</summary>
    public bool UseParentCultures { get; set; }

    /// <summary>Ordered fallbacks used after culture-specific and parent cultures.</summary>
    public string[] FallbackCultures { get; set; } = [];

    internal static bool IsValid(DictionaryHelperOptions options)
    {
        if (options.CultureFallbacks == null || options.FallbackCultures == null) return false;
        try
        {
            foreach (var pair in options.CultureFallbacks)
            {
                ValidateCulture(pair.Key);
                if (pair.Value == null) return false;
                foreach (var culture in pair.Value) ValidateCulture(culture);
            }
            foreach (var culture in options.FallbackCultures) ValidateCulture(culture);
            return true;
        }
        catch (ArgumentException) { return false; }
    }

    private static void ValidateCulture(string culture)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(culture);
        _ = CultureInfo.GetCultureInfo(culture);
    }
}

internal sealed class CultureFallbackPolicy
{
    private readonly Dictionary<string, string[]> _perCulture;
    private readonly string[] _global;
    private readonly bool _parents;

    public CultureFallbackPolicy(DictionaryHelperOptions options)
    {
        if (!DictionaryHelperOptions.IsValid(options))
            throw new ArgumentException("Dictionary fallback settings must contain valid, non-empty culture names.", nameof(options));
        _perCulture = options.CultureFallbacks.ToDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        _global = options.FallbackCultures.ToArray();
        _parents = options.UseParentCultures;
    }

    public IEnumerable<string> GetCultures(string requested)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { requested };
        yield return requested;
        if (_perCulture.TryGetValue(requested, out var cultures))
            foreach (var culture in cultures)
                if (seen.Add(culture)) yield return culture;
        if (_parents)
        {
            var parent = CultureInfo.GetCultureInfo(requested).Parent;
            while (!string.IsNullOrEmpty(parent.Name))
            {
                if (seen.Add(parent.Name)) yield return parent.Name;
                parent = parent.Parent;
            }
        }
        foreach (var culture in _global)
            if (seen.Add(culture)) yield return culture;
    }
}
