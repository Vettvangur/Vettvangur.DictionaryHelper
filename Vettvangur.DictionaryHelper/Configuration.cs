namespace DictionaryHelper;

internal class Configuration
{
    // Compatibility bridge for the obsolete UmbracoHelper extension only.
    public static IServiceProvider? Resolver { get; internal set; }
}
