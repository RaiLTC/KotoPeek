namespace KotoPeek.Services;

/// <summary>A website that splits texts into words. Add a class with this to support another one.</summary>
public interface IWordService
{
    /// <summary>The text on its button.</summary>
    public string Name { get; }

    /// <summary>The color of its button when picked.</summary>
    public string Color { get; }

    /// <summary>Whether it knows how well the user knows a word, which needs an API key.</summary>
    public bool KnowsStates { get; }

    /// <summary>Most texts in one request.</summary>
    public int MaxTexts { get; }

    /// <summary>Shortest time between two requests, to stay inside the website's limits.</summary>
    public TimeSpan Interval { get; }

    public Task<IReadOnlyList<Token[]>> ParseAsync(IReadOnlyList<string> texts);
}
