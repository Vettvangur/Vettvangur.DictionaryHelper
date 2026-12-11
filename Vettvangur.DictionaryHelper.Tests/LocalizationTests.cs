using System.Globalization;
using DictionaryHelper.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using DictionaryItem = DictionaryHelper.Models.DictionaryItem;
using Xunit;

namespace DictionaryHelper.Tests;

public sealed class LocalizationTests : IDisposable
{
    private readonly IDictionaryItemService _items = Substitute.For<IDictionaryItemService>();
    private readonly ILanguageService _languages = Substitute.For<ILanguageService>();
    public LocalizationTests() => Reset();
    public void Dispose() => Reset();
    private static void Reset() { DictionaryCache.Entries.Clear(); DictionaryCache.Languages.Clear(); }
    private DictionaryService Service(DictionaryHelperOptions? options = null)
        => new(_items, _languages, Options.Create(options ?? new DictionaryHelperOptions()));
    private static DictionaryItem Seed(string key, string culture, string value, Guid parent = default)
    {
        var item = new DictionaryItem { Key = key, Culture = culture, Value = value, Id = Guid.NewGuid(), Parent = parent };
        DictionaryCache.Store(item);
        return item;
    }

    [Fact]
    public async Task Format_pairs_support_text_numbers_and_existing_dictionary_arguments()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            Seed("Welcome", "en-US", "Welcome back, {name}!");
            Seed("Cart", "en-US", "{name}: {count, plural, one {one item} other {# items}}");
            var service = Service();
            Assert.Equal("Welcome back, Anna!", await service.DictionaryFormat("Welcome", [("name", "Anna")]));
            Assert.Equal("Anna: 3 items", await service.DictionaryFormat("Cart", [("name", "Anna"), ("count", 3)]));
            Assert.Equal("Welcome back, Anna!", await service.DictionaryFormat("Welcome",
                new Dictionary<string, object?> { ["name"] = "Anna" }));
            Assert.Equal("Hello Anna", await service.DictionaryFormat("Missing", [("name", "Anna")], defaultValue: "Hello {name}"));
            Assert.Equal("Plain text", await service.DictionaryFormat("Missing", [], defaultValue: "Plain text"));
            Assert.Equal("Anna/Other", await service.DictionaryFormat("Missing", [("name", "Anna"), ("Name", "Other")], defaultValue: "{name}/{Name}"));
            await Assert.ThrowsAsync<ArgumentException>(() => service.DictionaryFormat("Welcome", [("name", "Anna"), ("name", "Other")]));
            await Assert.ThrowsAsync<ArgumentNullException>(() => service.DictionaryFormat("Welcome", null!));
            Assert.Empty(_items.ReceivedCalls());
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
    }

    [Fact]
    public async Task Fallback_is_opt_in_and_never_overrides_a_requested_translation()
    {
        Seed("Hello", "en-US", "Hello");
        Assert.Equal("Default", await Service().GetValueByKeyAndCultureAsync("Hello", "is-IS", "Default"));
        var configured = Service(new() { FallbackCultures = ["en-US"] });
        Assert.Equal("Hello", await configured.GetValueByKeyAndCultureAsync("Hello", "is-IS", "Default"));
        Seed("Hello", "is-IS", "Halló");
        Assert.Equal("Halló", await configured.GetValueByKeyAndCultureAsync("Hello", "is-IS", "Default"));
    }

    [Fact]
    public async Task Empty_translations_use_ordered_fallbacks_and_report_the_source_culture()
    {
        Seed("Hello", "is-IS", "");
        Seed("Hello", "da-DK", "");
        var english = Seed("Hello", "en-GB", "Hello");
        Seed("Hello", "en-US", "Global fallback");
        var service = Service(new()
        {
            CultureFallbacks = new(StringComparer.OrdinalIgnoreCase) { ["is-IS"] = ["da-DK", "en-GB"] },
            FallbackCultures = ["en-US"]
        });
        var item = await service.GetByKeyAndCultureAsync("Hello", "IS-is", "Default", create: true);
        Assert.Equal(english.Id, item!.Id);
        Assert.Equal("en-GB", item.Culture);
        Assert.Equal("Hello", item.Value);
        Assert.Equal("", DictionaryCache.Find("Hello", "is-IS")!.Value);
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public async Task Parent_cultures_precede_global_defaults_but_follow_explicit_fallbacks()
    {
        Seed("Hello", "en", "Neutral");
        Seed("Hello", "da-DK", "Explicit");
        Seed("Hello", "is-IS", "Global");
        var options = new DictionaryHelperOptions { UseParentCultures = true, FallbackCultures = ["is-IS"] };
        Assert.Equal("Neutral", await Service(options).GetValueByKeyAndCultureAsync("Hello", "en-AU"));
        options.CultureFallbacks["en-AU"] = ["da-DK"];
        Assert.Equal("Explicit", await Service(options).GetValueByKeyAndCultureAsync("Hello", "en-AU"));
    }

    [Fact]
    public async Task Duplicate_and_cyclic_configuration_does_not_recurse_or_repeat()
    {
        var options = new DictionaryHelperOptions
        {
            CultureFallbacks = new() { ["is-IS"] = ["IS-is", "en-US"], ["en-US"] = ["is-IS", "de-DE"] },
            FallbackCultures = ["EN-us", "is-IS"]
        };
        Assert.Equal(new[] { "is-IS", "en-US" }, new CultureFallbackPolicy(options).GetCultures("is-IS"));
        Seed("Hello", "de-DE", "Must not follow chained mappings");
        Assert.Equal("Default", await Service(options).GetValueByKeyAndCultureAsync("Hello", "is-IS", "Default"));
    }

    [Fact]
    public async Task Dotted_and_explicit_parent_reads_support_fallback_without_writes()
    {
        var parent = Seed("Global", "en-US", "");
        Seed("Hello", "en-US", "Hello", parent.Id);
        var service = Service(new() { FallbackCultures = ["en-US"] });
        Assert.Equal("Hello", await service.GetValueByKeyAndCultureAsync("Global.Hello", "is-IS", "Default"));
        Assert.Equal("Hello", await service.GetValueByKeyAndCultureAsync("Hello", "is-IS", "Default", "Global"));
        Assert.Equal("Default", await service.GetValueByKeyAndCultureAsync("Missing.Hello", "is-IS", "Default"));
        Assert.Empty(_items.ReceivedCalls());
    }

    [Fact]
    public void Options_bind_from_configuration_and_are_validated()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DictionaryHelper:UseParentCultures"] = "true",
            ["DictionaryHelper:CultureFallbacks:is-IS:0"] = "en-GB",
            ["DictionaryHelper:FallbackCultures:0"] = "en-US"
        }).Build();
        var services = new ServiceCollection();
        services.AddOptions<DictionaryHelperOptions>().Bind(config.GetSection(DictionaryHelperOptions.SectionName))
            .Validate(DictionaryHelperOptions.IsValid);
        services.AddSingleton(_items);
        services.AddSingleton(_languages);
        services.AddTransient<IDictionaryHelperService, DictionaryService>();
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<DictionaryHelperOptions>>().Value;
        Assert.True(options.UseParentCultures);
        Assert.Equal("en-GB", Assert.Single(options.CultureFallbacks["IS-is"]));
        Assert.IsType<DictionaryService>(provider.GetRequiredService<IDictionaryHelperService>());
        Assert.False(DictionaryHelperOptions.IsValid(new() { FallbackCultures = [""] }));
        Assert.Throws<ArgumentException>(() => Service(new() { FallbackCultures = [""] }));
    }

    [Fact]
    public async Task Parameters_are_substituted_without_modifying_the_template_or_reparsing_values()
    {
        const string template = "Hello, {name}!";
        Seed("Hello", "en-US", template);
        var service = Service();
        Assert.Equal("Hello, Ada!", await service.GetFormattedValueByKeyAndCultureAsync("Hello", "en-US", new Dictionary<string, object?> { ["name"] = "Ada" }));
        Assert.Equal("Hello, {count, plural, other {literal}}!", await service.GetFormattedValueByKeyAndCultureAsync("Hello", "en-US", new Dictionary<string, object?> { ["name"] = "{count, plural, other {literal}}" }));
        Assert.Equal(template, await service.GetValueByKeyAndCultureAsync("Hello", "en-US"));
    }

    [Theory]
    [InlineData(0, "No items")]
    [InlineData(1, "1 item")]
    [InlineData(2, "2 items")]
    [InlineData(21, "21 items")]
    public async Task English_plurals_support_exact_zero_and_cardinal_forms(int count, string expected)
    {
        Seed("Items", "en-US", "{count, plural, =0 {No items} one {# item} other {# items}}");
        Assert.Equal(expected, await Service().GetFormattedValueByKeyAndCultureAsync("Items", "en-US", new Dictionary<string, object?> { ["count"] = count }));
    }

    [Theory]
    [InlineData(1, "one")]
    [InlineData(11, "other")]
    [InlineData(21, "one")]
    [InlineData(22, "other")]
    public async Task Icelandic_plurals_use_the_language_rules(int count, string expected)
    {
        Seed("Items", "is-IS", "{count, plural, one {one} other {other}}");
        Assert.Equal(expected, await Service().GetFormattedValueByKeyAndCultureAsync("Items", "is-IS", new Dictionary<string, object?> { ["count"] = count }));
    }

    [Theory]
    [InlineData(0, "zero")]
    [InlineData(1, "one")]
    [InlineData(2, "two")]
    [InlineData(3, "few")]
    [InlineData(11, "many")]
    [InlineData(100, "other")]
    public async Task Arabic_supports_all_six_plural_categories(int count, string expected)
    {
        Seed("Items", "ar", "{count, plural, zero {zero} one {one} two {two} few {few} many {many} other {other}}");
        Assert.Equal(expected, await Service().GetFormattedValueByKeyAndCultureAsync("Items", "ar", new Dictionary<string, object?> { ["count"] = count }));
    }

    [Fact]
    public async Task Fallback_formatting_uses_the_template_language_and_defaults_use_the_requested_language()
    {
        const string pattern = "{count, plural, one {one} other {other}}";
        Seed("Items", "en-US", pattern);
        var args = new Dictionary<string, object?> { ["count"] = 21 };
        Assert.Equal("other", await Service(new() { FallbackCultures = ["en-US"] }).GetFormattedValueByKeyAndCultureAsync("Items", "is-IS", args));
        Assert.Equal("one", await Service().GetFormattedValueByKeyAndCultureAsync("Missing", "is-IS", args, pattern));
        Assert.Equal("", await Service().GetFormattedValueByKeyAndCultureAsync("Missing", "is-IS", args));
    }

    [Fact]
    public async Task Named_numbers_use_the_selected_culture_and_quotes_escape_literal_braces()
    {
        Seed("Price", "is-IS", "'{price}' = {price, number}");
        var value = 1234.5m;
        var actual = await Service().GetFormattedValueByKeyAndCultureAsync("Price", "is-IS", new Dictionary<string, object?> { ["price"] = value });
        Assert.StartsWith("{price} = ", actual);
        Assert.Contains(CultureInfo.GetCultureInfo("is-IS").NumberFormat.NumberDecimalSeparator, actual);
    }

    [Theory]
    [InlineData("Hello {name}")]
    [InlineData("{count, plural, one {one} other {other}")]
    public async Task Invalid_messages_and_missing_arguments_fail_with_key_context(string template)
    {
        Seed("Broken", "en-US", template);
        var error = await Assert.ThrowsAsync<FormatException>(() => Service().GetFormattedValueByKeyAndCultureAsync("Broken", "en-US", new Dictionary<string, object?>()));
        Assert.Contains("Broken", error.Message);
        Assert.Contains("en-US", error.Message);
        Assert.NotNull(error.InnerException);
    }

    [Fact]
    public async Task Creation_saves_only_the_raw_default_in_the_requested_culture()
    {
        const string pattern = "Hello, {name}!";
        DictionaryCache.Languages["is-IS"] = new Language("is-IS", "Icelandic");
        DictionaryCache.Languages["en-US"] = new Language("en-US", "English");
        _items.GetAsync(Arg.Any<string>()).Returns(Task.FromResult<IDictionaryItem?>(null));
        IDictionaryItem? saved = null;
        _items.CreateAsync(Arg.Any<IDictionaryItem>(), Guid.Empty).Returns(call =>
        {
            saved = call.Arg<IDictionaryItem>();
            saved.Key = Guid.NewGuid();
            return Task.FromResult(Attempt<IDictionaryItem, DictionaryItemOperationStatus>.Succeed(DictionaryItemOperationStatus.Success, saved));
        });
        var service = Service(new() { FallbackCultures = ["en-US"] });
        Assert.Equal("Hello, Ada!", await service.GetFormattedValueByKeyAndCultureAsync("New", "is-IS", new Dictionary<string, object?> { ["name"] = "Ada" }, pattern, create: true));
        Assert.Equal(pattern, saved!.Translations.Single(t => t.LanguageIsoCode == "is-IS").Value);
        Assert.Equal("", saved.Translations.Single(t => t.LanguageIsoCode == "en-US").Value);
        Assert.Equal(pattern, DictionaryCache.Find("New", "is-IS")!.Value);
    }

    [Fact]
    public async Task Fractional_counts_use_plural_rules_instead_of_integer_rounding()
    {
        Seed("Items", "en-US", "{count, plural, one {one} other {other}}");
        Assert.Equal("other", await Service().GetFormattedValueByKeyAndCultureAsync("Items", "en-US", new Dictionary<string, object?> { ["count"] = 1.5m }));
    }

    [Fact]
    public async Task Concurrent_formatting_does_not_mix_cultures_or_parameter_values()
    {
        Seed("Items", "en-US", "{name}: {count, plural, one {one} other {other}}");
        Seed("Items", "is-IS", "{name}: {count, plural, one {one} other {other}}");
        var service = Service();
        await Task.WhenAll(Enumerable.Range(0, 40).Select(i => Task.Run(async () =>
        {
            var culture = i % 2 == 0 ? "is-IS" : "en-US";
            var result = await service.GetFormattedValueByKeyAndCultureAsync("Items", culture, new Dictionary<string, object?> { ["name"] = i.ToString(CultureInfo.InvariantCulture), ["count"] = 21 });
            Assert.Equal($"{i}: {(i % 2 == 0 ? "one" : "other")}", result);
        })));
    }
}
