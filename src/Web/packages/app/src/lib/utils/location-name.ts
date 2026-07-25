/**
 * Mirrors `InventoryLocationName` (Nocturne.Core.Models) so the location
 * combobox can reject a name before submitting rather than bouncing off a 400.
 *
 * The server is still the authority — it re-checks every write. This exists
 * only so the user finds out while they're typing, which is also why the
 * message lives here: strings belong on the frontend (translation layer), while
 * the rule itself is duplicated deliberately and must be kept in step with the
 * C# regex.
 */

/** Longest accepted name; matches `InventoryLocationName.MaxLength`. */
export const LOCATION_NAME_MAX_LENGTH = 64;

/**
 * Letters, digits, spaces and everyday punctuation. Unicode letters are fine
 * ("Työpöytä"); what's excluded is anything that would break a URL path
 * segment, since a location is also the address of its own page.
 *
 * A leading underscore is disallowed so no name can collide with the reserved
 * `_none` segment the API uses for stock that isn't in a stash. Underscores
 * elsewhere are fine ("Bag_2").
 */
const ALLOWED = /^[\p{L}\p{N} \-'.&()][\p{L}\p{N} \-_'.&()]*$/u;

/**
 * True when the name is safe to store and to route to. Blank counts as valid —
 * stock with no location is the ordinary case, not an error.
 */
export function isValidLocationName(name: string): boolean {
  const trimmed = name.trim();
  if (trimmed.length === 0) return true;
  return trimmed.length <= LOCATION_NAME_MAX_LENGTH && ALLOWED.test(trimmed);
}
