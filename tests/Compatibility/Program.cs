using System.Reflection;
using Microsoft.Extensions.Options;
using DictionaryHelper;
using DictionaryService = DictionaryHelper.DictionaryService;
using Microsoft.Extensions.Logging.Abstractions;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
#if NET8_0
using ILanguageService = Umbraco.Cms.Core.Services.ILocalizationService;
using IDictionaryItemService = Umbraco.Cms.Core.Services.ILocalizationService;
#endif

var language = new Language("en-US", "English (United States)");
var storedItem = new Umbraco.Cms.Core.Models.DictionaryItem(null, "greeting")
{
    Key = Guid.NewGuid(),
    Translations = new[] { new DictionaryTranslation(language, "Hello") }
};
var languages = DispatchProxy.Create<ILanguageService, ServiceProxy>();
var items = DispatchProxy.Create<IDictionaryItemService, ServiceProxy>();
((ServiceProxy)(object)languages).Language = language;
var backend = (ServiceProxy)(object)items;
backend.Item = storedItem;
var service = new DictionaryService(items, languages);
DictionaryCache.Entries.Clear();
DictionaryCache.Languages.Clear();
DictionaryCache.Languages[language.IsoCode] = language;

// With an empty cache, dictionary tree lookup must use the version-specific API
// and return the existing translation rather than trying to create it again.
var value = await service.GetValueByKeyAndCultureAsync("greeting", "en-US", "Fallback", create: true);
Assert(value == "Hello", "Existing translation was not read from the Umbraco service.");

#if NET8_0
backend.Item = null;
var created = await service.GetByKeyAndCultureAsync("created", "en-US", "Created", create: true);
Assert(created?.Value == "Created" && backend.Saves == 1, "Umbraco 13 creation did not save the item.");
backend.Item = new Umbraco.Cms.Core.Models.DictionaryItem(null, "empty")
{
    Key = Guid.NewGuid(),
    Translations = new[] { new DictionaryTranslation(language, "") }
};
value = await service.GetValueByKeyAndCultureAsync("empty", "en-US", "Default", create: true);
Assert(value == "Default" && backend.Saves == 2, "Umbraco 13 default translation was not saved.");
#endif

// Notifications must cache the dictionary item's identity, not the translation's
// identity: parent/child traversal depends on this value on every version.
var cache = new DictionaryCache(languages, null!, NullLogger<DictionaryCache>.Instance);
var handlerType = typeof(DictionaryService).Assembly.GetType("DictionaryHelper.NotificationHandlers", throwOnError: true)!;
var handler = (INotificationAsyncHandler<DictionaryItemSavedNotification>)Activator.CreateInstance(
    handlerType, cache, null!, Activator.CreateInstance(typeof(NullLogger<>).MakeGenericType(handlerType))!)!;
await handler.HandleAsync(new DictionaryItemSavedNotification(new[] { storedItem }, new EventMessages()), CancellationToken.None);
Assert(DictionaryCache.Entries["greeting-en-US"].Id == storedItem.Key, "Notification cached the translation identity.");
Assert(await service.GetValueByKeyAndCultureAsync("greeting", "en-US") == "Hello", "Cached translation could not be read.");
// Read-only dotted lookups and defaults must behave identically on every target.
var folderId = Guid.NewGuid();
await cache.AddOrUpdateAsync("Global", folderId, "", null, "en-US");
await cache.AddOrUpdateAsync("Empty", Guid.NewGuid(), "", folderId, "en-US");
IDictionaryHelperService publicService = service;
// Collection expressions and dictionary defaults must compile on every supported SDK,
// without making the existing explicit-null overload ambiguous.
var currentCulture = System.Globalization.CultureInfo.CurrentCulture.Name;
if (!string.IsNullOrEmpty(currentCulture))
{
    Assert(await publicService.DictionaryValue("Missing", [(currentCulture, "Pairs")]) == "Pairs", "Pair defaults were not returned.");
    Assert(await publicService.DictionaryValue("Missing", new Dictionary<string, string> { [currentCulture] = "Dictionary" }) == "Dictionary", "Dictionary defaults were not returned.");
}
Assert(await publicService.DictionaryValue("Missing", null) == "", "Explicit null default changed behavior.");
Assert(await publicService.Value("Missing", null) == "", "Value alias has an ambiguous or changed null default.");
Assert(await publicService.Value("Missing", "Default") == "Default", "Value alias did not return its default.");
Assert(await publicService.Value("Missing", [("en-US", "Hello")]) ==
    await publicService.DictionaryValue("Missing", [("en-US", "Hello")]), "Value pair alias changed lookup behavior.");
Assert(await publicService.Value("Missing", new Dictionary<string, string> { ["en-US"] = "Hello" }) ==
    await publicService.DictionaryValue("Missing", new Dictionary<string, string> { ["en-US"] = "Hello" }), "Value dictionary alias changed lookup behavior.");
Assert(await publicService.Format("Missing", [("name", "Anna"), ("count", 3)], defaultValue: "{name}: {count}") == "Anna: 3", "Format pair alias failed.");
Assert(await publicService.Format("Missing", new Dictionary<string, object?> { ["name"] = "Anna" }, defaultValue: "Hello {name}") == "Hello Anna", "Format dictionary alias failed.");
Assert(await publicService.DictionaryFormat("Missing", [("name", "Anna"), ("count", 3)],
    defaultValue: "{name}: {count}") == "Anna: 3", "Format pair arguments were not substituted.");
Assert(await publicService.GetValueByKeyAndCultureAsync("Global.Empty", "en-US", "Fallback") == "Fallback", "Dotted lookup did not apply its fallback.");
Assert(publicService.GetDictionaryItem("Empty")!.Value == "", "Read fallback modified the cache.");
Assert(await publicService.GetValueByKeyAndCultureAsync("Global.greeting", "en-US", "Default") == "Hello", "Global final key was not reused.");

// Fallback and ICU plural support must also work with each Umbraco dependency set.
var localized = new DictionaryService(items, languages, Options.Create(new DictionaryHelperOptions { FallbackCultures = ["en-US"] }));
await cache.AddOrUpdateAsync("Count", Guid.NewGuid(), "{name}: {count, plural, one {one item} other {# items}}", null, "en-US");
var formatted = await localized.GetFormattedValueByKeyAndCultureAsync("Count", "is-IS", new Dictionary<string, object?> { ["name"] = "Cart", ["count"] = 21 });
Assert(formatted == "Cart: 21 items", "Fallback template did not use English plural rules.");
await cache.AddOrUpdateAsync("Count", Guid.NewGuid(), "{count, plural, one {one} other {other}}", null, "is-IS");
Assert(await localized.GetFormattedValueByKeyAndCultureAsync("Count", "is-IS", new Dictionary<string, object?> { ["count"] = 21 }) == "one", "Icelandic plural rules were not applied.");

Console.WriteLine($"Compatibility checks passed on {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

public class ServiceProxy : DispatchProxy
{
    public ILanguage? Language { get; set; }
    public IDictionaryItem? Item { get; set; }
    public int Saves { get; private set; }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "GetDictionaryItemByKey":
            case "GetDictionaryItemById":
                return Item;
            case "GetAsync":
                return Task.FromResult(Item);
            case "GetAllLanguages":
                return new[] { Language! }.AsEnumerable();
            case "GetAllAsync":
                return Task.FromResult(new[] { Language! }.AsEnumerable());
            case "Save":
                Saves++;
                return null;
            default:
                throw new NotSupportedException(method.Name);
        }
    }
}
