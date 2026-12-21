using System.ComponentModel;
using System.Reflection;
namespace HuggingFaceRepositoryExplorer.Models;
public sealed class SortableBindingList<T> : BindingList<T>
{
    private bool _sorted;
    private ListSortDirection _direction;
    private PropertyDescriptor? _property;
    public SortableBindingList(IEnumerable<T> items) : base(items.ToList()) { }
    protected override bool SupportsSortingCore => true;
    protected override bool IsSortedCore => _sorted;
    protected override PropertyDescriptor? SortPropertyCore => _property;
    protected override ListSortDirection SortDirectionCore => _direction;
    protected override void ApplySortCore(PropertyDescriptor prop, ListSortDirection direction)
    {
        if (Items is not List<T> list) return;
        var comparer = Comparer<T>.Create((a,b) =>
        {
            object? av=GetSortValue(a,prop), bv=GetSortValue(b,prop);
            int result;
            if (av is null) result=bv is null?0:-1;
            else if (bv is null) result=1;
            else if (av is IComparable comparable) result=comparable.CompareTo(bv);
            else result=StringComparer.CurrentCultureIgnoreCase.Compare(av.ToString(),bv.ToString());
            return direction==ListSortDirection.Ascending?result:-result;
        });
        list.Sort(comparer); _property=prop; _direction=direction; _sorted=true; OnListChanged(new(ListChangedType.Reset,-1));
    }
    private static object? GetSortValue(T? item, PropertyDescriptor prop)
    {
        if (item is null) return null;

        // Size columns display formatted text, but must sort by their raw byte counts.
        if (string.Equals(prop.Name, "RepoSizeLabel", StringComparison.Ordinal))
        {
            var itemType = typeof(T);
            var sizeProperty = itemType.GetProperty("UsedStorage") ?? itemType.GetProperty("RepoSizeBytes");
            if (sizeProperty is not null) return sizeProperty.GetValue(item);
        }

        return prop.GetValue(item);
    }

    protected override void RemoveSortCore(){_sorted=false;_property=null;}
}