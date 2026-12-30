namespace JsonExpressions.NET;

/// <summary>
/// Builds a language with functions. The builder of each language can add more, such as libraries.
/// </summary>
/// <remarks>
/// A builder is not thread-safe, and it builds one language: after <see cref="Build"/>, nothing more can be added.
/// </remarks>
public interface IExpressionLanguageBuilder
{
    /// <summary>
    /// Adds a function. <see cref="Build"/> checks it.
    /// </summary>
    /// <param name="name">The name that expressions call it by.</param>
    /// <param name="text">The function, written in the language of this builder.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    IExpressionLanguageBuilder AddFunctions(string name, string text);

    /// <summary>
    /// Adds several functions. <see cref="Build"/> checks them.
    /// </summary>
    /// <param name="functions">The text of each function by its name. The dictionary is copied.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="functions"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    IExpressionLanguageBuilder AddFunctions(IReadOnlyDictionary<string, string> functions);

    /// <summary>
    /// Builds the language. Calling it again returns the same language.
    /// </summary>
    /// <returns>The language.</returns>
    /// <exception cref="InvalidOperationException">
    /// Something that was added is not valid. The message names it.
    /// </exception>
    IExpressionLanguage Build();
}
