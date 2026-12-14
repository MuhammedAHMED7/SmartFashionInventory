using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.PurchaseUi;

internal sealed class SupplierEditor : CrimsonForm
{
    private readonly TextEdit _code;
    private readonly TextEdit _company;
    private readonly TextEdit _contact;
    private readonly TextEdit _phone;
    private readonly TextEdit _email;
    private readonly TextEdit _address;
    private readonly TextEdit _tax;
    private readonly TextEdit _taxOffice;
    private readonly TextEdit _note;
    private readonly CheckEdit _active;
    private readonly uint? _version;

    internal SupplierEditor(SupplierDetail? info, bool readOnly)
    {
        Text = readOnly ? "Tedarikçi Detayları" : info is null ? "Tedarikçi Ekle" : "Tedarikçi Düzenle";
        ClientSize = new Size(620, 700);
        MinimumSize = new Size(525, 530);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        _version = info?.Version;
        _code = Field("Tedarikçi Kodu", info?.Supplier.Code, 30);
        _company = Field("Firma Adı", info?.Supplier.Company, 160);
        _contact = Field("Yetkili Kişi", info?.Supplier.Contact, 120);
        _phone = Field("Telefon", info?.Supplier.Phone, 32);
        _email = Field("E-posta", info?.Supplier.Email, 160);
        _address = Field("Adres", info?.Address, 500);
        _tax = Field("Vergi Numarası", info?.TaxNumber, 11);
        _taxOffice = Field("Vergi Dairesi", info?.TaxOffice, 120);
        _note = Field("Açıklama", info?.Note, 500);
        _active = new CheckEdit { Text = "Aktif", Checked = info?.Supplier.Active ?? true, Enabled = !readOnly };
        layout.Add(_active);
        if (info is not null)
            layout.Add(new LabelControl { Text = $"Oluşturulma: {info.CreatedAt.ToLocalTime():g}  ·  Güncellenme: {info.UpdatedAt.ToLocalTime():g}" });
        var actions = StaffUi.Actions(layout);
        var close = StaffUi.Button(readOnly ? "Kapat" : "Vazgeç");
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        if (!readOnly)
        {
            var save = StaffUi.Button("Kaydet", primary: true);
            save.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(_code.Text) || string.IsNullOrWhiteSpace(_company.Text))
                { StaffUi.Note(this, "Kod ve firma adı zorunludur."); return; }
                if (info?.Supplier.Active == true && !_active.Checked && XtraMessageBox.Show(this,
                        "Tedarikçi arşivlensin mi?", "Arşivle", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                DialogResult = DialogResult.OK;
            };
            AcceptButton = save;
            actions.Controls.Add(save);
        }
        actions.Controls.Add(close);
        return;

        TextEdit Field(string label, string? value, int max)
        {
            var input = StaffUi.Field(layout, label, max: max);
            input.Text = value ?? "";
            input.Properties.ReadOnly = readOnly;
            return input;
        }
    }

    internal SaveSupplier Value() => new(_version, _code.Text, _company.Text, _contact.Text, _phone.Text, _email.Text,
        _address.Text, _tax.Text, _taxOffice.Text, _note.Text, _active.Checked);
}
