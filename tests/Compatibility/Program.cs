using System.Reflection;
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
DictionaryCache._cache.Clear();
DictionaryCache._languages.Clear();
DictionaryCache._languages[language.IsoCode] = language;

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
Assert(DictionaryCache._cache["greeting-en-US"].Id == storedItem.Key, "Notification cached the translation identity.");
Assert(await service.GetValueByKeyAndCultureAsync("greeting", "en-US") == "Hello", "Cached translation could not be read.");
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
