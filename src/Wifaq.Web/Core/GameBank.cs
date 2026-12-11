using System.Text.Json.Nodes;

namespace Wifaq.Web.Core;

/// <summary>مستوى تفكير الابن (مستكشف، مفكّر، محاور).</summary>
public sealed record Level(int N, string Name, string Desc);

/// <summary>سؤال في بنك الأسئلة: صح/خطأ، اختيار من متعدد، أو تأمل مفتوح.</summary>
public sealed class Item
{
    public string Id { get; init; } = "";
    /// <summary>النوع: tf | mc | open</summary>
    public string T { get; init; } = "";
    public string Q { get; init; } = "";
    public List<string>? Opts { get; init; }
    /// <summary>رقم الإجابة الصحيحة</summary>
    public int? A { get; init; }
    public string? Why { get; init; }
    public string? Focus { get; init; }
    public string? Kind { get; init; }
    /// <summary>مرتكز شرعي (prayer | see) لأسئلة الثوابت عند الوالد</summary>
    public string? Anchor { get; init; }
    /// <summary>الوحدة التي ينتمي لها السؤال</summary>
    public string U { get; init; } = "";
    /// <summary>المستوى (٠ للوالد وتحديد المستوى)</summary>
    public int Lv { get; init; }

    public Item With(string u, int lv) => new()
    {
        Id = Id, T = T, Q = Q, Opts = Opts, A = A, Why = Why, Focus = Focus, Kind = Kind, Anchor = Anchor, U = u, Lv = lv
    };

    public static Item FromJson(JsonNode n) => new()
    {
        Id = Js.Str(n["id"]), T = Js.Str(n["t"]), Q = Js.Str(n["q"]),
        Opts = n["opts"]?.AsArray().Select(x => Js.Str(x)).ToList(),
        A = n["a"] is null ? null : (int)Js.Number(n["a"]),
        Why = Js.AsString(n["why"]), Focus = Js.AsString(n["focus"]), Kind = Js.AsString(n["kind"]), Anchor = Js.AsString(n["anchor"])
    };
}

/// <summary>وحدة تعليمية: للابن (بثلاثة مستويات) أو للوالد.</summary>
public sealed class Unit
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Desc { get; init; } = "";
    public string Color { get; init; } = "";
    public bool ForParent { get; init; }
    /// <summary>أسئلة الابن لكل مستوى (١، ٢، ٣)</summary>
    public Dictionary<int, List<Item>> Levels { get; init; } = new();
    /// <summary>سؤال التأمل لكل مستوى (للابن)</summary>
    public Dictionary<int, Item> OpenByLevel { get; init; } = new();
    /// <summary>أسئلة الوالد</summary>
    public List<Item> Items { get; init; } = new();
    /// <summary>سؤال التأمل للوالد</summary>
    public Item? ParentOpen { get; init; }

    public IEnumerable<Item> AllItems() =>
        ForParent ? Items.Concat(ParentOpen is null ? [] : [ParentOpen])
                  : Levels.OrderBy(k => k.Key).SelectMany(k => k.Value.Concat([OpenByLevel[k.Key]]));
}

/// <summary>بنك الأسئلة (منقول من shared/game-bank.js عبر Data/Seed/game-bank.json).</summary>
public sealed class GameBank
{
    public IReadOnlyList<Level> Levels { get; }
    public IReadOnlyList<Unit> ChildUnits { get; }
    public IReadOnlyList<Unit> ParentUnits { get; }
    public Item PlacementOpen { get; }
    public IReadOnlyList<string> PlacementItems { get; }

    public GameBank(string seedDir)
    {
        var root = JsonNode.Parse(File.ReadAllText(Path.Combine(seedDir, "game-bank.json")))!;
        Levels = root["levels"]!.AsArray().Select(l => new Level((int)Js.Number(l!["n"]), Js.Str(l["name"]), Js.Str(l["desc"]))).ToList();
        ChildUnits = root["childUnits"]!.AsArray().Select(u =>
        {
            var id = Js.Str(u!["id"]);
            return new Unit
            {
                Id = id, Title = Js.Str(u["title"]), Desc = Js.Str(u["desc"]), Color = Js.Str(u["color"]),
                Levels = u["levels"]!.AsObject().ToDictionary(k => int.Parse(k.Key), k => k.Value!.AsArray().Select(i => Item.FromJson(i!).With(id, int.Parse(k.Key))).ToList()),
                OpenByLevel = u["open"]!.AsObject().ToDictionary(k => int.Parse(k.Key), k => Item.FromJson(k.Value!).With(id, int.Parse(k.Key)))
            };
        }).ToList();
        ParentUnits = root["parentUnits"]!.AsArray().Select(u =>
        {
            var id = Js.Str(u!["id"]);
            return new Unit
            {
                Id = id, Title = Js.Str(u["title"]), Desc = Js.Str(u["desc"]), Color = Js.Str(u["color"]), ForParent = true,
                Items = u["items"]!.AsArray().Select(i => Item.FromJson(i!).With(id, 0)).ToList(),
                ParentOpen = Item.FromJson(u["open"]!).With(id, 0)
            };
        }).ToList();
        PlacementOpen = Item.FromJson(root["placement"]!["open"]!).With("pl", 0);
        PlacementItems = root["placement"]!["items"]!.AsArray().Select(x => Js.Str(x)).ToList();
    }

    /// <summary>levelOf: المستوى ١–٣ (أي قيمة أخرى ← ١).</summary>
    public Level LevelOf(int n) => Levels[(n is 1 or 2 or 3 ? n : 1) - 1];

    public Unit? UnitById(string? id) => ChildUnits.FirstOrDefault(u => u.Id == id) ?? ParentUnits.FirstOrDefault(u => u.Id == id);

    /// <summary>findItem: يبحث في كل الوحدات، ويعيد السؤال مع وحدته ومستواه.</summary>
    public Item? FindItem(string? id)
    {
        foreach (var u in ChildUnits)
            foreach (var lv in new[] { 1, 2, 3 })
            {
                var x = u.Levels[lv].FirstOrDefault(i => i.Id == id);
                if (x is not null) return x;
                if (u.OpenByLevel[lv].Id == id) return u.OpenByLevel[lv];
            }
        if (PlacementOpen.Id == id) return PlacementOpen;
        foreach (var u in ParentUnits)
        {
            var x = u.Items.FirstOrDefault(i => i.Id == id);
            if (x is not null) return x;
            if (u.ParentOpen!.Id == id) return u.ParentOpen;
        }
        return null;
    }
}
