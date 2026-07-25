<script lang="ts">
  import { Input } from "$lib/components/ui/input";
  import { parseExpiryInput, formatExpiryInput } from "$lib/utils/expiry-date";

  interface Props {
    /**
     * ISO `YYYY-MM-DD` to submit, or "" while the field is empty or
     * unparseable.
     */
    value: string;
    id?: string;
    /** Locale-formatted preview of the resolved date, e.g. "Sep 30, 2026". */
    format: (iso: string) => string;
  }

  let { value = $bindable(), id, format }: Props = $props();

  // What the user typed, kept apart from the ISO value so a half-finished date doesn't clear it.
  let text = $state(formatExpiryInput(value));

  const parsed = $derived(text.trim() ? parseExpiryInput(text) : null);
  const invalid = $derived(text.trim().length > 0 && parsed === null);

  $effect(() => {
    value = parsed?.iso ?? "";
  });
</script>

<Input
  {id}
  bind:value={text}
  inputmode="numeric"
  placeholder="YYMMDD"
  aria-invalid={invalid}
  aria-describedby={`${id}-hint`}
/>
<p
  id={`${id}-hint`}
  class="text-xs {invalid ? 'text-destructive' : 'text-muted-foreground'}"
>
  {#if parsed}
    {format(parsed.iso)}{parsed.monthOnly ? " (end of month)" : ""}
  {:else if invalid}
    Not a date — use YYMMDD, or YYMM for a month.
  {:else}
    <!-- One line: the hint sits in a half-width dialog column, and mentioning the YYMM form here
         wrapped it to two, shunting the field below it out of alignment. YYMM still parses, and
         the error text names it if someone needs telling. -->
    As printed on the box, e.g. 260930.
  {/if}
</p>
