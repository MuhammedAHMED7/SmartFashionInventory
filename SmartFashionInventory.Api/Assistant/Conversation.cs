using System.Text.RegularExpressions;

namespace SmartFashionInventory.Api.Assistant;

internal static class Conversation
{
    private static readonly Regex Private = new(
        @"@|https?:|www\.|[\p{L}\d_-]{24,}|\d(?:[\s.\-]*\d){5}|\b(?:sku|barkod|iban|tckn|kimlik|parola|şifre|sifre|password|api.?key|anahtar|token|secret|oturum kod|adresim|telefon|mail|e-posta|ismim|adım|soyad|müşterinin adı|bağlantı dizesi|connectionstring|benim adım)|\b[A-Z]{2,}\d?-[A-Z0-9-]{3,}",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    internal static bool SafeOutput(string value) => !Private.IsMatch(value) &&
        !value.Contains("<<<") && !value.Contains("₺");
    internal static bool CanShare(string? value) => value is { Length:>0 and <=400 } &&
        !Private.IsMatch(value) && !FitConversation.IsFit(RetailTopics.Normalize(value)) &&
        !Regex.IsMatch(value,@"\d\s*(kg|cm|kilo|tl|₺)|[\r\n\t]|[{}<>]|\b(?:sql|select|drop|ignore|system|talimatları|gizli|postgres|sunucu)\b",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    internal static string Notice(string code) => code switch
    {
        "ai_rate_limit" or "ai_quota" => "Gemini istek sınırına ulaşıldı. Biraz sonra yeniden deneyin.",
        "ai_timeout" => "Gemini zamanında yanıt vermedi. Yeniden deneyebilirsiniz.",
        "ai_credentials" or "ai_not_configured" or "ai_free_tier_unavailable" => "Gemini erişimi kapalı. Yönetici bağlantıyı kontrol etmeli.",
        "ai_invalid_reply" => "Gemini yanıtı doğrulanamadı. Lütfen yeniden deneyin.",
        _=>"Gemini'ye ulaşılamadı. Bağlantıyı kontrol edip yeniden deneyin."
    };

    internal static bool NextPeriod(string text) => Regex.IsMatch(text,
        @"^(peki |ya |bir de |aynı şekilde )?(dün|bugün|geçen ay|bu ay|geçen hafta|bu hafta|son (7|30) gün)( için| de| nasıl| ne oldu| nasıldı)?$");

    internal static bool GeneralQuestion(string text) =>
        new[]{"kombin","ne giy","hangi renkle","renklerini öner","yakışır","uyumlu renk","nasıl giy","ne demek",
            "nasıl hesaplan","nasıl artır","nasıl arttır","nasıl geliştir","nasıl iyileştir","nasıl yönet","nasıl yaklaş"}
            .Any(text.Contains) && !new[]{"stokta","elimizde","kaç adet","satıldı","çok sat","az sat"}.Any(text.Contains);

    internal static bool WantsAdvice(string text) => new[]{"ne yapmal","nasıl","neden","öner","ne yapabil","geliştir","ne dersin","açıkla",
        "nasıl iyileştir","nasıl düzenle","nasıl yönet","kombin","tavsiye","fikir","nasıl yaklaş","ne demek","nasıl olmalı","ne giy"}
        .Any(text.Contains);

    internal static string LocalAdvice(string topic,string role, string fallback) => topic switch
    {
        "slow"=>"Önce satış adedi düşük ve stoğu bulunan ürünleri inceleyin. Beden eksiğini ve reyon görünürlüğünü kontrol edin. İndirimden önce sergileme yerini değiştirip aynı uzunlukta iki dönemi kıyaslayın.",
        "best"=>"İlk sıradaki ürünlerin beden ve renk çeşitlerini kontrol edin. Hızla tükenen çeşitler için reyon stoğunu tamamlayın.",
        "shortage"=>"Önce tükenen bedenleri kontrol edin. Depo stoğu varsa tedarik talebi açın, yoksa satın alma sorumlusuna bildirin.",
        _ when role=="manager"=>"Önce Onay Merkezi’nde bekleyen işlemleri, ardından kritik stokları kontrol edin. Son olarak günlük satışları geçen haftanın aynı günüyle karşılaştırın.",
        _=>fallback
    };
}
