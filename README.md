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

The consolidated package is a prerelease while it depends on the Umbraco 19 release
candidate. After publishing, install it with:

```sh
dotnet add package Vettvangur.DictionaryHelper --prerelease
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

Releases now run from `main`. Release Please uses Conventional Commits and produces
`rc` prereleases until Umbraco 19 is stable. At that point, update `UmbracoNet11Version`
to the stable release, regenerate the lock file, and remove `versioning`,
`prerelease-type`, and `prerelease` from `.release-please-config.json`.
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

@await Dictionary.DictionaryValue("Global.Cart", "Cart")
@await Dictionary.GetValueByKeyAndCultureAsync("Global.Cart", "is-IS", "Karfa")
```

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

The old `Umbraco.DictionaryValue(...)` extension remains available but is deprecated.
Only that compatibility extension retains the startup resolver, and it resolves the
service inside a disposable DI scope. Prefer the injected interface for new code.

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
