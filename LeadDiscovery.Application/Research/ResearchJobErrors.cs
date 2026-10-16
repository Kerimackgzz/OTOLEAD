namespace LeadDiscovery.Application.Research;

/// <summary>Fixed, user-safe texts for <see cref="ResearchJobErrorCode"/>; provider or exception text never appears.</summary>
public static class ResearchJobErrors
{
    public static string Message(ResearchJobErrorCode code) => code switch
    {
        ResearchJobErrorCode.SourceUnavailable => "The requested source is not configured.",
        ResearchJobErrorCode.PermissionDenied => "Access to the requested source is not permitted.",
        ResearchJobErrorCode.RateLimited => "The source rate limit was reached. Try again later.",
        ResearchJobErrorCode.Timeout => "The source did not respond in time.",
        ResearchJobErrorCode.TransientProviderFailure => "The source is temporarily unavailable.",
        ResearchJobErrorCode.InvalidProviderResponse => "The source returned data that could not be used.",
        ResearchJobErrorCode.Cancelled => "The research job was cancelled.",
        _ => "The research job could not be completed."
    };
}
