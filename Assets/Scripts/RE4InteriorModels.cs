using UnityEngine;

/// <summary>
/// The same rooms as in RE4Interiors.cs, furnished with the city's Blender models (<see cref="RE4CityModels"/>). Everything solid
/// is where it was and as big as it was; the few extra pieces stand along the far end wall, where there are no doors or windows.
/// If the models are missing, the rooms are fitted out from boxes instead.
/// </summary>
public static partial class RE4Interiors
{
    /// <summary>Which way a piece faces: +a is along the street, +c is towards it.</summary>
    static readonly Vector2 PlusA = new Vector2(1f, 0f), MinusA = new Vector2(-1f, 0f), PlusC = new Vector2(0f, 1f), MinusC = new Vector2(0f, -1f);

    static Quaternion Facing(Vector2 to, float off = 0f) =>
        Quaternion.LookRotation(LP(to.x, to.y, 0f) - LP(0f, 0f, 0f), Vector3.up) * Quaternion.Euler(0f, off, 0f);

    /// <summary>A model filling a box in the local frame, placed like <see cref="B"/>.</summary>
    static bool Fit(string model, float a, float c, float la, float lc, float h, float y, Vector2 to)
    {
        bool alongA = Mathf.Abs(to.x) > 0.5f;                            // (its width runs across the way it faces)
        return RE4CityModels.Fit(model, LP(a + la * 0.5f, c + lc * 0.5f, y), Facing(to), new Vector3(alongA ? lc : la, h, alongA ? la : lc));
    }

    /// <summary>A model as it comes, its middle at (a, c).</summary>
    static bool Put(string model, float a, float c, float y, Vector2 to, float scale = 1f, float off = 0f) =>
        RE4CityModels.Place(model, LP(a, c, y), Facing(to, off), Vector3.one * scale);

    /// <summary>A model backing onto the far end wall, with a box to bump into.</summary>
    static void ByFarWall(string model, float len, float c, float y)
    {
        Vector3 size = RE4CityModels.Size(model);
        if (size.x <= 0f) return;
        float a = len - T - 0.04f - size.z;
        Fit(model, a, c, size.z, size.x, size.y, y, MinusA);
        Solid(a, c, size.z, size.x, size.y, y);
    }

    /// <summary>A painting on an end wall, over the same patch as <see cref="Picture"/>.</summary>
    static void Painting(int which, float wall, float c, float y, float size, bool farEnd)
    {
        string name = RE4CityModels.Pick(which, "Painting 1", "Painting 2", "Painting 3");
        float k = size * 1.25f / Mathf.Max(0.1f, RE4CityModels.Size(name).x);
        RE4CityModels.Place(name, LP(farEnd ? wall - 0.02f : wall + 0.02f, c + size * 0.5f, y + size * 0.375f), Facing(farEnd ? MinusA : PlusA), Vector3.one * k);
    }

    static Use UseOf(int storey, int variant) => storey == 0 ? Use.Shop : (Use)(1 + (variant + storey) % 3);

    static bool Has(params string[] names) => System.Array.TrueForAll(names, RE4CityModels.Has);

    /// <summary>
    /// What stands in the middle of a storey: a table 2.5 × 1.2 m and 0.9 high, and shelves 3 m long and 2 high. Only the looks;
    /// the shell has the boxes (see <c>RE4CityBlock.Interior</c>). False if there are no models for it.
    /// </summary>
    public static bool Cover(int storey, int variant, float y)
    {
        if (!Has("Pool table", "Store shelf", "Table", "Bookshelf", "Side Counter", "Crate")) return false;
        float ta = shell.len * 0.3f, tc = shell.dep * 0.55f, sa = shell.len * 0.65f, sc = shell.dep * 0.4f;
        var use = UseOf(storey, variant);
        switch (use)
        {
            case Use.Shop:
                if (variant % 3 == 1) { Fit("Fruit stand", ta, tc, 2.5f, 0.6f, 0.98f, y, MinusC); Fit("Fruit stand", ta, tc + 0.6f, 2.5f, 0.6f, 0.98f, y, PlusC); }
                else Fit("Pool table", ta, tc, 2.5f, 1.2f, 0.92f, y, PlusC);
                break;
            case Use.Flat: Fit("Table", ta, tc, 2.5f, 1.2f, 0.9f, y, PlusC); break;
            case Use.Office:
                Fit("Side Counter", ta, tc, 2.5f, 0.6f, 0.9f, y, MinusC);
                Fit("Side Counter", ta, tc + 0.6f, 2.5f, 0.6f, 0.9f, y, PlusC);
                break;
            default:
                Fit("Crate", ta, tc, 1.24f, 1.2f, 0.9f, y, PlusC);
                Fit("Crate", ta + 1.26f, tc, 1.24f, 1.2f, 0.9f, y, MinusA);
                break;
        }
        if (use == Use.Shop || use == Use.Store) return Fit("Store shelf", sa, sc, 0.6f, 3f, 2f, y, variant % 2 == 0 ? PlusA : MinusA);
        for (int k = 0; k < 4; k++) Fit("Bookshelf", sa + (k % 2) * 0.3f, sc + (k / 2) * 1.5f, 0.3f, 1.5f, 2f, y, k % 2 == 0 ? MinusA : PlusA);
        return true;
    }

    /// <summary>The counter, its bottles and the shelves behind it are as before; the rest is models.</summary>
    static bool ShopModels(float len, float dep, float y, int pick)
    {
        if (!Has("Bar stool", "Round table", "Kitchen chair", "Drinks fridge")) return false;
        float ca = CounterAt, cl = Counter(len), front = dep - T, fe = len - T;
        for (float a = ca + 0.4f; a < ca + cl - 0.2f; a += 0.75f) Put("Bar stool", a, front - 2.15f, y, PlusC, 1f, a * 70f);
        Put("Cash Register", ca + cl - 0.4f, front - 1.2f, y + 1.15f, PlusC);
        int n = 0;
        foreach (var (ta, tc) in new[] { (len * 0.85f, dep * 0.8f), (len * 0.88f, dep * 0.45f) })
        {
            Fit("Round table", ta - 0.42f, tc - 0.42f, 0.84f, 0.84f, 0.76f, y, PlusC);
            Put("Kitchen chair", ta, tc - 0.65f, y, PlusC, 1f, n * 9f - 6f);
            if (n++ == pick % 2) Put("Kitchen chair", ta + 0.1f, tc + 0.7f, y, MinusC, 1f, 24f);      // pushed back
            else Put("Kitchen chair", ta, tc + 0.65f, y, MinusC, 1f, -5f);
        }
        Solid(T + 0.05f, front - 1.5f, 0.7f, 0.7f, 1.9f, y);
        Fit("Drinks fridge", T + 0.05f, front - 1.62f, 0.74f, 0.94f, 1.95f, y, PlusA);
        if (dep > 11f) ByFarWall(RE4CityModels.Pick(pick, "Jukebox", "Coffee Station"), len, dep * 0.45f + 1.25f, y);
        Painting(pick, fe, dep * 0.4f, y + 1.5f, 0.8f, true);
        Painting(pick + 1, T, dep * 0.45f, y + 1.5f, 1f, false);
        Put("Wall Clock", fe - 0.03f, dep * 0.8f, y + 2.2f, MinusA);
        if (pick % 2 == 0) Put("Rotary telephone", 1f, dep * 0.45f + 1.4f, y, PlusA);
        return true;
    }

    static bool FlatModels(float len, float dep, float y, int pick)
    {
        if (!Has("Rug", "Sofa", "Low table", "Television", "Bed", "Nightstand", "Wardrobe", "Bookshelf", "Kitchen chair")) return false;
        float front = dep - T, fe = len - T;
        Fit("Rug", 1f, front - 3.8f, 3.2f, 3.7f, 0.008f, y + 0.006f, PlusA);
        Fit("Sofa", 1.2f, front - 0.95f, 2.8f, 0.92f, 0.93f, y, MinusC);
        Solid(1.2f, front - 0.95f, 2.8f, 0.9f, 0.65f, y);
        Fit("Low table", 1.9f, front - 2.23f, 1.4f, 0.66f, 0.6f, y, MinusC);
        Solid(1.9f, front - 2.2f, 1.4f, 0.6f, 0.4f, y);
        Fit("Television", 1.7f, front - 3.7f, 1.8f, 0.45f, 1.35f, y, PlusC);
        Solid(1.7f, front - 3.7f, 1.8f, 0.45f, 0.5f, y);
        // Round the table in the middle
        float ta = len * 0.3f, tc = dep * 0.55f;
        Put("Kitchen chair", ta + 0.7f, tc - 0.4f, y, PlusC, 1f, 5f); Put("Kitchen chair", ta + 1.8f, tc - 0.45f, y, PlusC, 1f, -12f);
        Put("Kitchen chair", ta + 0.7f, tc + 1.7f, y, MinusC, 1f, 30f); Put("Kitchen chair", ta + 1.8f, tc + 1.6f, y, MinusC);
        // Where they slept
        Fit("Bed", fe - 2.1f, Clear, 2.1f, 1.6f, 1.1f, y, MinusA);
        Solid(fe - 2.1f, Clear, 2.1f, 1.6f, 0.6f, y);
        Fit("Nightstand", fe - 0.5f, Clear + 1.68f, 0.47f, 0.5f, 0.98f, y, MinusA);
        Solid(fe - 0.5f, Clear + 1.7f, 0.45f, 0.45f, 0.55f, y);
        Fit("Wardrobe", fe - 0.66f, dep * 0.65f, 0.64f, 1.8f, 2.1f, y, MinusA);
        Solid(fe - 0.65f, dep * 0.65f, 0.6f, 1.8f, 2.1f, y);
        Fit("Bookshelf", T + 0.02f, Clear, 0.37f, 1.6f, 2f, y, PlusA);
        Solid(T + 0.02f, Clear, 0.35f, 1.6f, 2f, y);
        // A bit of a kitchen
        float kc = Clear + 1.72f;
        if (kc + 1.5f < front - 3.9f && Has("Stove", "Washing machine"))
        {
            Fit("Stove", T + 0.03f, kc, 0.68f, 0.72f, 1.13f, y, PlusA);
            Fit("Washing machine", T + 0.03f, kc + 0.75f, 0.68f, 0.7f, 0.9f, y, PlusA);
            Solid(T + 0.03f, kc, 0.68f, 1.45f, 0.9f, y);
        }
        // Small things, and no two flats the same
        Put("Side Table", 4.36f, front - 0.46f, y, MinusC);
        Put("Floor Lamp", 0.8f, front - 0.5f, y, MinusC);
        Put(RE4CityModels.Pick(pick, "Guitar", "Potted Plant", "Coat rack"), 0.85f, front - 3.1f, y, PlusA, 1f, 15f);
        Put(RE4CityModels.Pick(pick, "Record player", "Books", "Oil lantern"), fe - 0.36f, dep * 0.65f + 0.9f, y + 2.1f, MinusA);
        if (dep * 0.65f - (Clear + 2.2f) > 1.4f) ByFarWall(RE4CityModels.Pick(pick, "Grandfather clock", "Drawers", "Armchair Teal", "Armchair Mustard"), len, Clear + 2.32f, y);
        Painting(pick, T, dep * 0.6f, y + 1.5f, 0.9f, false);
        Painting(pick + 1, fe, dep * 0.45f, y + 1.6f, 0.7f, true);
        return true;
    }

    static bool OfficeModels(float len, float dep, float y, int pick)
    {
        if (!Has("Desk", "Computer", "Office chair", "Filing cabinet", "Whiteboard", "Water cooler")) return false;
        float front = dep - T, fe = len - T;
        int n = 0;
        for (float a = 1.9f; a + 1.6f < len - 1f; a += RE4Buildings.WindowPitch, n++)
        {
            if (shell.Opens(0, a, a + 1.6f, y)) continue;                          // nothing in front of an open window
            Fit("Desk", a, front - 0.85f, 1.6f, 0.8f, 0.76f, y, MinusC);
            Solid(a, front - 0.85f, 1.6f, 0.8f, 0.76f, y);
            Put("Computer", a + 0.72f, front - 0.5f, y + 0.76f, MinusC);
            if ((n + pick) % 3 == 0) Put("Books", a + 1.35f, front - 0.5f, y + 0.76f, MinusC, 1f, 20f);
            Put("Office chair", a + 0.8f, front - 1.35f - 0.12f * (n % 3), y, PlusC, 1f, (n * 47 + pick * 31) % 90 - 45);
        }
        for (int i = 0; i < 4; i++) Fit("Filing cabinet", fe - 0.65f, Clear + i * 0.55f, 0.62f, 0.53f, 1.3f, y, MinusA);
        Solid(fe - 0.65f, Clear, 0.62f, 2.2f, 1.3f, y);
        Fit("Whiteboard", T + 0.02f, dep * 0.45f, 0.36f, 2.4f, 2.12f, y, PlusA);
        Solid(T + 0.02f, dep * 0.45f, 0.3f, 2.4f, 2.1f, y);
        Fit("Water cooler", T + 0.08f, Clear, 0.4f, 0.36f, 1.42f, y, PlusA);
        Solid(T + 0.1f, Clear, 0.35f, 0.35f, 1f, y);
        Put(RE4CityModels.Pick(pick, "Potted Palm", "Potted Plant"), len * 0.5f, dep * 0.3f, y, PlusC, pick % 2 == 0 ? 0.75f : 1.2f, pick * 50f);
        ByFarWall(RE4CityModels.Pick(pick, "Copier", "Safe"), len, Clear + 2.6f, y);
        Put("Wall Clock", fe - 0.03f, dep * 0.62f, y + 2.2f, MinusA);
        return true;
    }

    /// <summary>The pallet of boxes in a storeroom. The racks are as before, with better boxes on them.</summary>
    static bool PalletModels(float pa, float pc, float y)
    {
        if (!Has("Pallet", "Carton")) return false;
        Fit("Pallet", pa, pc, 1.2f, 1f, 0.14f, y, PlusC);
        Solid(pa, pc, 1.2f, 1f, 0.14f, y);
        for (int i = 0; i < 4; i++) Fit("Carton", pa + 0.05f + (i % 2) * 0.57f, pc + 0.05f + (i / 2) * 0.47f, 0.53f, 0.43f, 0.45f, y + 0.14f, i % 2 == 0 ? PlusC : MinusC);
        Fit("Carton", pa + 0.25f, pc + 0.2f, 0.6f, 0.5f, 0.4f, y + 0.59f, PlusA);
        return true;
    }
}
