using UnityEngine;

/// <summary>
/// The odds and ends of <see cref="RE4CityBlock"/>: what people left where they stood. All of it is Blender models
/// (<see cref="RE4CityModels"/>), with a plain box or two to bump into. It stands against walls, on corners and in dead ends, out of the
/// way of doors, windows and the middle of the road. A model that's missing is left out, box and all.
/// </summary>
public static partial class RE4CityBlock
{
    /// <summary>A model stretched to fill a box given like <see cref="Box"/>'s, facing <paramref name="heading"/>° (0 = north, 90 = east).</summary>
    static bool FitBox(string model, float x, float s, float w, float d, float h, float y, float heading)
    {
        bool across = Mathf.Abs(Mathf.Sin(heading * Mathf.Deg2Rad)) > 0.7f;
        return RE4CityModels.Fit(model, P(x + w * 0.5f, s + d * 0.5f, y), Quaternion.Euler(0f, heading, 0f), new Vector3(across ? d : w, h, across ? w : d));
    }

    /// <summary>
    /// A model standing at (x, s), y up, facing <paramref name="heading"/>°, and a box w wide, h high and d deep to bump into (none if h is 0).
    /// The box can be off the model's middle, by <paramref name="ahead"/> along the way it faces.
    /// </summary>
    static bool Left(string model, float x, float s, float y, float heading, Material surface, float w = 0f, float h = 0f, float d = 0f, float ahead = 0f, float scale = 1f)
    {
        if (!RE4CityModels.Place(model, x, s, y, heading, scale)) return false;
        if (h <= 0f) return true;
        var q = Quaternion.Euler(0f, heading, 0f);
        RE4Kit.Solid(P(x, s, y + h * 0.5f) + q * Vector3.forward * ahead, new Vector3(w, h, d), q, surface).name = "Prop";
        return true;
    }

    /// <summary>Lying on its side, or its back: nothing to bump into.</summary>
    static void Fallen(string model, float x, float s, float y, float heading, float pitch, float roll) =>
        RE4CityModels.Place(model, P(x, s, y), Quaternion.Euler(0f, heading, 0f) * Quaternion.Euler(pitch, 0f, roll), Vector3.one);

    static void LeftBehind()
    {
        const float g = 0.15f, r = 0.02f;                               // pavement, road

        // ---- On the block's pavements, against the walls
        void CashMachine(float x, float s, float y, float to) => Left("Cash machine", x, s, y, to, steel, 0.7f, 1.7f, 0.6f);
        void Vending(float x, float s, float y, float to) => Left("Vending machine", x, s, y, to, steel, 1f, 1.9f, 0.8f);
        void Bicycle(float x, float s, float y, float to) => Left("Bicycle", x, s, y, to, steel, 0.24f, 0.8f, 1.6f);
        void Motorbike(float x, float s, float y, float to) => Left("Motorbike", x, s, y, to, steel, 0.44f, 0.85f, 1.9f);
        void Mailbox(float x, float s, float y, float to) => Left("Mailbox", x, s, y, to, steel, 0.5f, 1.12f, 0.48f);
        CashMachine(57f, 9.6f, g, 0f); CashMachine(36f, 80.4f, g, 180f);
        Vending(36.4f, 9.5f, g, 0f); Vending(115.5f, 40f, g, 90f);
        Left("Ticket machine", 28.4f, 7.9f, g, 0f, steel, 0.9f, 1.85f, 0.45f);
        Mailbox(71.6f, 7.8f, g, 0f); Mailbox(40.5f, 82.1f, g, 180f);
        Bicycle(82f, 9.6f, g, 90f); Bicycle(115.4f, 32f, g, 0f); Bicycle(26.7f, 50f, g, 2f);
        Motorbike(42f, 6.2f, r, 68f); Motorbike(119.1f, 43f, r, 160f); Motorbike(37f, 84.2f, r, 75f);
        // Lights at the corners, long out of step
        foreach (var (x, s, to) in new[] { (9.2f, 9.2f, 315f), (115.9f, 9.2f, 45f), (115.9f, 80.7f, 135f), (12.8f, 82.3f, 200f) }) Left("Traffic light", x, s, g, to, steel, 0.16f, 3.8f, 0.16f);
        foreach (var (x, s, to) in new[] { (24.8f, -9.4f, 180f), (-9.4f, 56.8f, 90f), (134.4f, 21.6f, 270f), (76.8f, 99.4f, 0f) }) Left("Stop sign", x, s, r, to, steel, 0.1f, 2.4f, 0.1f);

        // ---- Plaza
        foreach (var (x, s) in new[] { (13.4f, 41.4f), (25.8f, 41.4f), (13.4f, 54.6f), (25.8f, 54.6f) }) VictorianLamp(x, s, g);
        Left("Notice board", 10.1f, 45.6f, g, 90f, plank, 1.7f, 1.9f, 0.16f);
        Left("Cart", 32.6f, 50f, g, 32f, plank, 1.3f, 1f, 1.95f, -0.72f);
        // Trolleys pushed out of the shops
        void Trolley(float x, float s, float y, float to) => Left("Shopping cart", x, s, y, to, steel, 0.5f, 0.9f, 0.85f);
        Trolley(62.2f, 65.1f, g, 24f); Trolley(77.6f, 64.4f, g, 100f); Trolley(53.4f, 150.8f, r, 200f); Trolley(-10.2f, 76f, r, 60f);
        Fallen("Shopping cart", 63.6f, 64.9f, g + 0.26f, 200f, 0f, 90f); Fallen("Shopping cart", 39.4f, 86f, r + 0.26f, 40f, 0f, 90f);

        // ---- Off the bus, and dropped
        Left("Suitcase Red", 79.6f, 87.2f, r, 30f, null); Fallen("Suitcase Blue", 80.7f, 86.4f, r + 0.13f, 110f, 90f, 0f); Fallen("Suitcase Red", 77.5f, 94.7f, r + 0.13f, 250f, 90f, 0f);
        Left("Suitcase Blue", 88.7f, 87.4f, r, 200f, null); Left("Old backpack", 87.8f, 86.9f, r, 160f, null); Fallen("Old backpack", 106f, 84.6f, r + 0.18f, 20f, 90f, 0f);
        Left("Luggage Cart", 15.4f, 99.2f, r, 95f, steel, 1.1f, 0.5f, 0.6f);

        // ---- Roadblocks: notices on them, and what was turned back
        void Notice(float x, float s, float to, float y = r) => Left("Quarantine sign", x, s, y, to, steel, 1.3f, 1.85f, 0.2f);
        Notice(-8.9f, 12.6f, 180f, g); Notice(59.1f, 97.3f, 270f); Notice(53.3f, -4.6f, 180f); Notice(132.9f, 11.1f, 180f, g); Notice(-21.6f, -60.4f, 90f); Notice(170.6f, -14.4f, 180f); Notice(-59.5f, 123.4f, 180f);
        void Gurney(float x, float s, float to) => Left("Hospital gurney", x, s, r, to, steel, 0.7f, 0.95f, 1.9f);
        Gurney(102.4f, 94.4f, 64f); Gurney(90.6f, -73.6f, 20f);
        if (RE4CityModels.Has("Ambulance")) Van(128.1f, 20.6f, 4f, 0);       // (clear of the run-up to the ramp)
        // Somebody didn't stop
        if (Left("Crashed car", 53.4f, 90.4f, r, 82f, steel, 1.8f, 0.86f, 4.2f)) RE4Kit.Solid(P(53f, 90.35f, 1.12f), new Vector3(1.3f, 0.55f, 1.8f), Quaternion.Euler(0f, 82f, 0f), steel).name = "Prop";

        // ---- Skips of rubble, by the site and in the lanes
        void Skip(float x, float s, float to, float y = r) => Left("Builder's skip", x, s, y, to, steel, 1.86f, 1.2f, 3.55f);
        Skip(119.3f, 78.3f, 0f); Skip(-9f, 50.6f, 0f, g); Skip(156f, 118f, 0f);

        // ---- Old Lanes: a well, a cart, lamps in the square, and the churchyard
        if (Left("Well", -68.2f, 64.4f, 0.025f, 20f, RE4Buildings.Stone, 1.5f, 0.92f, 1.5f))
            RE4Kit.Solid(P(-68.2f, 64.4f, 2.4f), new Vector3(1.9f, 0.7f, 1.5f), Quaternion.Euler(0f, 20f, 0f), slate).name = "Prop";
        Left("Cart", -53.6f, 61.6f, 0.025f, 205f, plank, 1.3f, 1f, 1.95f, -0.72f);
        foreach (var (x, s) in new[] { (-60f, 33.6f), (-60f, 48.6f), (-72.4f, 62.8f), (-64f, 70.6f) }) VictorianLamp(x, s, 0.025f);
        Bicycle(-46.4f, 36.4f, g, 178f);
        if (RE4CityModels.Has("Gravestone"))
        {
            RE4Kit.Ground(0.034f, grass, 4f, V2(-85.4f, 20.4f), V2(-66f, 19f), V2(-66f, 27.6f), V2(-85.4f, 27.6f));
            for (int k = 0; k < 13; k++)
            {
                float a = RE4Streets.Hash(k, 5, 721), b = RE4Streets.Hash(k, 6, 722);
                float x = -83.6f + (k % 7) * 2.3f + a * 0.4f, s = k < 7 ? 21.9f + b * 0.4f : 25.2f + b * 0.3f;
                if (k == 4 || k == 9) continue;                           // (gaps: a way through)
                Left("Gravestone", x, s, 0.02f - 0.12f * b, 180f + (a - 0.5f) * 16f, RE4Buildings.Stone, 0.72f, 1.2f, 0.24f, 0f, 0.85f + 0.2f * a);
                RE4CityModels.Place(k % 2 == 0 ? "Grass clump 1" : "Grass clump 2", x + 0.5f, s - 0.2f, 0.02f, 90f * k, 0.55f);
            }
            Left("Gate", -65.8f, 21.9f, 0.15f, 90f, RE4Buildings.Iron, 3.5f, 3.4f, 0.12f);
            Left("Dead thicket 1", -84f, 23.6f, 0.02f, 40f, null, 0f, 0f, 0f, 0f, 0.7f);
        }

        // ---- The park: a playground, tables, what's come down and what's come up
        if (Left("Swings", -41.3f, 130.8f, 0.03f, 90f, null))
            foreach (float k in new[] { -1.62f, 1.62f }) RE4Kit.Solid(P(-41.3f, 130.8f + k, 1.2f), new Vector3(1.2f, 2.34f, 0.2f), Quaternion.identity, steel).name = "Prop";
        if (Left("Slide", -45.4f, 131.4f, 0.03f, 200f, steel, 1.1f, 1.5f, 1.2f, -1.25f))
            RE4Kit.Solid(P(-45.4f, 131.4f, 0.75f) + Quaternion.Euler(0f, 200f, 0f) * new Vector3(0f, 0f, 0.55f), new Vector3(0.8f, 0.12f, 2.9f), Quaternion.Euler(30f, 200f, 0f) , steel).name = "Prop";
        Left("Seesaw", -39.6f, 137.6f, 0.03f, 4f, plank, 2.6f, 0.45f, 0.3f);
        foreach (var (x, s, to) in new[] { (-42.6f, 155.4f, 12f), (-45f, 161.6f, 74f) }) Left("Picnic table", x, s, 0.03f, to, plank, 1.8f, 0.74f, 1.5f);
        if (Left("Weeping willow 1", -80.4f, 161.4f, 0f, 70f, null)) RE4Kit.Solid(P(-80.4f, 161.4f, 1.5f), new Vector3(0.5f, 3f, 0.5f), Quaternion.identity, barkMat).name = "Tree";
        Left("Laurel bush 1", -83.2f, 129.2f, 0f, 20f, null, 0f, 0f, 0f, 0f, 0.8f); Left("Laurel bush 1", -39.2f, 163.2f, 0f, 200f, null, 0f, 0f, 0f, 0f, 0.8f);
        Left("Fallen log 1", -80.8f, 155.4f, 0.03f, 36f, plank, 0.44f, 0.42f, 2.5f);
        Left("Notice board", -66.3f, 125.2f, 0.02f, 0f, plank, 1.7f, 1.9f, 0.16f);
        Left("Wooden signpost", -57.2f, 125.2f, 0.02f, 10f, plank, 0.14f, 2.4f, 0.14f);
        for (int k = 0; k < 26; k++)
        {
            // Along the railings, and round the foot of the hill
            float a = RE4Streets.Hash(k, 1, 731), b = RE4Streets.Hash(k, 2, 732);
            float x = k < 12 ? -84.6f + k * 4.1f + a : -84.8f + 0.8f * a, s = k < 12 ? 165.2f - 0.7f * b : 128f + (k - 12) * 2.6f + b;
            string what = (k % 5) switch { 0 => "Leafy bush (upright) green", 1 => "Grass clump 1", 2 => "Leafy bush (mound) dry", 3 => "Grass clump 2", _ => k % 2 == 0 ? "Cow parsley and weeds 1" : "Dead thicket 1" };
            Left(what, x, s, 0.02f, 360f * a, null, 0f, 0f, 0f, 0f, 0.7f + 0.5f * b);
        }

        // ---- The canal: a boat on the mud, reeds along the walls
        Left("Rowing boat", CanalAt(12f) + 1.7f, 12f, CanalBed - 0.05f, 24f, plank, 1.2f, 0.5f, 2.9f);
        for (int k = 0; k < 22; k++)
        {
            float a = RE4Streets.Hash(k, 1, 741), s = 3f + k * 4.7f + 2f * a, side = k % 2 == 0 ? -1f : 1f;
            Left(k % 3 == 0 ? "Grass clump 1" : "Grass clump 2", CanalAt(s) + side * (CanalHalf - 0.45f), s, CanalBed, 360f * a, null, 0f, 0f, 0f, 0f, 0.9f + 0.7f * a);
        }

        // ---- Fires in drums, where someone was keeping warm
        DrumFire(51f, 149.8f, r); DrumFire(35.2f, 36.6f, g); DrumFire(148f, -70f, g); DrumFire(94.6f, 54.6f, g); DrumFire(-57.6f, 68.2f, 0.025f); DrumFire(-11.6f, 74.6f, r);
        Left("Vintage radio", 49.4f, 148.4f, r, 130f, null); Left("Old backpack", 52.6f, 148.4f, r, 220f, null); Left("Kitchen chair", 50f, 151.6f, r, 30f, null);
        Left("Waiting seats", 54.4f, 153.4f, r, 0f, steel, 1.6f, 0.42f, 0.45f);
        Left("Rocking chair", -59f, 67.2f, 0.025f, 125f, null); Left("Oil lantern", -56.7f, 69.1f, 0.025f, 0f, null); Left("Suitcase Red", 34.2f, 35.4f, g, 60f, null);

        // ---- What wouldn't go in the skip
        Left("Armchair Mustard", 118.6f, 74.2f, r, 100f, plank, 0.9f, 0.7f, 0.8f); Left("Old television", 118.8f, 72.8f, r, 70f, null); Left("Washing machine", -9f, 53.4f, g, 60f, steel, 0.68f, 0.88f, 0.68f);

        // ---- A lamp by every way in
        foreach (var o in RE4Opening.All)
        {
            if (o.Window || o.Foot.y > 2.5f) continue;
            Vector3 at = o.Foot - o.In * (o.Wall * 0.5f + 0.02f) + o.Along * (o.Width * 0.5f + 0.42f) + Vector3.up * 2.35f;
            RE4CityModels.Place("Wall Lamp", at, Quaternion.LookRotation(-o.In, Vector3.up), Vector3.one * 1.15f);
        }

        // ---- Weeds in the cracks, where nobody walks
        foreach (var (x, s, n) in new[] { (-9.6f, 27.4f, 4), (134.4f, 53f, 5), (47.4f, -10.6f, 4), (-34.4f, 28f, 4), (103f, 111f, 5), (99.6f, 52.4f, 3), (155f, 60f, 4), (-55.4f, -30f, 5), (20.4f, -36f, 4), (148.6f, 78f, 4) })
            for (int k = 0; k < n; k++)
            {
                float a = RE4Streets.Hash(k, Mathf.RoundToInt(x), 751), b = RE4Streets.Hash(k, Mathf.RoundToInt(s), 752);
                Left(k % 2 == 0 ? "Grass clump 2" : "Grass clump 1", x + (a - 0.5f) * 1.2f, s + (b - 0.5f) * 1.2f, r, 360f * a, null, 0f, 0f, 0f, 0f, 0.35f + 0.3f * b);
            }
    }

    /// <summary>An old gas lamp, 4.1 m: lit, but not enough to see by.</summary>
    static void VictorianLamp(float x, float s, float y) => Left("Victorian street lamp", x, s, y, 0f, RE4Buildings.Iron, 0.2f, 4f, 0.2f);

    static void DrumFire(float x, float s, float y)
    {
        if (Left("Oil drum fire", x, s, y, x * 50f, rust, 0.56f, 0.9f, 0.56f)) RE4DrumFire.Light(P(x, s, y + 0.92f));
    }
}
