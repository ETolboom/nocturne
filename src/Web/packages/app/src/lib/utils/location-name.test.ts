import { describe, expect, it } from "vitest";
import { isValidLocationName, LOCATION_NAME_MAX_LENGTH } from "./location-name";

describe("isValidLocationName", () => {
  it("accepts the punctuation people actually use in a stash name", () => {
    expect(isValidLocationName("Travel bag")).toBe(true);
    expect(isValidLocationName("Mom's house")).toBe(true);
    expect(isValidLocationName("Kitchen (top drawer)")).toBe(true);
    expect(isValidLocationName("Fridge & freezer")).toBe(true);
    expect(isValidLocationName("back-up supplies")).toBe(true);
    expect(isValidLocationName("Bag_2")).toBe(true);
  });

  it("accepts non-ASCII letters", () => {
    // The rule excludes URL-hostile characters, not the rest of the alphabet.
    expect(isValidLocationName("Työpöytä")).toBe(true);
    expect(isValidLocationName("Sac à dos")).toBe(true);
    expect(isValidLocationName("仕事用バッグ")).toBe(true);
  });

  it("rejects characters that would break the location's own URL", () => {
    expect(isValidLocationName("kitchen/drawer")).toBe(false);
    expect(isValidLocationName("Bag #1")).toBe(false);
    expect(isValidLocationName("desk?")).toBe(false);
    expect(isValidLocationName("50% shelf")).toBe(false);
    expect(isValidLocationName("back\\room")).toBe(false);
  });

  it("rejects a leading underscore so no name can shadow the reserved _none segment", () => {
    expect(isValidLocationName("_none")).toBe(false);
    expect(isValidLocationName("_anything")).toBe(false);
    // Underscores elsewhere are ordinary characters.
    expect(isValidLocationName("Bag_2")).toBe(true);
  });

  it("treats a blank name as valid — stock with no location is the ordinary case", () => {
    expect(isValidLocationName("")).toBe(true);
    expect(isValidLocationName("   ")).toBe(true);
  });

  it("measures length after trimming", () => {
    const atLimit = "a".repeat(LOCATION_NAME_MAX_LENGTH);
    expect(isValidLocationName(atLimit)).toBe(true);
    expect(isValidLocationName(`  ${atLimit}  `)).toBe(true);
    expect(isValidLocationName(`${atLimit}a`)).toBe(false);
  });
});
