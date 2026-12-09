namespace SmartFashionInventory.Entities;

public class Seller : BaseEntity
{
    private string _kullaniciAdi = string.Empty;
    private string _sifre = string.Empty;
    private string _adSoyad = string.Empty;

    public string KullaniciAdi
    {
        get => _kullaniciAdi;
        set => _kullaniciAdi = RequiredText(value, nameof(KullaniciAdi));
    }

    public string Sifre
    {
        get => _sifre;
        set => _sifre = RequiredText(value, nameof(Sifre));
    }

    public string AdSoyad
    {
        get => _adSoyad;
        set => _adSoyad = RequiredText(value, nameof(AdSoyad));
    }

    internal void Validate()
    {
        _kullaniciAdi = RequiredText(_kullaniciAdi, nameof(KullaniciAdi));
        _sifre = RequiredText(_sifre, nameof(Sifre));
        _adSoyad = RequiredText(_adSoyad, nameof(AdSoyad));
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
