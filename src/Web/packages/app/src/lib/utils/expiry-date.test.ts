import { describe, it, expect } from "vitest";
import { parseExpiryInput, formatExpiryInput } from "./expiry-date";

describe("parseExpiryInput", () => {
  it("reads the YYMMDD form printed on supply cartons", () => {
    expect(parseExpiryInput("260930")).toEqual({
      iso: "2026-09-30",
      monthOnly: false,
    });
  });

  it("resolves a month-only YYMM expiry to the last day of that month", () => {
    expect(parseExpiryInput("2602")).toEqual({
      iso: "2026-02-28",
      monthOnly: true,
    });
    // Leap year, so February runs a day longer.
    expect(parseExpiryInput("2802")).toEqual({
      iso: "2028-02-29",
      monthOnly: true,
    });
  });

  it("accepts a full year and ignores separators", () => {
    expect(parseExpiryInput("2026-09-30")?.iso).toBe("2026-09-30");
    expect(parseExpiryInput("20260930")?.iso).toBe("2026-09-30");
    expect(parseExpiryInput("26/09/30")?.iso).toBe("2026-09-30");
  });

  it("reads a six-digit run as YYMMDD, never YYYYMM", () => {
    // "2026-09" collapses to the same six digits as a YYMMDD date; the carton form wins, and
    // 2020-26-09 is not a date.
    expect(parseExpiryInput("2026-09")).toBeNull();
  });

  it("rejects impossible dates rather than rolling them over", () => {
    expect(parseExpiryInput("261330")).toBeNull();
    expect(parseExpiryInput("260230")).toBeNull();
    expect(parseExpiryInput("260900")).toBeNull();
    expect(parseExpiryInput("2600")).toBeNull();
  });

  it("rejects digit runs that aren't a recognised length", () => {
    expect(parseExpiryInput("")).toBeNull();
    expect(parseExpiryInput("26")).toBeNull();
    expect(parseExpiryInput("26093")).toBeNull();
    expect(parseExpiryInput("202609301")).toBeNull();
  });
});

describe("formatExpiryInput", () => {
  it("round-trips an ISO date back to the compact form", () => {
    expect(formatExpiryInput("2026-09-30")).toBe("260930");
    expect(parseExpiryInput(formatExpiryInput("2026-09-30"))?.iso).toBe(
      "2026-09-30"
    );
  });

  it("is empty for a missing or unparseable date", () => {
    expect(formatExpiryInput(null)).toBe("");
    expect(formatExpiryInput(undefined)).toBe("");
    expect(formatExpiryInput("not a date")).toBe("");
  });
});
