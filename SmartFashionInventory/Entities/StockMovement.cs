namespace SmartFashionInventory.Entities;

public enum HareketTipi
{
    Giris = 1,
    Cikis = 2
}

public class StockMovement : BaseEntity
{
    private int _productId;
    private HareketTipi _hareketTipi = HareketTipi.Giris;
    private int _miktar;
    private decimal? _birimFiyat;
    private string? _aciklama;

    public Product Product { get; set; } = null!;

    public HareketTipi HareketTipi
    {
        get => _hareketTipi;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(HareketTipi), value, "Geçersiz hareket tipi.");
            }

            _hareketTipi = value;
        }
    }

    public int Miktar
    {
        get => _miktar;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Miktar), value, "Miktar sıfırdan büyük olmalıdır.");
            }

            _miktar = value;
        }
    }

    public decimal? BirimFiyat
    {
        get => _birimFiyat;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(BirimFiyat), value, "Değer negatif olamaz.");
            }

            _birimFiyat = value;
        }
    }

    public string? Aciklama
    {
        get => _aciklama;
        set => _aciklama = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public DateTime IslemTarihi { get; set; } = DateTime.UtcNow;

    public int ProductId
    {
        get => _productId;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ProductId), value, "ProductId sıfırdan büyük olmalıdır.");
            }

            _productId = value;
        }
    }

    internal void Validate()
    {
        if (_productId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ProductId), _productId, "ProductId sıfırdan büyük olmalıdır.");
        }

        if (_miktar <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Miktar), _miktar, "Miktar sıfırdan büyük olmalıdır.");
        }

        if (!Enum.IsDefined(_hareketTipi))
        {
            throw new ArgumentOutOfRangeException(nameof(HareketTipi), _hareketTipi, "Geçersiz hareket tipi.");
        }
    }
}
