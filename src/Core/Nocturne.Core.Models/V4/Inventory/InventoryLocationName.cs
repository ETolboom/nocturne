using System.Text.RegularExpressions;

namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// Validation for <see cref="InventoryBatch.Location"/>. A location is free text with no taxonomy,
/// but it doubles as the path segment of its own page (<c>/inventory/locations/{name}</c>), so the
/// characters that would break a URL are rejected at entry rather than papered over with escaping.
/// </summary>
public static partial class InventoryLocationName
{
    /// <summary>
    /// Longest accepted name. Well under the column's 256 characters — a stash name is a label like
    /// "Travel bag", and a limit this side of the storage limit keeps the UI honest about it.
    /// </summary>
    public const int MaxLength = 64;

    /// <summary>
    /// The reserved slug standing in for stock with no location set. A leading underscore cannot
    /// appear in a valid name (see <see cref="Allowed"/>), so this can never collide with a stash
    /// somebody actually named.
    /// </summary>
    public const string UnassignedSlug = "_none";

    /// <summary>
    /// Letters, digits, spaces, and the punctuation people genuinely use in a stash name —
    /// "Mom's house", "Kitchen (top drawer)", "Fridge &amp; freezer", "back-up supplies". Unicode
    /// letters are allowed, so "Työpöytä" and "仕事用バッグ" are valid; what's excluded is the
    /// characters that break a URL path segment or query string (<c>/ ? # % \</c> and friends).
    ///
    /// The first character may not be an underscore, which is what keeps
    /// <see cref="UnassignedSlug"/> unreachable by any name a user can type. Underscores are still
    /// fine anywhere else ("Bag_2").
    /// </summary>
    [GeneratedRegex(@"^[\p{L}\p{N} \-'.&()][\p{L}\p{N} \-_'.&()]*$")]
    public static partial Regex Allowed();

    /// <summary>
    /// True when <paramref name="location"/> is safe to store and to use as a route segment. Null or
    /// blank counts as valid: a batch with no location is the ordinary case (stock you haven't split
    /// into stashes), not an error.
    /// </summary>
    public static bool IsValid(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
            return true;

        var trimmed = location.Trim();
        return trimmed.Length <= MaxLength && Allowed().IsMatch(trimmed);
    }

    /// <summary>
    /// The message shown when <see cref="IsValid"/> fails. Lives here rather than on the frontend
    /// because it is the API's 400 response body; the client has its own translated copy for the
    /// inline hint it shows before submitting.
    /// </summary>
    public static string ValidationMessage =>
        $"A location name may be up to {MaxLength} characters of letters, numbers, spaces, "
        + "and the punctuation - _ ' . & ( ). Characters that break a web address, such as "
        + "/ ? # and %, are not allowed.";
}
