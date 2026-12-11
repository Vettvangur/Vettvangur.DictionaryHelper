using System.Globalization;
using DictionaryHelper;
using Microsoft.Extensions.Options;
using NSubstitute;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Web.Common;
using Xunit;

namespace DictionaryHelper.Tests;

public sealed class MultiCultureDefaultsTests : IDisposable
{
    private readonly IDictionaryItemService _items = Substitute.For<IDictionaryItemService>();
    private readonly ILanguageService _languages = Substitute.For<ILanguageService>();
    private readonly Dictionary<string, IDictionaryItem> _stored = new(StringComparer.OrdinalIgnoreCase);
    private readonly IDictionaryHelperService _service;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public MultiCultureDefaultsTests()
    {
        DictionaryCache.Entries.Clear();
        DictionaryCache.Languages.Clear();
        ILanguage[] languages = [new Language("en-US", "English"), new Language("is-IS", "Icelandic")];
        foreach (var language in languages) DictionaryCache.Languages[language.IsoCode] = language;
        _languages.GetAllAsync().Returns(Task.FromResult(languages.AsEnumerable()));
        _items.GetAsync(Arg.Any<string>()).Returns(call => Task.FromResult(_stored.GetValueOrDefault(call.Arg<string>())));
        _items.GetAsync(Arg.Any<Guid>()).Returns(call => Task.FromResult(_stored.Values.FirstOrDefault(x => x.Key == call.Arg<Guid>())));
        _items.CreateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty).Returns(call =>
        {
            var item = call.Arg<IDictionaryItem>();
            item.Key = Guid.NewGuid();
            _stored.Add(item.ItemKey, item);
            return Task.FromResult(Attempt<IDictionaryItem, DictionaryItemOperationStatus>.Succeed(DictionaryItemOperationStatus.Success, item));
        });
        _items.UpdateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty).Returns(call =>
            Task.FromResult(Attempt<IDictionaryItem, DictionaryItemOperationStatus>.Succeed(DictionaryItemOperationStatus.Success, call.Arg<IDictionaryItem>())));
        _service = new DictionaryService(_items, _languages,
            Options.Create(new DictionaryHelperOptions { FallbackCultures = ["en-US"] }));
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("is-IS");
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        DictionaryCache.Entries.Clear();
        DictionaryCache.Languages.Clear();
    }

    [Fact]
    public async Task Pairs_create_all_cultures_in_a_dotted_path_and_dictionary_retry_preserves_values()
    {
        Assert.Equal("Halló", await _service.DictionaryValue("Package.Package_Gallery",
            [("en-US", "Hello"), ("is-IS", "Halló")], create: true));
        Assert.Equal(2, _stored.Count);
        var gallery = _stored["Package_Gallery"];
        Assert.Equal(_stored["Package"].Key, gallery.ParentId);
        Assert.Equal("Hello", gallery.Translations.Single(t => t.LanguageIsoCode == "en-US").Value);
        Assert.Equal("Halló", gallery.Translations.Single(t => t.LanguageIsoCode == "is-IS").Value);
        Assert.Equal("Halló", await _service.DictionaryValue("Package.Package_Gallery",
            new Dictionary<string, string> { ["IS-is"] = "Changed", ["en-US"] = "Changed" }, create: true));
        await _items.Received(2).CreateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty);
        await _items.Received(1).UpdateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty);
    }

    [Fact]
    public async Task Dictionary_creation_fills_empty_translations_with_explicit_parent()
    {
        await _service.CreateDefaultValuesAsync("Package", new Dictionary<string, string> { ["en-US"] = "" });
        await _service.DictionaryValue("Gallery", new Dictionary<string, string> { ["en-US"] = "Hello" }, "Package", create: true);
        Assert.Equal("Halló", await _service.DictionaryValue("Gallery", [("is-IS", "Halló")], "Package", create: true));
        Assert.Equal(_stored["Package"].Key, _stored["Gallery"].ParentId);
    }

    [Fact]
    public async Task Read_only_defaults_are_case_insensitive_and_do_not_save()
    {
        Assert.Equal("Halló", await _service.DictionaryValue("Missing", [("IS-is", "Halló"), ("en-US", "Hello")]));
        Assert.Equal("Halló", await _service.DictionaryValue("Missing", new Dictionary<string, string> { ["IS-is"] = "Halló" }));
        Assert.Equal("", await _service.DictionaryValue("Missing", [("en-US", "Hello")]));
        Assert.Equal("", await _service.DictionaryValue("Missing", null));
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public async Task Invalid_cultures_are_rejected_before_any_writes()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DictionaryValue("Missing",
            [("en-US", "Hello"), ("fr-FR", "Bonjour")], create: true));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.DictionaryValue("Missing",
            [("en-US", "Hello"), ("EN-us", "Other")], create: true));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.DictionaryValue("Missing",
            new Dictionary<string, string> { ["en-US"] = "Hello", ["EN-us"] = "Other" }, create: true));
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public async Task Legacy_helper_accepts_both_forms_and_existing_null_default_calls()
    {
        // With no startup resolver, the legacy helper returns the current culture's default.
        UmbracoHelper helper = null!;
        Assert.Equal("Halló", await helper.DictionaryValue("Missing", [("is-IS", "Halló")], create: true));
        Assert.Equal("Halló", await helper.DictionaryValue("Missing", new Dictionary<string, string> { ["is-IS"] = "Halló" }));
        Assert.Equal("", await helper.DictionaryValue("Missing", null));
    }
}
