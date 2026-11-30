namespace DictionaryHelper.Models;

public class DictionaryItem
{
    public string Key { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public string Culture { get; init; } = string.Empty;
    public Guid Id { get; init; }
    public Guid Parent { get; init; }
    internal DictionaryItem WithValue(string value) => new()
    {
        Key = Key, Value = value, Culture = Culture, Id = Id, Parent = Parent
    };
}
