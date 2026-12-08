# Stash Filler

Developer convenience mod for LocalExile. It adds one chat command:

```
/fillstash [all|currency|essence|oils|delve|unique]
```

- `currency` — the Currency tab: every currency base the tab has a slot for, filled to the tab's own stack limit
  (usually 10000, capped by the `stackAmount` setting).
- `essence` — the Essence tab, every essence into its slot.
- `oils` — the Blight tab, every oil into its slot (alias `blight`).
- `delve` — the Delve tab, every fossil and resonator into its slot.
- `unique` — the Unique collection, one unique per collection cell.
- `all` (default) — all of the above.

A tab of a kind the account does not have yet is created first. The tab list and contents are pushed to the open
client, so the result is visible without re-entering the area.

The `stackAmount` setting (`settings.json`, default 10000) caps how many of each type one run puts into a slot; a
slot whose own limit is higher can be topped up with another run.

## Build

```
dotnet build Mods\Source\stashfiller\stashfiller.csproj
```

Output goes to `Mods\Binaries\stashfiller\`, where the running Gateway hot-loads it.
