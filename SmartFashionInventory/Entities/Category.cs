namespace SmartFashionInventory.Entities;

public class Category : BaseEntity
{
    private string _ad = string.Empty;
    private string? _aciklama;

    public string Ad
    {
        get => _ad;
        set => _ad = RequiredText(value, nameof(Ad));
    }

    public string? Aciklama
    {
        get => _aciklama;
        set => _aciklama = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public ICollection<Product> Products { get; set; } = new List<Product>();

    internal void Validate()
    {
        _ad = RequiredText(_ad, nameof(Ad));
    }

    private static string RequiredText(string? value, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Değer boş bırakılamaz.", propertyName);
        }

        return value.Trim();
    }
}
