namespace SmartFashionInventory.Entities;

public class Product : BaseEntity
{
    private string _ad = string.Empty;
    private string _marka = string.Empty;
    private string _beden = string.Empty;
    private string _renk = string.Empty;
    private int _kategoriId;
    private decimal _alisFiyati;
    private decimal _satisFiyati;
    private int _stokAdedi;
    private int _kritikStokEsigi;

    public string Ad
    {
        get => _ad;
        set => _ad = RequiredText(value, nameof(Ad));
    }

    // StockCode is kept as the database column name for compatibility with the existing InitialCreate migration.
    public string Marka
    {
        get => _marka;
        set => _marka = RequiredText(value, nameof(Marka));
    }

    public int KategoriId
    {
        get => _kategoriId;
        set => _kategoriId = Positive(value, nameof(KategoriId));
    }

    public Category Category { get; set; } = null!;

    public string Beden
    {
        get => _beden;
        set => _beden = RequiredText(value, nameof(Beden));
    }

    public string Renk
    {
        get => _renk;
        set => _renk = RequiredText(value, nameof(Renk));
    }

    public decimal AlisFiyati
    {
        get => _alisFiyati;
        set => _alisFiyati = NonNegative(value, nameof(AlisFiyati));
    }

    public decimal SatisFiyati
    {
        get => _satisFiyati;
        set => _satisFiyati = NonNegative(value, nameof(SatisFiyati));
    }

    public int StokAdedi
    {
        get => _stokAdedi;
        set => _stokAdedi = NonNegative(value, nameof(StokAdedi));
    }

    public int KritikStokEsigi
    {
        get => _kritikStokEsigi;
        set => _kritikStokEsigi = NonNegative(value, nameof(KritikStokEsigi));
    }

    public bool IsLowStock => StokAdedi <= KritikStokEsigi;

    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    internal void Validate()
    {
        _ad = RequiredText(_ad, nameof(Ad));
        _marka = RequiredText(_marka, nameof(Marka));
        _beden = RequiredText(_beden, nameof(Beden));
        _renk = RequiredText(_renk, nameof(Renk));
        _kategoriId = Positive(_kategoriId, nameof(KategoriId));
        _alisFiyati = NonNegative(_alisFiyati, nameof(AlisFiyati));
        _satisFiyati = NonNegative(_satisFiyati, nameof(SatisFiyati));
        _stokAdedi = NonNegative(_stokAdedi, nameof(StokAdedi));
        _kritikStokEsigi = NonNegative(_kritikStokEsigi, nameof(KritikStokEsigi));
    }

    private static string RequiredText(string? value, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Değer boş bırakılamaz.", propertyName);
        }

        return value.Trim();
    }

    private static int Positive(int value, string propertyName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(propertyName, value, "Değer sıfırdan büyük olmalıdır.");
        }

        return value;
    }

    private static int NonNegative(int value, string propertyName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(propertyName, value, "Değer negatif olamaz.");
        }

        return value;
    }

    private static decimal NonNegative(decimal value, string propertyName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(propertyName, value, "Değer negatif olamaz.");
        }

        return value;
    }
}
