namespace KotoPeek.Services;

/// <summary>An error with a message for the user.</summary>
public sealed class ServiceException : Exception
{
    /// <summary>When trying again makes sense, or null when it doesn't.</summary>
    public TimeSpan? RetryAfter { get; }

    public ServiceException(string message, TimeSpan? retryAfter = null) : base(message) => RetryAfter = retryAfter;
}
