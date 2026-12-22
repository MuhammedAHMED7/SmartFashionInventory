using System.Text.Json.Serialization;

namespace SmartFashionInventory.Contracts;

public sealed record RetailTopic(string Code, string Title, string Question, bool Snapshot, WorkLocation[] Locations);
public sealed record RetailOptions(RetailTopic[] Topics, WorkLocation[] SizeGuideLocations, bool GeminiEnabled);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FitContext(int? Height, int? Weight, string? Garment, int? Chest = null, int? Waist = null);
public sealed record RetailQuestion(string? Question, string? Topic, int? LocationId, DateOnly? From, DateOnly? To, bool UseGemini = false,
    FitContext? Fit = null, bool Chat = false, string? PreviousQuestion = null, string? PreviousTopic = null);

public sealed record RetailAdvice(string Text, string? Evidence);
public sealed record RetailAnswer(string Topic, string Title, string Summary, string Source, string Scope,
    DateOnly? From, DateOnly? To, DateTimeOffset AsOf, ReportMetric[] Metrics, ReportPage? Table,
    RetailAdvice[] Advice, string Mode, string? Notice = null, FitContext? Fit = null);
