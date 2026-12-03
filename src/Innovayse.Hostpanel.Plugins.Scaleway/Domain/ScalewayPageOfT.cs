namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// One page of a Scaleway list.
/// </summary>
/// <typeparam name="T">The kind of item on the page.</typeparam>
/// <param name="Items">The items on this page; empty for an empty list.</param>
/// <param name="NextCursor">
/// The cursor of the next page, which is the number of that page as text, or <see langword="null"/> on the last page.
/// </param>
public sealed record ScalewayPage<T>(IReadOnlyList<T> Items, string? NextCursor);
