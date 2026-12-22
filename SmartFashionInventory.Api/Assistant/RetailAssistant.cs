using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartFashionInventory.Api.Infrastructure;
using Microsoft.Extensions.Options;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Operations;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Assistant;

internal sealed class RetailSelectionCache : IDisposable
{
    private readonly MemoryCache _items = new(new MemoryCacheOptions { SizeLimit = 256 });
    internal bool TryGet(object key, out int[]? value) => _items.TryGetValue(key, out value);
    internal void Set(object key, int[] value) => _items.Set(key, value,
        new MemoryCacheEntryOptions().SetSize(1).SetAbsoluteExpiration(TimeSpan.FromSeconds(45)));
    public void Dispose() => _items.Dispose();
}

internal sealed class RetailReadBudget : IDisposable
{
    private readonly PartitionedRateLimiter<int> _users = PartitionedRateLimiter.Create<int, int>(id =>
        RateLimitPartition.GetFixedWindowLimiter(id, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1), PermitLimit = 20, QueueLimit = 0
        }));

    internal void Take(int user)
    {
        using var permit = _users.AttemptAcquire(user);
        if (!permit.IsAcquired) throw new StaffFailure(429, "assistant_rate_limit", "Rapor istek sınırına ulaşıldı. Biraz bekleyip yeniden deneyin.");
    }

    public void Dispose() => _users.Dispose();
}

internal sealed class RetailAssistant(StaffIdentity identity, ReportService reports, IGeminiClient gemini,
    GeminiBudget budget, RetailReadBudget reads, RetailSelectionCache cache, IOptionsMonitor<GeminiOptions> settings,
    InventoryDbContext db, TimeProvider clock)
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    internal async Task<RetailOptions> OptionsAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var topics = RetailTopics.Catalog.Select(topic => new RetailTopic(topic.Code, topic.Title, topic.Question,
            topic.Snapshot, RetailTopics.Locations(actor, topic))).Where(t => t.Code == "help" || t.Locations.Length > 0);
        return new(topics.ToArray(), AssistantRegistry.SizeGuideLocations(actor), ProviderEnabled);
    }

    internal async Task<RetailAnswer> AskAsync(string hash, RetailQuestion request, bool export, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        reads.Take(actor.User.Id);
        if (request.Question is { Length: > 400 } || request.Question?.Any(ch => char.IsControl(ch) && ch is not ('\r' or '\n')) == true ||
            request.Topic is { Length: > 24 } || request.PreviousTopic is { Length: > 24 } ||
            request.PreviousQuestion is { Length: > 400 } || request.LocationId is <= 0)
            throw StaffFailure.Invalid("En fazla 400 karakterlik tek bir soru yazın.");

        var topic = request.Topic is null ? RetailTopics.Match(request.Question) :
            RetailTopics.Catalog.FirstOrDefault(t => t.Code == request.Topic);
        var normalized = RetailTopics.Normalize(request.Question);
        if (request.Topic is null && request.Fit != null && (topic is null || topic.Code == "help") && FitConversation.FollowUp(normalized))
            topic = RetailTopics.Catalog.Single(x => x.Code == "guide");
        var routed = false;
        var offline = false;
        string? conversationNote=null;
        string? answerText=null;
        var chat=request.Chat && !export && request.Topic==null && normalized.Length>0;
        if (chat)
        {
            var role=actor.Profile.Role.Code;
            var general=Conversation.GeneralQuestion(normalized) && topic?.Code!="guide";
            if (general) topic=null;
            var prior=RetailTopics.Catalog.FirstOrDefault(t=>t.Code==request.PreviousTopic && !t.Snapshot);
            if (prior!=null && Conversation.NextPeriod(normalized)) topic=prior;
            if (normalized is "ne yapmalıyım" or "ne yapmaliyim" or "nereden başlamalıyım")
                topic=RetailTopics.Catalog.FirstOrDefault(t=>t.Code==(prior?.Code ?? (actor.IsOwner?"performance":"help")));
            if (role=="salesperson" && topic?.Code=="stock") topic=RetailTopics.Catalog.Single(t=>t.Code=="products");
            if (role!="salesperson" && topic?.Code=="products") topic=RetailTopics.Catalog.Single(t=>t.Code=="stock");
            var allowed=RetailTopics.Catalog.Where(t=>t.Code!="help" && RetailTopics.Locations(actor,t)
                .Any(l=>request.LocationId==null || l.Id==request.LocationId)).Select(t=>t.Code).ToArray();
            if (request.LocationId is int selected && !actor.Profile.Locations.Any(l=>l.Id==selected)) throw StaffFailure.Denied();
            if (topic != null && topic.Code!="help" && !allowed.Contains(topic.Code)) throw StaffFailure.Denied();
            bool free = topic==null || topic.Code=="help" || Conversation.WantsAdvice(normalized) ||
                topic.Code is "products" or "stock" && !normalized.Contains("stok") && !normalized.Contains("kaç") && !normalized.Contains("kaldı");
            bool safe = Conversation.CanShare(request.Question);
            if (free && request.UseGemini && ProviderEnabled && safe && topic?.Code!="guide")
            {
                try
                {
                    using var lease=budget.Begin(actor.User.Id);
                    var reply=await gemini.DiscussAsync(request.Question!,
                        request.PreviousTopic=="conversation" && Conversation.CanShare(request.PreviousQuestion)
                            ? request.PreviousQuestion : null,role,allowed,stop);
                    if (topic==null || topic.Code=="help" || reply.Topic=="conversation" &&
                        topic.Code is "stock" or "products" or "sales" or "movements" or "returns" or "purchase")
                        topic=RetailTopics.Catalog.FirstOrDefault(t=>allowed.Contains(t.Code) && t.Code==reply.Topic);
                    answerText=reply.Answer;
                    routed=true;
                }
                catch (StaffFailure failure) { offline=true; conversationNote=Conversation.Notice(failure.Code); }
            }
            if (topic==null || topic.Code=="help")
            {
                var guidance = !safe ? "Gizli veya kişisel bilgiler içerebilecek metni göndermedim. Özel bilgileri çıkarıp sorunuzu yeniden yazın." :
                    general ? "Bu konuda serbest sohbet gerekiyor. Gemini açıkken sorunuzu yeniden gönderebilirsiniz." :
                    normalized.StartsWith("merhaba") || normalized.StartsWith("selam") ? "Merhaba! Size nasıl yardımcı olabilirim?" :
                    Conversation.LocalAdvice(prior?.Code ?? "",role,Help(role));
                if (answerText==null && !offline && safe) conversationNote="Yerel rehber · Serbest sohbet için Gemini'yi açın.";
                var originalScope=NoticePolicy.SessionScope(actor);
                db.ChangeTracker.Clear();
                if (NoticePolicy.SessionScope(await identity.InventoryActorAsync(hash,stop))!=originalScope) throw StaffFailure.Denied();
                return new("conversation","Mağaza sohbeti",answerText ?? guidance,"Sohbet",actor.Profile.Role.Name,
                    null,null,clock.GetUtcNow(),[],null,[],routed?"gemini":offline?"offline":"local",conversationNote);
            }
        }
        if (!chat && topic is null && request.Topic is null && request.UseGemini && !export && ProviderEnabled
            && RetailTopics.Signals(request.Question) is { Length: >= 2 } terms)
        {
            var allowed = RetailTopics.Catalog.Where(t => RetailTopics.Locations(actor, t).Length > 0)
                .Select(t => t.Code).ToArray();
            if (allowed.Length > 0)
            {
                try
                {
                    using var lease = budget.Begin(actor.User.Id);
                    var code = await gemini.RouteAsync(terms, allowed, stop);
                    topic = RetailTopics.Catalog.SingleOrDefault(t => t.Code == code && allowed.Contains(code));
                    routed = topic is not null;
                }
                catch (StaffFailure) { offline = true; }
            }
        }
        if (topic is null)
        {
            if (request.Topic is not null) throw StaffFailure.Invalid("Geçerli bir rapor konusu seçin.");
            return new("unknown", "Soru önerileri", "Hangi konuyu inceleyelim? Önerilen sorulardan bir konu seçin veya mağaza işlemini ve dönemi belirtin.",
                "Uygulama rehberi", actor.Profile.Role.Name, null, null, clock.GetUtcNow(), [], null, [], offline ? "offline" : "local");
        }

        var locations = RetailTopics.Locations(actor, topic);
        if (topic.Code == "help")
        {
            if (request.LocationId.HasValue) throw StaffFailure.Denied();
            return Guidance(actor, topic, Help(actor.Profile.Role.Code));
        }
        if (locations.Length == 0 || request.LocationId is int target && !locations.Any(l => l.Id == target))
            throw StaffFailure.Denied();
        if (topic.Code == "guide")
        {
            if (export) throw StaffFailure.Denied();
            var answer = await FitAsync(actor, request, normalized, locations, stop);
            db.ChangeTracker.Clear();
            if (NoticePolicy.SessionScope(await identity.InventoryActorAsync(hash, stop)) != NoticePolicy.SessionScope(actor))
                throw StaffFailure.Denied();
            return answer;
        }

        var effective = locations.Where(l => request.LocationId is null || l.Id == request.LocationId).ToArray();
        var text = RetailTopics.Normalize(request.Question);
        var focus = request.Chat && Conversation.NextPeriod(text) ? RetailTopics.Normalize(request.PreviousQuestion) : text;
        var garment = request.Chat && topic.Code is "products" or "stock" or "shortage" or "overstock" or "reservations" or "replenish" or "best" or "slow" or "mix"
            ? FitConversation.Garment(focus) : null;
        if (request.Chat)
        {
            var names = new[]{"erkek","kadın","çocuk"}.Where(n=>focus.Contains(n+" reyon")).ToArray();
            if (names.Length>0)
            {
                effective=effective.Where(l=>names.Any(n=>RetailTopics.Normalize(l.Name).StartsWith(n+" "))).ToArray();
                if (effective.Length==0) throw StaffFailure.Denied();
            }
        }
        if (topic.Code is "stock" or "products" or "shortage" or "replenish" or "overstock" or "reservations")
        {
            var warehouse = text.Contains("depoda") || text.Contains("depomuzda");
            var department = text.Contains("reyonda");
            if (warehouse != department)
            {
                effective = effective.Where(l => l.Kind == (warehouse ? 1 : 2)).ToArray();
                if (effective.Length == 0)
                    return Guidance(actor, topic, "Bu soruya uygun yetkili konum bulunamadı. Konum seçimini kontrol edin.");
            }
        }
        var scope = NoticePolicy.SessionScope(actor);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Istanbul).DateTime);
        var defaultStart = topic.Code switch
        {
            "daily" => today,
            "weekly" => today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - 21),
            "monthly" => new DateOnly(today.Year, 1, 1),
            "demand" => today.AddDays(-55),
            _ when text.Contains("bugün") || text.Contains("günlük") => today,
            _ when text.Contains("hafta") => today.AddDays(-(((int)today.DayOfWeek + 6) % 7)),
            _ => new DateOnly(today.Year, today.Month, 1)
        };
        var month = new DateOnly(today.Year, today.Month, 1);
        var week = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var range = text switch
        {
            _ when text.Contains("geçen ay") || text.Contains("önceki ay") => (month.AddMonths(-1), month.AddDays(-1)),
            _ when text.Contains("geçen hafta") => (week.AddDays(-7), week.AddDays(-1)),
            _ when text.Contains("dün") => (today.AddDays(-1), today.AddDays(-1)),
            _ when text.Contains("son 30 gün") => (today.AddDays(-29), today),
            _ when text.Contains("son 7 gün") => (today.AddDays(-6), today),
            _ => (defaultStart, today)
        };
        var start = request.From ?? range.Item1;
        var end = request.To ?? range.Item2;
        if (!topic.Snapshot && (start > end || end > today || start < new DateOnly(2017, 1, 1) || end.DayNumber - start.DayNumber > 365))
            throw StaffFailure.Invalid("Geçerli bir tarih aralığı seçin. Aralık en çok 366 gün olabilir.");
        var group = topic.Code is "monthly" || text.Contains("aylık") ? "month" :
            topic.Code is "weekly" || text.Contains("haftalık") ? "week" : "day";
        var evidence = await reports.RetailAsync(actor, topic, effective.Select(l => l.Id).ToArray(),
            new ReportQuery { From = topic.Snapshot ? null : start, To = topic.Snapshot ? null : end }, group, stop, garment);
        var advice = evidence.Advice;
        var mode = routed ? "gemini" : "local";
        string? notice = conversationNote;
        if (chat)
        {
            if (offline) mode="offline";
            if (answerText!=null || topic.Code is "slow" or "best" or "shortage" || Conversation.WantsAdvice(normalized))
                advice=[new(answerText ?? Conversation.LocalAdvice(topic.Code,actor.Profile.Role.Code,Help(actor.Profile.Role.Code)),null)];
        }
        if (!chat && !routed && !export && request.UseGemini && advice.Length > 0)
        {
            if (!ProviderEnabled) notice = "Gemini kapalı veya yapılandırılmamış. Yerel rapor gösteriliyor.";
            else
            {
                // Only generated flags leave the server, never the question, period, labels, or rows.
                var evidenceCount = evidence.Page?.Total ?? 0;
                var signal = evidenceCount == 0 ? "summary" : evidenceCount <= 5 ? "small_sample" : "multiple_rows";
                var key = (actor.User.Id, scope, topic.Code, request.LocationId, start, end, group, signal, advice.Length);
                try
                {
                    var cached = cache.TryGet(key, out var choices);
                    if (!cached)
                    {
                        using (budget.Begin(actor.User.Id))
                            choices = await gemini.SelectAdviceAsync(topic.Code, signal, advice.Length, stop);
                        cache.Set(key, choices);
                    }
                    advice = choices!.Select(id => advice[id - 1]).ToArray();
                    mode = cached ? "cached" : "gemini";
                }
                catch (StaffFailure failure)
                {
                    mode = "offline";
                    notice = Conversation.Notice(failure.Code) + " Yerel rapor gösteriliyor.";
                }
            }
        }

        stop.ThrowIfCancellationRequested();
        db.ChangeTracker.Clear();
        var current = await identity.InventoryActorAsync(hash, stop);
        if (NoticePolicy.SessionScope(current) != scope) throw StaffFailure.Denied();
        var page = evidence.Page;
        if (export && page is not null)
            page = page with { Brand = await reports.ExportBrandAsync(stop) };
        var scopeLabel = effective.Length == 1 ? effective[0].Name : $"Yetkili {effective.Length} konum";
        return new(topic.Code, topic.Title, garment==null ? evidence.Summary : $"{garment} · {evidence.Summary}", evidence.Source, scopeLabel,
            topic.Snapshot ? null : start, topic.Snapshot ? null : end, clock.GetUtcNow(),
            evidence.Metrics, page, advice, mode, notice);
    }

    private bool ProviderEnabled => settings.CurrentValue.EnableRetailProvider &&
        !string.IsNullOrWhiteSpace(settings.CurrentValue.ApiKey);

    private async Task<RetailAnswer> FitAsync(StaffActor actor, RetailQuestion question, string text, WorkLocation[] sites, CancellationToken stop)
    {
        var fit = FitConversation.Parse(text, question.Fit);
        RetailAnswer Reply(string message, string mode = "local") =>
            new("guide", "Beden danışmanlığı", message, "Beden danışmanlığı", actor.Profile.Role.Name,
                null, null, clock.GetUtcNow(), [], null, [], mode, Fit: fit);
        if (fit.Garment is null)
        {
            var origin = "local";
            if (question.UseGemini && ProviderEnabled && fit.Height != null && fit.Weight != null)
            {
                try
                {
                    using var lease = budget.Begin(actor.User.Id);
                    // Only semantic signals go out. A measurement cannot be routed to a financial report.
                    var intent = await gemini.RouteAsync(["boy", "kilo", "beden", "uyum"], ["guide"], stop);
                    if (intent == "guide") origin = "gemini";
                }
                catch (StaffFailure) { origin = "offline"; }
            }
            return Reply("Hangi tür kıyafet için beden önerisi istiyorsunuz? Örneğin gömlek veya pantolon yazabilirsiniz.", origin);
        }
        if (fit.Height is not int height || fit.Weight is not int weight)
            return Reply($"{fit.Garment} için boyunuzu cm, kilonuzu kg olarak paylaşır mısınız?");

        if (height < 145 || weight < 40 || text.Contains("çocuk"))
            return Reply("Bu ölçüler için yetişkin beden tahmini güvenilir olmaz. Ürünün kendi beden tablosunu kontrol edin.");
        var lower = FitConversation.IsLower(fit.Garment);
        var measure = lower ? fit.Waist : fit.Chest;
        string[] sizes = ["XS","S","M","L","XL","XXL"];
        // Indicative adult fitting range only. No invented brand-specific fit chart.
        var start = measure is int girth ? (girth - (lower ? 66 : 78)) / 7 : (weight - 48) / 12;
        var candidates = sizes.Skip(Math.Clamp(start, 0, sizes.Length - 2)).Take(2).ToArray();
        var mode = "local";
        if (question.UseGemini)
        {
            mode = "offline";
            if (ProviderEnabled)
            {
                static string Band(int n) => $"{n / 5 * 5}-{n / 5 * 5 + 4}";
                var options = sizes.Select((s, i) => new ProviderVariant($"v{i}", s, "c1")).ToArray();
                try
                {
                    using var lease = budget.Begin(actor.User.Id);
                    var ranked = await gemini.RankAsync(new(fit.Garment, "regular", null, Band(height), Band(weight),
                        fit.Chest is int chest ? Band(chest) : null, fit.Waist is int waist ? Band(waist) : null, null), options, stop);
                    var valid = ranked.Where(r => options.Any(o => o.Variant == r.Variant && r.Size == o.Size && r.Color == o.Color))
                        .Select(r => r.Size).Distinct().Take(2).ToArray();
                    if (valid.Length > 0) { candidates = valid; mode = "gemini"; }
                }
                catch (StaffFailure) { /* Keep the estimate and disclose fallback. */ }
            }
        }
        var authorized = sites.Where(l => question.LocationId == null || question.LocationId == l.Id).Select(l => l.Id)
            .Intersect(actor.Scope(InventoryPermissions.InventoryRead)).Intersect(actor.Scope(InventoryPermissions.CatalogRead)).ToArray();
        var matches = await db.Stocks.AsNoTracking().Where(s => authorized.Contains(s.LocationId) && s.OnHand > s.Reserved &&
                s.Product.IsActive && s.Product.ProductType == fit.Garment && s.Product.Category.Name != "Çocuk" &&
                candidates.Contains(s.Product.Size)).OrderBy(s => s.ProductId)
            .Select(s => new { s.Product.Sku, s.Product.Size, s.Product.Color }).Take(6).ToListAsync(stop);
        var available = string.Join(", ", matches.Distinct().Take(3).Select(x => $"{x.Sku} ({x.Color}, {x.Size})"));
        return Reply($"{height} cm ve {weight} kg için {RetailTopics.Normalize(fit.Garment)} denemesinde yaklaşık {string.Join(" veya ", candidates)} ile başlayabilirsiniz. " +
            "Bu bir yetişkin tahminidir. Marka ve kalıp değiştiğinden kesin uyum garanti edilemez. " +
            (measure == null ? $"{(lower ? "Bel" : "Göğüs")} çevrenizi cm olarak paylaşabilir misiniz?" : "Ölçünüzü markanın beden tablosuyla doğrulayın.") +
            (available.Length > 0 ? "\nYetkili stoktan seçenekler: " + available : ""), mode);
    }

    private RetailAnswer Guidance(StaffActor actor, RetailTopicDefinition topic, string text) =>
        new(topic.Code, topic.Title, text, "SmartFashionInventory Pro · Uygulama rehberi", actor.Profile.Role.Name,
            null, null, clock.GetUtcNow(), [], null, [], "local");

    private static string Help(string role) => role switch
    {
        "manager" => "Göstergeleri dönem ve konuma göre inceleyin. Onaylar ve fiyat değişiklikleri ilgili yönetim ekranından yapılır.",
        "assistant-manager" => "Çalışanlar ve Stok Talepleri ekranında yetkinize açık kayıtları inceleyin. Yöneticiye öneri bırakabilirsiniz.",
        "department-supervisor" => "Stok Yönetimi’nde reyonunuzu filtreleyin. Gerekirse Stok Talepleri üzerinden tedarik isteği hazırlayın.",
        "salesperson" => "Satışlar’dan sepeti hazırlayın ve kasaya gönderin. Beden Rehberi, ölçüler ve mevcut çeşitlerle yardımcı olur.",
        "cashier" => "Kasa kuyruğunda talebi seçin ve kalemleri gözden geçirin. Satış veya iade işlemini ilgili pencereden onaylayın.",
        "warehouse-supervisor" => "Stok Talepleri’nde hazırlama ve sevkiyat kayıtlarını inceleyin. Satın Alma’dan mal kabul işlemlerine ulaşın.",
        _ => "Satın Alma ekranında siparişleri ve tedarikçileri inceleyin. Maliyetleri aynı SKU ve konumda karşılaştırın."
    };
}
