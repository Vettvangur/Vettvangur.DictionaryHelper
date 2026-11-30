using DictionaryHelper.Models;
using Umbraco.Cms.Infrastructure.Scoping;

namespace DictionaryHelper;

public class DictionaryRepository
{
    readonly IScopeProvider _scopeProvider;

    public DictionaryRepository(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public async Task<List<CmsDictionary>> GetAllKeysAsync(CancellationToken ct)
    {
        using (var scope = _scopeProvider.CreateScope())
        {
#if NET8_0
            ct.ThrowIfCancellationRequested();
            var data = await scope.Database.FetchAsync<CmsDictionary>().ConfigureAwait(false);
#else
            var data = await scope.Database.FetchAsync<CmsDictionary>(ct).ConfigureAwait(false);
#endif
            scope.Complete();

            return data;
        }
    }

    public async Task<List<CmsLanguageText>> GetAllTextAsync(CancellationToken ct)
    {
        using (var scope = _scopeProvider.CreateScope())
        {
#if NET8_0
            ct.ThrowIfCancellationRequested();
            var data = await scope.Database.FetchAsync<CmsLanguageText>().ConfigureAwait(false);
#else
            var data = await scope.Database.FetchAsync<CmsLanguageText>(ct).ConfigureAwait(false);
#endif
            scope.Complete();

            return data;
        }
    }
}
