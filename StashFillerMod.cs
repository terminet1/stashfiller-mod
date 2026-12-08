using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

/// <summary>
/// Stash Filler: a developer convenience mod. <c>/fillstash</c> fills the account's special stash tabs through the same
/// rules the client's Ctrl + click uses: every currency to the currency tab's own stack limit, every essence, every Blight
/// oil, every Delve fossil/resonator, and one unique per cell of the Unique collection. A tab of a kind the account is
/// missing is created first. The mod is a script (it adds a chat command and no game rules) and builds into
/// <c>Mods/Binaries/stashfiller</c>.
/// </summary>
public sealed class StashFillerMod : IMod
{
    sealed record Settings(int StackAmount = 10000);

    const string Usage =
        "/fillstash [all|currency|essence|oils|delve|unique] — fill the special stash tabs: currency/essence/oil stacks to " +
        "the tab's maximum, one unique per collection slot, all Delve fossils and resonators.";

    public void Load(IModContext mod)
    {
        string id = mod.Manifest.Id;
        int stack = Math.Clamp(mod.Settings<Settings>().StackAmount, 1, 100_000);
        GameEvents.Command(id, "fillstash", Usage, (player, args) => Run(player, args, stack));
        mod.Log($"Loaded Stash Filler (/fillstash, stack amount {stack}).");
    }

    static async Task Run(Player player, string[] args, int amount)
    {
        if (player.Closed) return;
        string what = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "all";
        bool all = what is "" or "all";
        bool currency = all || what is "currency" or "currencies";
        bool essence = all || what is "essence" or "essences";
        bool oils = all || what is "oil" or "oils" or "blight";
        bool delve = all || what is "delve";
        bool unique = all || what is "unique" or "uniques";
        if (!(currency || essence || oils || delve || unique))
        {
            await Client.For(player).SendChat($"[Stash Filler] Unknown section '{what}'. {Usage}");
            return;
        }

        var stash = Game.PersonalStashOf(player);
        var catalog = Game.ItemsFor(player);
        var parts = new List<string>();
        var touched = new List<(int Tab, List<InventoryItem> Items)>();
        bool addedTabs = false, refreshedUniques = false;
        int uniqueParent = -1;

        int EnsureTab(byte type, string name, byte r, byte g, byte b)
        {
            for (int i = 0; i < stash.Count; i++)
                if (stash.TabType(i) == type && stash.IsShownTab(i)) return i;
            int created = stash.AddTabs(type, 1, name, r, g, b)[0];
            addedTabs = true;
            return created;
        }

        void Touch(int tab, IEnumerable<InventoryItem> items)
        {
            var list = items.ToList();
            if (list.Count == 0) return;
            int at = touched.FindIndex(t => t.Tab == tab);
            if (at >= 0) touched[at].Items.AddRange(list);
            else touched.Add((tab, list));
        }

        string FillSlotted(string label, byte type, string name, byte r, byte g, byte b)
        {
            int tab = EnsureTab(type, name, r, g, b);
            AccountStash.SlotFill? fill;
            string why;
            try
            {
                fill = stash.FillSlots(tab, amount, hash => Create(catalog, hash), Game.ShapeOf, out why);
            }
            catch (Exception ex)
            {
                return $"{label}: failed ({ex.Message})";
            }
            if (fill is null) return $"{label}: {why}";
            Touch(tab, fill.Changed);
            Touch(tab, fill.Added);
            return $"{label}: {fill.Added.Count} new slot stack(s), {fill.Changed.Count} grown, {fill.Full} already full, {fill.Skipped} skipped";
        }

        string FillUnique()
        {
            int tab = EnsureTab(StashRules.Unique, "Unique", 0xaf, 0x60, 0x25);
            if (stash.UniqueChildren(tab).Count == 0)
                return "unique: tab created; its category pages are built when the server starts, so restart and run /fillstash unique again";
            try
            {
                var fill = stash.FillUniques(tab, new UniqueCatalog(catalog), Game.ShapeOf);
                uniqueParent = tab;
                refreshedUniques = true;
                return $"unique: {fill.Added} placed, {fill.Present} already present, {fill.Skipped.Count} skipped";
            }
            catch (Exception ex)
            {
                return $"unique: failed ({ex.Message})";
            }
        }

        if (currency) parts.Add(FillSlotted("currency", StashRules.Currency, "Currency", 0xd2, 0xb4, 0x28));
        if (essence) parts.Add(FillSlotted("essence", StashRules.Essence, "Essence", 0x3c, 0xb4, 0x50));
        if (oils) parts.Add(FillSlotted("oils", StashRules.Blight, "Blight", 0x5a, 0xa0, 0x3c));
        if (delve) parts.Add(FillSlotted("delve", StashRules.Delve, "Delve", 0x8c, 0x64, 0x3c));
        if (unique) parts.Add(FillUnique());

        if (addedTabs) await Game.SendTabListAgain(player, stash.StashKind);
        foreach (var (tab, items) in touched)
            await Game.SendTabChange(player, stash, tab, [], items, $"stash filler: tab {tab}");
        if (refreshedUniques) await Game.RefreshUniqueCollection(player, stash, uniqueParent);

        await Client.For(player).SendChat($"[Stash Filler] {string.Join("; ", parts)}.");
    }

    static Item? Create(ItemCatalog catalog, uint typeHash) =>
        catalog.ByHash(typeHash) is { Supported: true } type ? ItemCatalog.Create(type) : null;
}
