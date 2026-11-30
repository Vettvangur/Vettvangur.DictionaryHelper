using DictionaryHelper.Models;
using NSubstitute;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Xunit;
using Item = DictionaryHelper.Models.DictionaryItem;
using CmsItem = Umbraco.Cms.Core.Models.DictionaryItem;

namespace DictionaryHelper.Tests;

public sealed class ServiceTests : IDisposable
{
    private readonly IDictionaryItemService _items = Substitute.For<IDictionaryItemService>();
    private readonly ILanguageService _languages = Substitute.For<ILanguageService>();
    private readonly DictionaryService _service;
    private readonly ILanguage _english = new Language("en-US", "English");

    public ServiceTests()
    {
        DictionaryCache.Entries.Clear();
        DictionaryCache.Languages.Clear();
        DictionaryCache.Languages["en-US"] = _english;
        _items.GetAsync(Arg.Any<string>()).Returns(Task.FromResult<IDictionaryItem?>(null));
        _items.GetAsync(Arg.Any<Guid>()).Returns(Task.FromResult<IDictionaryItem?>(null));
        _service = new DictionaryService(_items, _languages);
    }

    public void Dispose()
    {
        DictionaryCache.Entries.Clear();
        DictionaryCache.Languages.Clear();
    }

    private static Item Seed(string key, string value, Guid parent = default)
    {
        var item = new Item { Id = Guid.NewGuid(), Key = key, Value = value, Culture = "en-US", Parent = parent };
        DictionaryCache.Store(item);
        return item;
    }

    [Fact]
    public async Task Dotted_reads_resolve_every_parent_without_database_access()
    {
        var global = Seed("Global", "");
        var checkout = Seed("Checkout", "", global.Id);
        Seed("Pay", "Pay now", checkout.Id);
        Assert.Equal("Pay now", await _service.GetValueByKeyAndCultureAsync("global.checkout.pay", "EN-us"));
        Assert.Equal("fallback", await _service.GetValueByKeyAndCultureAsync("Wrong.Checkout.Pay", "en-US", "fallback"));
        Assert.Equal("fallback", await _service.GetValueByKeyAndCultureAsync("Global.Checkout.Missing", "en-US", "fallback"));
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public async Task Dotted_paths_reuse_the_global_final_key_for_reads_and_creation()
    {
        Seed("Global", "");
        Seed("Pay", "Existing root value");
        Assert.Equal("Existing root value", await _service.GetValueByKeyAndCultureAsync("Global.Pay", "en-US"));
        Assert.Equal("Existing root value", await _service.GetValueByKeyAndCultureAsync("Global.Pay", "en-US", "Default", create: true));
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public async Task Parent_folders_do_not_need_a_translation_in_the_requested_culture()
    {
        var folder = new Item { Id = Guid.NewGuid(), Key = "Global", Culture = "is-IS", Value = "" };
        DictionaryCache.Store(folder);
        Seed("Pay", "Pay now", folder.Id);
        Assert.Equal("Pay now", await _service.GetValueByKeyAndCultureAsync("Global.Pay", "en-US"));
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public async Task Read_fallbacks_do_not_change_cached_values_or_save_translations()
    {
        var parent = Seed("Global", "");
        var child = Seed("Empty", "", parent.Id);
        var result = await _service.GetByKeyAndCultureAsync("Global.Empty", "en-US", "First");
        Assert.Equal(child.Id, result!.Id);
        Assert.Equal("First", result.Value);
        Assert.Equal("Second", await _service.GetValueByKeyAndCultureAsync("Empty", "en-US", "Second", "Global"));
        Assert.Equal("", DictionaryCache.Find("Empty", "en-US")!.Value);
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public void Public_results_are_immutable_snapshots_and_cache_storage_is_not_public()
    {
        Seed("Hello", "Before");
        var snapshot = _service.GetAll();
        Seed("Hello", "After");
        Assert.Equal("Before", Assert.Single(snapshot).Value);
        Assert.Equal("After", _service.GetDictionaryItem("Hello")!.Value);
        Assert.Empty(typeof(DictionaryCache).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static));
        foreach (var property in typeof(Item).GetProperties())
            Assert.Contains(typeof(System.Runtime.CompilerServices.IsExternalInit), property.SetMethod!.ReturnParameter.GetRequiredCustomModifiers());
        Assert.IsAssignableFrom<IDictionaryHelperService>(_service);
    }

    [Fact]
    public async Task Concurrent_creation_across_service_instances_only_inserts_once()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _items.CreateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty).Returns(async call =>
        {
            entered.SetResult();
            await release.Task;
            var item = call.Arg<IDictionaryItem>();
            item.Key = Guid.NewGuid();
            return Attempt<IDictionaryItem, DictionaryItemOperationStatus>.Succeed(DictionaryItemOperationStatus.Success, item);
        });
        var first = _service.GetValueByKeyAndCultureAsync("Greeting", "en-US", "Hello", create: true);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var others = Enumerable.Range(0, 20).Select(_ => new DictionaryService(_items, _languages)
            .GetValueByKeyAndCultureAsync("GREETING", "en-US", "Other", create: true)).ToArray();
        release.SetResult();
        Assert.All(await Task.WhenAll(others.Prepend(first)).WaitAsync(TimeSpan.FromSeconds(5)), text => Assert.Equal("Hello", text));
        await _items.Received(1).CreateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Creation_conflicts_reload_the_winning_item(bool throws)
    {
        IDictionaryItem? winner = null;
        _items.GetAsync("Greeting").Returns(_ => Task.FromResult(winner));
        _items.CreateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty).Returns(_ =>
        {
            winner = new CmsItem(null, "Greeting") { Key = Guid.NewGuid(), Translations = new[] { new DictionaryTranslation(_english, "Winner") } };
            if (throws) throw new InvalidOperationException("Duplicate insert");
            return Task.FromResult(Attempt<IDictionaryItem, DictionaryItemOperationStatus>.Fail(default));
        });
        Assert.Equal("Winner", await _service.GetValueByKeyAndCultureAsync("Greeting", "en-US", "Loser", create: true));
        Assert.Equal(winner!.Key, _service.GetDictionaryItem("Greeting")!.Id);
    }

    [Fact]
    public async Task Unrelated_creation_errors_are_not_silenced_and_release_the_lock()
    {
        var failure = new InvalidOperationException("Database unavailable");
        _items.CreateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty).Returns(_ => Task.FromException<Attempt<IDictionaryItem, DictionaryItemOperationStatus>>(failure));
        for (var i = 0; i < 2; i++)
        {
            var caught = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.GetByKeyAndCultureAsync("Greeting", "en-US", "Hello", create: true).WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Same(failure, caught);
        }
    }

    [Fact]
    public async Task A_newer_translation_is_not_overwritten_by_a_stale_empty_cache_entry()
    {
        var cached = Seed("Greeting", "");
        var persisted = new CmsItem(null, "Greeting") { Key = cached.Id, Translations = new[] { new DictionaryTranslation(_english, "Editor value") } };
        _items.GetAsync(cached.Id).Returns(Task.FromResult<IDictionaryItem?>(persisted));
        Assert.Equal("Editor value", await _service.GetValueByKeyAndCultureAsync("Greeting", "en-US", "Default", create: true));
        await _items.DidNotReceive().UpdateAsync(Arg.Any<IDictionaryItem>(), Arg.Any<Guid>());
    }
}
