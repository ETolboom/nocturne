/**
 * Input mask for the expiry fields in the inventory dialogs.
 *
 * Medical packaging prints expiry as a compact digit run — `260930` (YYMMDD) on
 * boxes of sensors and infusion sets, `2609` (YYMM) on insulin vials and pens —
 * so the dialogs take a plain text field and normalise here, rather than making
 * the user drive a date picker for something they can copy off the carton. This
 * is keyboard-entry parsing only: nothing here decides anything about the stock
 * itself, which stays server-side.
 */

/**
 * A successfully parsed expiry: the ISO date to send, plus what the field
 * resolved to.
 */
export interface ParsedExpiry {
  /** `YYYY-MM-DD`, the wire format the API's DateOnly expects. */
  iso: string;
  /**
   * Whether the input named a month only (`YYMM`), which resolves to that
   * month's last day.
   */
  monthOnly: boolean;
}

/**
 * Two-digit years are always this century: an expiry that has already passed
 * isn't worth stocking.
 */
const CENTURY = 2000;

function lastDayOfMonth(year: number, month: number): number {
  // Day 0 of the next month is the last day of this one.
  return new Date(Date.UTC(year, month, 0)).getUTCDate();
}

function build(
  year: number,
  month: number,
  day: number,
  monthOnly: boolean
): ParsedExpiry | null {
  if (month < 1 || month > 12) return null;
  if (day < 1 || day > lastDayOfMonth(year, month)) return null;

  const iso = `${String(year).padStart(4, "0")}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
  return { iso, monthOnly };
}

/**
 * Parses what the user typed into an expiry field. Returns null for anything
 * unrecognised or impossible (month 13, 30 February), so the caller can hold
 * the value back and show a hint.
 *
 * Accepted, ignoring any separators typed along the way:
 *
 * - `YYMM` — a month, resolved to its last day (how a month-only expiry is read)
 * - `YYMMDD`
 * - `YYYYMMDD` / `YYYY-MM-DD`
 *
 * `YYYY-MM` is deliberately not accepted: its six digits are indistinguishable
 * from `YYMMDD`, and the six-digit carton form has to win.
 */
export function parseExpiryInput(input: string): ParsedExpiry | null {
  const digits = input.replace(/\D/g, "");

  switch (digits.length) {
    case 4: {
      const year = CENTURY + Number(digits.slice(0, 2));
      const month = Number(digits.slice(2, 4));
      return build(year, month, lastDayOfMonth(year, month), true);
    }
    case 6: {
      // Ambiguous only in principle: YYYYMM would need a year of 20xx-xx, and YYMMDD is what the
      // packaging prints, so a six-digit run is always YYMMDD.
      const year = CENTURY + Number(digits.slice(0, 2));
      return build(
        year,
        Number(digits.slice(2, 4)),
        Number(digits.slice(4, 6)),
        false
      );
    }
    case 8:
      return build(
        Number(digits.slice(0, 4)),
        Number(digits.slice(4, 6)),
        Number(digits.slice(6, 8)),
        false
      );
    default:
      return null;
  }
}

/**
 * Renders an ISO date back into the compact form, so reopening a dialog shows
 * what was typed.
 */
export function formatExpiryInput(iso: string | null | undefined): string {
  if (!iso) return "";
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso);
  if (!match) return "";
  return `${match[1].slice(2)}${match[2]}${match[3]}`;
}
