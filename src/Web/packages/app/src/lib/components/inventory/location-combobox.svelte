<script lang="ts">
  import * as Command from "$lib/components/ui/command";
  import * as Popover from "$lib/components/ui/popover";
  import { Button } from "$lib/components/ui/button";
  import { Check, ChevronsUpDown, Plus } from "lucide-svelte";
  import { cn } from "$lib/utils";
  import { tick } from "svelte";

  interface Props {
    /** The chosen location, or "" for none. */
    value: string;
    /**
     * Locations already in use, from the API — picking one keeps spellings from
     * forking.
     */
    locations: string[];
    id?: string;
  }

  let { value = $bindable(), locations, id }: Props = $props();

  let open = $state(false);
  let search = $state("");
  let triggerRef = $state<HTMLButtonElement | null>(null);

  const matches = $derived(
    locations.filter((l) =>
      l.toLowerCase().includes(search.trim().toLowerCase())
    )
  );

  // Typing a location that already exists (in any casing) should reuse it, not fork a near-duplicate.
  const isNew = $derived(
    search.trim().length > 0 &&
      !locations.some((l) => l.toLowerCase() === search.trim().toLowerCase())
  );

  function choose(location: string) {
    value = location;
    search = "";
    open = false;
    tick().then(() => triggerRef?.focus());
  }
</script>

<Popover.Root bind:open>
  <Popover.Trigger bind:ref={triggerRef}>
    {#snippet child({ props }: { props: Record<string, unknown> })}
      <!-- {...props} first: the trigger passes its own class, which would otherwise
           drop the width and leave the button sized to the word "None". -->
      <Button
        {...props}
        {id}
        variant="outline"
        class="w-full justify-between font-normal"
        role="combobox"
        aria-expanded={open}
      >
        <span class={cn("truncate", !value && "text-muted-foreground")}>
          {value || "None"}
        </span>
        <ChevronsUpDown class="ml-2 size-4 shrink-0 opacity-50" />
      </Button>
    {/snippet}
  </Popover.Trigger>
  <!-- Matches the trigger, but never narrower than a readable list: the trigger sits in a
       half-width dialog column, and location names are longer than it. -->
  <Popover.Content class="w-(--bits-popover-anchor-width) min-w-60 p-0">
    <Command.Root shouldFilter={false}>
      <Command.Input
        placeholder="Search or add a location..."
        bind:value={search}
      />
      <Command.List>
        <Command.Empty>Type to add a location.</Command.Empty>
        <Command.Group>
          <Command.Item value="__none__" onSelect={() => choose("")}>
            <Check
              class={cn("mr-2 size-4", value !== "" && "text-transparent")}
            />
            None
          </Command.Item>
          {#each matches as location (location)}
            <Command.Item value={location} onSelect={() => choose(location)}>
              <Check
                class={cn(
                  "mr-2 size-4",
                  value !== location && "text-transparent"
                )}
              />
              {location}
            </Command.Item>
          {/each}
        </Command.Group>
        {#if isNew}
          <Command.Separator />
          <Command.Group>
            <Command.Item
              value={`__create__${search}`}
              onSelect={() => choose(search.trim())}
            >
              <Plus class="mr-2 size-4" />
              Add "{search.trim()}"
            </Command.Item>
          </Command.Group>
        {/if}
      </Command.List>
    </Command.Root>
  </Popover.Content>
</Popover.Root>
