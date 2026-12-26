namespace Tesselware.FocusGuard.ViewModels;

public sealed class NavigationItem : ObservableObject
{
    private bool _isSelected;

    public NavigationItem(string key, string label, string glyph)
    {
        Key = key;
        Label = label;
        Glyph = glyph;
    }

    public string Key { get; }
    public string Label { get; }
    public string Glyph { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
