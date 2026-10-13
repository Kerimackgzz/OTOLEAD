namespace LeadDiscovery.Web.ViewModels.Common;

/// <summary>Etiket düzenleyici bileşeni (_TagEditor) girdisi. <see cref="Name"/> form alanı adıdır.</summary>
public sealed record TagEditorViewModel(
    string Name,
    string Label,
    string Help,
    string Placeholder,
    string Value,
    IReadOnlyList<string> Suggested,
    bool TrackOrigin = false);
