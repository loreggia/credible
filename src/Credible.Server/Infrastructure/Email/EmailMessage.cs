namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// The content of a mail. Every mail has the same structure: a heading, paragraphs, optional details and an optional
/// button, and notes in smaller print. <see cref="EmailRenderer"/> turns it into the HTML and the plain text part, so
/// all values are plain text: they're encoded when rendered.
/// </summary>
/// <param name="Subject">The subject.</param>
/// <param name="Heading">The heading at the top of the mail.</param>
public sealed record EmailMessage(string Subject, string Heading)
{
    /// <summary>
    /// The text mail clients show next to the subject in the inbox, the first paragraph if not set.
    /// </summary>
    public string? Preheader { get; init; }

    /// <summary>
    /// The paragraphs below the heading.
    /// </summary>
    public IReadOnlyList<string> Paragraphs { get; init; } = [];

    /// <summary>
    /// Labelled values shown below the paragraphs, e.g. the secret and when it expires.
    /// </summary>
    public IReadOnlyList<EmailDetail> Details { get; init; } = [];

    /// <summary>
    /// The button, or null for none.
    /// </summary>
    public EmailAction? Action { get; init; }

    /// <summary>
    /// Notes in smaller print below the button, e.g. why the mail was sent or what to do if it was unexpected.
    /// </summary>
    public IReadOnlyList<string> Notes { get; init; } = [];
}

/// <summary>
/// A labelled value of an <see cref="EmailMessage"/>.
/// </summary>
/// <param name="Label">The label, e.g. <c>Secret</c>.</param>
/// <param name="Value">The value.</param>
public sealed record EmailDetail(string Label, string Value);

/// <summary>
/// The button of an <see cref="EmailMessage"/>. Its URL is also written out below it, for clients that don't show it.
/// </summary>
/// <param name="Label">The button's text, e.g. <c>Set your password</c>.</param>
/// <param name="Url">The absolute URL it opens.</param>
public sealed record EmailAction(string Label, string Url);

/// <summary>
/// A mail rendered by <see cref="EmailRenderer"/>.
/// </summary>
/// <param name="Subject">The subject.</param>
/// <param name="Html">The HTML part.</param>
/// <param name="Text">The plain text part.</param>
public sealed record RenderedEmail(string Subject, string Html, string Text);
