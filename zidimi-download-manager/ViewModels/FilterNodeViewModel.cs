using System.Collections.ObjectModel;
using System.Windows;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Localization;

namespace Zidimi.DownloadManager.ViewModels;

public sealed class FilterNodeViewModel : ObservableObject
{
    private readonly List<FilterNodeViewModel> _children = [];
    private string _label = string.Empty;
    private int _count;
    private bool _isExpanded = true;
    private bool _isSelected;
    private readonly string? _fixedLabel;

    public FilterNodeViewModel(string key, string labelKey, string iconKey, Func<DownloadItemViewModel, bool> match, int depth = 0, string? fixedLabel = null)
    {
        Key = key;
        LabelKey = labelKey;
        _fixedLabel = fixedLabel;
        IconKey = iconKey;
        Match = match;
        Depth = depth;
        Children = new ObservableCollection<FilterNodeViewModel>(_children);
    }

    public string Key { get; }

    public string LabelKey { get; }

    public string IconKey { get; }

    public Func<DownloadItemViewModel, bool> Match { get; }

    public int Depth { get; }

    public ObservableCollection<FilterNodeViewModel> Children { get; }

    public bool HasChildren => Children.Count > 0;

    /// <summary>Template tree arrow: "▾" when expanded, "▸" when collapsed, empty for leaves.</summary>
    public Thickness Indent => new(6 + Depth * 12, 0, 8, 0);

    public string Arrow => HasChildren ? (IsExpanded ? "▾" : "▸") : string.Empty;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(Arrow));
            }
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string Label
    {
        get => _label;
        private set => SetProperty(ref _label, value);
    }

    public int Count
    {
        get => _count;
        set
        {
            if (SetProperty(ref _count, value))
            {
                OnPropertyChanged(nameof(CountText));
            }
        }
    }

    public string CountText => Count > 0 ? Count.ToString() : string.Empty;

    public void RefreshLabel(LocalizationManager loc) => Label = _fixedLabel ?? loc[LabelKey];

    public void AddChild(FilterNodeViewModel child)
    {
        Children.Add(child);
        OnPropertyChanged(nameof(HasChildren));
        OnPropertyChanged(nameof(Arrow));
    }

    public IEnumerable<FilterNodeViewModel> SelfAndDescendants()
    {
        yield return this;

        foreach (var child in Children)
        {
            foreach (var descendant in child.SelfAndDescendants())
            {
                yield return descendant;
            }
        }
    }
}
