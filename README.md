# Umbraco DictionaryHelper

All supported Umbraco versions are maintained together on `main`, using one
`Vettvangur.DictionaryHelper` NuGet package and shared source code.

| Umbraco | Package asset | Minimum Umbraco dependency |
| --- | --- | --- |
| 13 | .NET 8 (`net8.0`) | 13.13.0 |
| 17 | .NET 10 (`net10.0`) | 17.0.2 |
| 18 | .NET 10 (`net10.0`) | Built against 17; also compiled against 18.3.1 in CI |
| 19 (preview) | .NET 11 (`net11.0`) | 19.0.0-rc2 |

NuGet selects the assembly for the application's target framework. Use the framework
listed above for each Umbraco major. Do not install multiple DictionaryHelper packages.
The namespace remains `DictionaryHelper`; the shared service and helper API is asynchronous
on every supported version. When migrating from the older synchronous package, add
`await` to helper calls and use `GetValueByKeyAndCultureAsync` on the service.
The legacy backoffice dictionary search tree is available only on Umbraco 13.

The package uses stable release versions. Umbraco 19 support remains preview while
its dependency is a release candidate. Install version 6.0.0 with:

```sh
dotnet add package Vettvangur.DictionaryHelper --version 6.0.0
```

### Build and release

Install the .NET 8, 10, and 11 SDKs, then run:

```sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet pack -c Release --no-build -o ./artifacts
```

The regression checks exercise service lookup, Umbraco 13 saves, and notification
cache identity on each target:

```sh
for framework in net8.0 net10.0 net11.0; do
  dotnet run --project tests/Compatibility -c Release -f "$framework"
done
```

To compile the shared .NET 10 asset against Umbraco 18:

```sh
dotnet restore --force-evaluate -p:UmbracoNet10Version=18.3.1
dotnet build -c Release --no-restore -p:UmbracoNet10Version=18.3.1 -p:GeneratePackageOnBuild=false
# Return the dependency lock file to the default package dependencies afterwards.
dotnet restore --force-evaluate
```

Releases run from `main`. Release Please uses Conventional Commits and produces
stable package versions. The .NET 11 asset currently references Umbraco 19 RC2;
NuGet reports NU5104 when packing this stable package with that preview dependency.
When Umbraco 19 is stable, update `UmbracoNet11Version` and regenerate the lock file.
Manual workflow runs build and pack by default; publishing requires selecting
`publish` on `main`.

All dictionary items are fetched and inserted into concurrency dictionary cache on start up and will be accessible with an extension on Umbraco helper.

Dictionary items can be created automaticly under specific parent key or by using namespacing to create a tree.

### Available on Nuget
[Click here to go to nuget project page](https://www.nuget.org/packages/Vettvangur.DictionaryHelper/)

### Recommended: inject the dictionary service

```cshtml
@using DictionaryHelper
@inject IDictionaryHelperService Dictionary

@await Dictionary.Value("Global.Cart", "Cart")
@await Dictionary.GetValueByKeyAndCultureAsync("Global.Cart", "is-IS", "Karfa")
```

Put the `@using` and `@inject` directives in `_ViewImports.cshtml` to make the service
available throughout your views. The short `Value` and `Format` aliases support the
same arguments as `DictionaryValue` and `DictionaryFormat`; both naming styles remain supported.

```cshtml
@await Dictionary.Value("Cart.Title", [("is-IS", "Karfa"), ("en-US", "Cart")], create: true)
@await Dictionary.Format("Welcome", [("name", Model.Name)])
```

`Value` also accepts a culture-to-value dictionary, and `Format` also accepts an
argument dictionary. Both aliases retain the `parentKey` and `create` options;
single-value `Value` and both `Format` overloads also accept `defaultValue`.

The interface can also be injected into controllers and application services. Its methods
do not depend on the legacy static service resolver.

Dotted reads walk the parent folders even with `create: false`. As with creation,
the final key may reuse an existing globally unique Umbraco dictionary key under
another parent. Missing ancestors return the fallback when creation is disabled.
Parent folders do not need a translation in the requested culture.

Empty translations return the supplied default without changing the cache or database.
With `create: true`, missing keys and empty translations can be persisted. Concurrent
creation is coordinated per key within the process; if another server wins an insert,
the existing item is reloaded. Other creation failures are propagated.

**API migration:** returned `DictionaryItem` objects now have init-only properties,
and `DictionaryCache._cache` / `_languages` are no longer public. Use the service's
read methods instead of modifying shared cache objects. Construct new items with object
initializers when needed. These changes require recompilation of callers that used
setters or accessed the cache fields directly.

The `Umbraco.DictionaryValue(...)` extension remains supported without obsolete warnings.
Only that compatibility extension retains the startup resolver, and it resolves the
service inside a disposable DI scope. Prefer the injected interface for new code.

### Defaults for multiple cultures

Pass culture/value pairs (C# 12 or later) to create defaults in one call:

```cshtml
@await Umbraco.DictionaryValue("Package.Package_Gallery",
[
    ("is-IS", "Halló"),
    ("en-US", "Hello")
], create: true)
```

A culture-to-value dictionary is also supported:

```cshtml
@await Umbraco.DictionaryValue("Package.Package_Gallery", new Dictionary<string, string>
{
    { "is-IS", "Halló" },
    { "en-US", "Hello" }
}, create: true)
```

The same overload is available on the injected `IDictionaryHelperService`:
`await Dictionary.DictionaryValue(key, defaultValues, create: true)`.
It returns the current culture's translation. With `create: true`, all supplied
cultures are seeded, even when a configured fallback already has a value. Existing
nonempty translations are preserved. Dotted keys and `parentKey` work as usual.
Culture codes are case-insensitive and must exist in Umbraco; duplicate codes and
unknown languages are rejected before saving. Saves run sequentially, so a database
failure can leave earlier cultures saved; retrying preserves those values.

With `create: false` (the default), no values are saved, and only the current culture's
supplied default is used after the normal translation/fallback lookup. An omitted
current culture uses the normal lookup without a supplied default.
To seed values without returning a translation, call
`await Dictionary.CreateDefaultValuesAsync(key, defaultValues)`.

### Configurable culture fallback

Fallback is opt-in. Configure it in `appsettings.json`:

```json
{
  "DictionaryHelper": {
    "CultureFallbacks": {
      "is-IS": ["en-GB", "en-US"]
    },
    "UseParentCultures": true,
    "FallbackCultures": ["en-US"]
  }
}
```

Lookups try these candidates in order:

1. The requested culture.
2. Its explicitly configured `CultureFallbacks` list.
3. Its neutral parent cultures when `UseParentCultures` is enabled, such as `en-AU` → `en`.
4. The global `FallbackCultures` list.
5. The caller's default, or an empty string.

Missing and empty translations continue to the next candidate. Whitespace-only values
are treated as intentional translations. Culture matching is case-insensitive, duplicates
are skipped, and per-culture lists are not recursively expanded. Invalid configuration
fails options validation at application startup. No fallback is assumed from Umbraco's
default language; list the desired languages explicitly.

These settings apply to `GetByKeyAndCultureAsync`, `GetValueByKeyAndCultureAsync`, and
the formatting API. Collection/search methods continue to return the actual cached items.
A returned item's `Culture` identifies the language that supplied the text. Fallback
values are never copied to the requested culture or saved to Umbraco. Even with
`create: true`, an available fallback is returned without writing. If all candidates
are missing/empty, creation stores only the caller's default in the requested culture.

For code-based overrides, use `services.PostConfigure<DictionaryHelperOptions>(...)`.
The existing two-argument `DictionaryService` constructor retains exact-culture behavior;
DI uses the constructor accepting `IOptions<DictionaryHelperOptions>`.

### Named parameters and plural forms

Store an ICU MessageFormat template as the dictionary value. Formatting is explicit:
ordinary lookup methods return the original text, so existing braces in translations
are not interpreted unexpectedly.

For a `Welcome` item, store:

```text
Welcome back, {name}!
```

```csharp
var text = await dictionary.GetFormattedValueByKeyAndCultureAsync(
    "Welcome", "en-US",
    new Dictionary<string, object?> { ["name"] = "Anna" });
// Welcome back, Anna!
```

For a `CartCount` item, store a separate template in each language, for example:

```text
English:   {count, plural, =0 {Your cart is empty} one {# item in your cart} other {# items in your cart}}
Icelandic: {count, plural, =0 {Karfan er tóm} one {# vara í körfunni} other {# vörur í körfunni}}
```

```csharp
var text = await dictionary.GetFormattedValueByKeyAndCultureAsync(
    "CartCount", "is-IS",
    new Dictionary<string, object?> { ["count"] = 21 });
// 21 vara í körfunni
```

`count` must be numeric, not a localized numeric string. Categories such as `one`,
`two`, `few`, `many`, and `other` follow the template language's CLDR plural rules;
`=0` is an exact-number override. Include `other` in plural templates. English and
Icelandic choose different forms for 21. If the selected template comes from an
English fallback, it uses English plural rules and number/date formatting.

In Razor, the injected service also has a current-culture shorthand:

```cshtml
@await Dictionary.DictionaryFormat("Welcome", [("name", "Anna")])
@await Dictionary.DictionaryFormat("CartCount", [("count", 3)])
```

The pair syntax requires C# 12 or later. You can mix text and numeric arguments,
for example `[("name", "Anna"), ("count", 3)]`. Argument names are case-sensitive;
duplicate names are rejected. The existing `IReadOnlyDictionary<string, object?>`
argument option remains supported. Both forms accept `defaultValue`, `parentKey`,
and `create` as before.

Named numbers can use `{amount, number}`. Quote literal braces with apostrophes,
for example `'{name}'` displays `{name}`; doubled apostrophes display one apostrophe.
Argument names are case-sensitive. Arguments are substituted as values and are not reparsed as templates. Returned
strings receive Razor's normal encoding; this API does not return HTML markup objects.

The optional `defaultValue` is also a template. With `create: true`, only that raw
pattern is saved, never a rendered string containing a user's name or count. Rendered
results do not replace cached templates. Missing arguments or malformed templates
throw `FormatException` containing the key and source culture, with the underlying
formatter error as the inner exception.

Formatting uses [MessageFormat](https://github.com/jeffijoe/messageformat.net) 8.0.0.

### Legacy usage with Umbraco helper:



#### Fetches the value of the dictionary item. Returns empty string if not found.

```
@using DictionaryHelper;

@await Umbraco.DictionaryValue("key") //Fetches the value of the dictionary item. Returns empty string if not found.

```

#### Fetches the value of the dictionary item. Returns the default value if value is empty or key not found.

```
@await Umbraco.DictionaryValue("key", "Default value")

```

#### Fetches the value of the dictionary item. Returns the default value if value is empty or key not found and will create the dictionary item with the default value if the key is not found.

```
@await Umbraco.DictionaryValue("key", "Default value", null, true)

```

#### Creates the dictionary key if not found as a child on the parent key.

```
@await Umbraco.DictionaryValue("key", "Default value", "parentKey", true)

```

#### Checks if any of the keys are existing and creates them if not found. With this approach the developer does not have to create the tree in the backoffice and its easy to know where the keys are located.

```
@await Umbraco.DictionaryValue("root.child.key", "Default value", null, true)

```

"root.child.key" Will be created as:

    - root
        - child
            - key


### Example of usage with service:

```
using DictionaryHelper;

@await Service.GetValueByKeyAndCultureAsync("key", "en-GB")

```
